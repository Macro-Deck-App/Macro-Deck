using System.Collections.Concurrent;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Sdk.Devices;
using MacroDeck.Sdk.Layouts;
using MacroDeckHost.Application.Deck;
using MacroDeckHost.Application.Devices.Surfaces.KeyImages;
using MacroDeckHost.Application.Icons;
using MacroDeckHost.Application.Layouts;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Application.Profiles;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Triggers;
using MacroDeckHost.Application.Triggers.Providers;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Application.Ui.Transport.Messages.Folders;
using MacroDeckHost.Application.Widgets;
using Microsoft.Extensions.DependencyInjection;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Application.Devices.Surfaces;

public sealed class DeviceSurfaceService : IDeviceSurfaceService, IDeviceSurfaceRenderSink, IDisposable
{
	// Long enough for a bulk move to arrive as one rebuild, short enough that a single edit still lands
	// as promptly as a client push does.
	private static readonly TimeSpan _rebuildDebounce = TimeSpan.FromMilliseconds(50);

	private readonly ConcurrentDictionary<Guid, DeviceSurfaceSession> _sessions = new();

	private readonly IServiceScopeFactory _scopeFactory;
	private readonly IDeviceSurfaceProviderResolver _providers;
	private readonly IProfileRegistry _profiles;
	private readonly ProviderDevicePresenceTracker _providerPresence;
	private readonly DeviceInteractionRouter _interactions;
	private readonly IApplicationFocusCoordinator _focus;
	private readonly IEventBus _bus;
	private readonly WidgetStateSubscriptionTracker _widgetStateSubscriptions;
	private readonly LabelSubscriptionTracker _labelSubscriptions;
	private readonly TimeProvider _timeProvider;
	private readonly DeckClientTracker _deckClients;
	private readonly IDeviceKeyImageRenderer? _keyImageRenderer;
	private readonly ILogger _logger;

	public DeviceSurfaceService(
		IServiceScopeFactory scopeFactory,
		IDeviceSurfaceProviderResolver providers,
		IProfileRegistry profiles,
		ProviderDevicePresenceTracker providerPresence,
		DeviceInteractionRouter interactions,
		IApplicationFocusCoordinator focus,
		IEventBus bus,
		WidgetStateSubscriptionTracker widgetStateSubscriptions,
		LabelSubscriptionTracker labelSubscriptions,
		TimeProvider timeProvider,
		DeckClientTracker deckClients,
		ILogger logger,
		IDeviceKeyImageRenderer? keyImageRenderer = null)
	{
		_scopeFactory = scopeFactory;
		_providers = providers;
		_profiles = profiles;
		_providerPresence = providerPresence;
		_interactions = interactions;
		_focus = focus;
		_bus = bus;
		_widgetStateSubscriptions = widgetStateSubscriptions;
		_labelSubscriptions = labelSubscriptions;
		_timeProvider = timeProvider;
		_deckClients = deckClients;
		_keyImageRenderer = keyImageRenderer;
		_logger = logger.ForContext<DeviceSurfaceService>();
		if (_keyImageRenderer is not null)
		{
			_keyImageRenderer.FontsChanged += OnFontsChanged;
		}
	}

	public bool IsOpen(Guid deviceId)
	{
		return _sessions.ContainsKey(deviceId);
	}

	public async Task OpenAsync(
		Guid deviceId,
		string providerId,
		string providerDeviceId,
		CancellationToken cancellationToken = default)
	{
		if (_sessions.ContainsKey(deviceId))
		{
			return;
		}

		if (_providers.Resolve(providerId) is not { } provider)
		{
			return;
		}

		var session = new DeviceSurfaceSession(deviceId, providerId, providerDeviceId, provider)
		{
			// A device registered while unreachable gets its session and its surface built, but is not
			// pushed to until the provider reports it back online.
			Online = _providerPresence.IsOnline(deviceId)
		};
		session.Presses = new DeviceSurfacePressTracker(_timeProvider,
			widgetId => _interactions.ClaimAsync(session, widgetId),
			(widgetId, triggerType, claim) => _interactions.ExecuteTriggerAsync(session, widgetId, triggerType, claim),
			widgetId => _interactions.HasDoubleTapFlow(session, widgetId));

		if (!_sessions.TryAdd(deviceId, session))
		{
			session.Dispose();
			return;
		}

		session.KeyImages = await KeyImagesFor(deviceId, provider, session.Online);
		if (session.KeyImages is { } keyImages)
		{
			await PrimeAsync(session, keyImages, cancellationToken);
		}

		try
		{
			var accepted = await provider.OpenAsync(new DeviceSurfaceSessionDescriptor(deviceId.ToString(),
					providerDeviceId,
					session.KeyImages?.Layout.Format),
				cancellationToken);
			if (!accepted)
			{
				await DiscardAsync(session, null, false);
				return;
			}
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.Error(exception,
				"Provider '{ProviderId}' failed to open a session for device {DeviceId}",
				providerId,
				deviceId);
			await DiscardAsync(session, null, false);
			return;
		}

		session.Opened = true;

		// The first surface is always delivered, complete and at revision 1, even when it is the empty
		// one: a session that never pushed would leave the provider with nothing to render.
		await RebuildAsync(session, true, cancellationToken);
		session.KeyImages?.Start();
	}

	public async Task CloseAsync(Guid deviceId, string? reason, CancellationToken cancellationToken = default)
	{
		if (!_sessions.TryGetValue(deviceId, out var session))
		{
			return;
		}

		await DiscardAsync(session, reason, true);
	}

	public async Task<bool> NavigateAsync(
		Guid deviceId,
		DeckNavigationCommand command,
		CancellationToken cancellationToken = default)
	{
		if (!_sessions.TryGetValue(deviceId, out var session))
		{
			return false;
		}

		string? previousFolderId;
		DeviceSurfaceProjection projection;
		DeckClientChange? clientChange;

		await session.Gate.WaitAsync(cancellationToken);
		try
		{
			previousFolderId = session.FolderId;
			if (!TryApplyNavigation(session, command))
			{
				return false;
			}

			projection = await ProjectAsync(session, cancellationToken);
			await ApplyAsync(session, projection, cancellationToken);
			clientChange = TrackLocked(session);
		}
		finally
		{
			session.Gate.Release();
		}

		_deckClients.Publish(clientChange);

		if (string.Equals(previousFolderId, session.FolderId, StringComparison.Ordinal))
		{
			return true;
		}

		// Deliberately outside the gate: reporting the folder can drive a focus rule straight back into
		// NavigateAsync for the same session.
		if (session.Presses is { } presses)
		{
			await presses.CancelAllAsync();
		}

		await ReportFolderChanged(session, projection, command, cancellationToken);
		return true;
	}

	public Task<DeviceInteractionOutcome> SubmitInteractionAsync(
		Guid deviceId,
		DeviceInteraction interaction,
		CancellationToken cancellationToken = default)
	{
		return _sessions.TryGetValue(deviceId, out var session)
			? _interactions.SubmitAsync(session, interaction, cancellationToken)
			: Task.FromResult(DeviceInteractionOutcome.Reject(DeviceSurfaceErrorCodes.SessionNotFound));
	}

	public async Task<DeviceIconImage?> GetIconAsync(
		Guid deviceId,
		string iconId,
		int? size = null,
		string? knownETag = null,
		CancellationToken cancellationToken = default)
	{
		if (!_sessions.ContainsKey(deviceId) || !Guid.TryParse(iconId, out var id))
		{
			return null;
		}

		await using var scope = _scopeFactory.CreateAsyncScope();
		var icons = scope.ServiceProvider.GetRequiredService<IIconService>();

		// Never null: a null size resolves to the unbounded master variant, which a key-sized device does
		// not want and which does not fit ProtocolLimits.MaxAssetBytes.
		var requestedSize = size ?? IconVariants.TargetSizes.Max();

		var result = await icons.GetImage(id, requestedSize, true, false, cancellationToken);
		if (!result.Success || result.Data is not { } image)
		{
			return null;
		}

		await using var content = image.Content;
		if (knownETag is { Length: > 0 } && string.Equals(knownETag, image.ETag, StringComparison.Ordinal))
		{
			return new DeviceIconImage
			{
				IconId = iconId,
				ContentType = image.ContentType,
				ETag = image.ETag,
				Content = ReadOnlyMemory<byte>.Empty,
				NotModified = true
			};
		}

		using var buffer = new MemoryStream();
		await content.CopyToAsync(buffer, cancellationToken);

		if (buffer.Length > ProtocolLimits.MaxAssetBytes)
		{
			throw new DeviceSessionException(DeviceSessionReasons.IconTooLarge,
				$"Icon '{iconId}' is {buffer.Length} bytes at size {requestedSize}, over the "
				+ $"{ProtocolLimits.MaxAssetBytes} byte transfer limit.");
		}

		return new DeviceIconImage
		{
			IconId = iconId,
			ContentType = image.ContentType,
			ETag = image.ETag,
			Content = buffer.ToArray(),
			NotModified = false
		};
	}

	public async Task<DeviceWidgetIconImage?> GetWidgetIconAsync(
		Guid deviceId,
		string widgetId,
		string? knownETag = null,
		CancellationToken cancellationToken = default)
	{
		if (!_sessions.TryGetValue(deviceId, out var session)
			|| session.LastPushed is not { } surface
			|| surface.Widgets.All(widget => !string.Equals(widget.Id, widgetId, StringComparison.Ordinal))
			|| !Guid.TryParse(widgetId, out var id))
		{
			return null;
		}

		await using var scope = _scopeFactory.CreateAsyncScope();
		var icons = scope.ServiceProvider.GetRequiredService<IWidgetIconService>();
		var resources = scope.ServiceProvider.GetRequiredService<IUiResourceStore>();

		// Device plugins keep receiving provider icons no larger than they always did.
		var resolution = await icons.Resolve(id, WidgetIconLimit.Protocol, cancellationToken);
		if (resolution is not { IsActive: true, Resource: { } resource }
			|| !resources.TryGet(resource.ResourceId, out var content))
		{
			return null;
		}

		if (knownETag is { Length: > 0 } && string.Equals(knownETag, content.ContentHash, StringComparison.Ordinal))
		{
			return new DeviceWidgetIconImage
			{
				WidgetId = widgetId,
				ContentType = content.MediaType,
				ETag = content.ContentHash,
				Content = ReadOnlyMemory<byte>.Empty,
				NotModified = true
			};
		}

		return new DeviceWidgetIconImage
		{
			WidgetId = widgetId,
			ContentType = content.MediaType,
			ETag = content.ContentHash,
			Content = content.Content,
			NotModified = false
		};
	}

	public async Task<DeviceKeyImage?> GetKeyImageAsync(
		Guid deviceId,
		int row,
		int column,
		CancellationToken cancellationToken = default)
	{
		return _sessions.TryGetValue(deviceId, out var session) && session.KeyImages is { } keyImages
			? await keyImages.GetAsync(row, column, cancellationToken)
			: null;
	}

	public int KeyImageCellCount(string providerId)
	{
		var cells = 0;
		foreach (var session in _sessions.Values)
		{
			if (string.Equals(session.ProviderId, providerId, StringComparison.Ordinal)
				&& session.KeyImages is { } keyImages)
			{
				cells += keyImages.Layout.Rows * keyImages.Layout.Columns;
			}
		}

		return cells;
	}

	public Task RefreshKeyImagesAsync(CancellationToken cancellationToken = default)
	{
		foreach (var session in _sessions.Values)
		{
			session.KeyImages?.Refresh();
		}

		return Task.CompletedTask;
	}

	public Task InvalidateAsync(CancellationToken cancellationToken = default)
	{
		foreach (var session in _sessions.Values)
		{
			ScheduleRebuild(session);
		}

		return Task.CompletedTask;
	}

	public Task InvalidateAsync(Guid deviceId, CancellationToken cancellationToken = default)
	{
		if (_sessions.TryGetValue(deviceId, out var session))
		{
			ScheduleRebuild(session);
		}

		return Task.CompletedTask;
	}

	public async Task SetPresenceAsync(Guid deviceId, bool online, CancellationToken cancellationToken = default)
	{
		if (!_sessions.TryGetValue(deviceId, out var session) || session.Online == online)
		{
			return;
		}

		session.Online = online;
		if (!online)
		{
			session.KeyImages?.SetOnline(false);
			DeckClientChange? clientChange;
			await session.Gate.WaitAsync(cancellationToken);
			try
			{
				clientChange = _deckClients.Remove(DeviceOrigin.For(deviceId));
			}
			finally
			{
				session.Gate.Release();
			}

			_deckClients.Publish(clientChange);

			// A device that vanished mid-press must not leave a press open, and must not be handed a
			// long press when it comes back.
			if (session.Presses is { } presses)
			{
				await presses.CancelAllAsync();
			}

			return;
		}

		// Forced: a device that was powered off renders nothing, so the surface it missed has to be sent
		// again even when nothing changed while it was away.
		try
		{
			await RebuildAsync(session, true, cancellationToken);
		}
		finally
		{
			session.KeyImages?.SetOnline(true);
		}
	}

	public Task OnWidgetStateChanged(Guid widgetId, CancellationToken cancellationToken = default)
	{
		return InvalidateSubscribers(widgetId);
	}

	public Task OnWidgetLabelChanged(Guid widgetId, string state, CancellationToken cancellationToken = default)
	{
		return InvalidateSubscribers(widgetId);
	}

	public Task OnWidgetIconChanged(Guid widgetId, CancellationToken cancellationToken = default)
	{
		return InvalidateSubscribers(widgetId);
	}

	public void Dispose()
	{
		if (_keyImageRenderer is not null)
		{
			_keyImageRenderer.FontsChanged -= OnFontsChanged;
		}

		foreach (var deviceId in _sessions.Keys)
		{
			if (_sessions.TryRemove(deviceId, out var session))
			{
				Unsubscribe(session);
				_ = session.KeyImages?.DisposeAsync().AsTask();
				session.Dispose();
			}
		}
	}

	private void OnFontsChanged(object? sender, EventArgs e)
	{
		_ = RefreshKeyImagesAsync();
	}

	private async Task<DeviceKeyImageSession?> KeyImagesFor(Guid deviceId, IDeviceSurfaceProvider provider, bool online)
	{
		if (_keyImageRenderer is null || !provider.SupportsKeyImages)
		{
			return null;
		}

		LayoutDescriptor layout;
		try
		{
			await using var scope = _scopeFactory.CreateAsyncScope();
			var device = await scope.ServiceProvider.GetRequiredService<IDeviceRepository>().GetById(deviceId);
			if (!LayoutSnapshotSerializer.TryDeserialize(device?.LayoutSnapshot, out layout))
			{
				return null;
			}
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.Error(exception, "Failed to read the layout of device {DeviceId}; it gets no key images", deviceId);
			return null;
		}

		if (DeviceKeyImageLayout.Of(layout, out var problem) is not { } keyImages)
		{
			if (problem is not null)
			{
				_logger.Warning("Device {DeviceId} gets no key images: layout {LayoutId} is invalid, {Problem}",
					deviceId,
					layout.Id,
					problem);
			}

			return null;
		}

		return new DeviceKeyImageSession(deviceId,
			keyImages,
			provider,
			_keyImageRenderer,
			_scopeFactory,
			_timeProvider,
			online,
			_logger);
	}

	// Drawn before the provider opens the session, whose open handler may already ask for any key's picture.
	private async Task PrimeAsync(
		DeviceSurfaceSession session,
		DeviceKeyImageSession keyImages,
		CancellationToken cancellationToken)
	{
		try
		{
			DeviceSurfaceProjection projection;
			await session.Gate.WaitAsync(cancellationToken);
			try
			{
				projection = await ProjectAsync(session, cancellationToken);
			}
			finally
			{
				session.Gate.Release();
			}

			keyImages.Update(projection);
		}
		catch (Exception exception) when (exception is not (OutOfMemoryException or OperationCanceledException))
		{
			_logger.Error(exception, "Failed to draw the first keys of device {DeviceId}", session.DeviceId);
		}
	}

	private Task InvalidateSubscribers(Guid widgetId)
	{
		foreach (var session in _sessions.Values)
		{
			if (session.Subscriptions.Any(subscription => subscription.WidgetId == widgetId))
			{
				ScheduleRebuild(session);
			}
		}

		return Task.CompletedTask;
	}

	private void ScheduleRebuild(DeviceSurfaceSession session)
	{
		if (!session.TryArmRebuild())
		{
			return;
		}

		session.KeyImages?.HoldForSurface();
		session.RebuildTimer ??= _timeProvider.CreateTimer(_ => _ = RunScheduledRebuild(session),
			null,
			Timeout.InfiniteTimeSpan,
			Timeout.InfiniteTimeSpan);
		session.RebuildTimer.Change(_rebuildDebounce, Timeout.InfiniteTimeSpan);
	}

	private async Task RunScheduledRebuild(DeviceSurfaceSession session)
	{
		session.DisarmRebuild();

		try
		{
			await RebuildAsync(session, false, CancellationToken.None);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.Error(exception, "Failed to rebuild the surface for device {DeviceId}", session.DeviceId);
		}
		finally
		{
			session.KeyImages?.ReleaseForSurface();
		}
	}

	private async Task RebuildAsync(DeviceSurfaceSession session, bool force, CancellationToken cancellationToken)
	{
		if (session.Closed)
		{
			return;
		}

		DeckClientChange? clientChange;
		await session.Gate.WaitAsync(cancellationToken);
		try
		{
			var projection = await ProjectAsync(session, cancellationToken);
			await ApplyAsync(session, projection, cancellationToken, force);
			clientChange = TrackLocked(session);
		}
		finally
		{
			session.Gate.Release();
		}

		_deckClients.Publish(clientChange);
	}

	private async Task<DeviceSurfaceProjection> ProjectAsync(
		DeviceSurfaceSession session,
		CancellationToken cancellationToken)
	{
		await using var scope = _scopeFactory.CreateAsyncScope();
		var devices = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();

		var device = await devices.GetById(session.DeviceId);
		if (device is null)
		{
			return DeviceSurfaceProjection.Empty;
		}

		// Reassigning the device has to win over wherever a cross-profile navigation left the session,
		// so a changed assignment resets the session back to the new profile's start folder.
		if (session.HasProjected
			&& (!string.Equals(session.AssignedProfileId, device.StartupProfileId, StringComparison.Ordinal)
				|| ShowsFallbackWhileAssignmentResolves(session, device.StartupProfileId)))
		{
			session.ProfileId = null;
			session.FolderId = null;
			session.FallbackProfileId = null;
			session.ClearHistory();
		}

		session.AssignedProfileId = device.StartupProfileId;
		session.HasProjected = true;

		var builder = scope.ServiceProvider.GetRequiredService<DeviceSurfaceBuilder>();
		return await builder.BuildAsync(device, session.ProfileId, session.FolderId, cancellationToken);
	}

	private bool ShowsFallbackWhileAssignmentResolves(DeviceSurfaceSession session, string? assignedProfileId)
	{
		return session.FallbackProfileId is { } fallbackProfileId
			&& string.Equals(session.ProfileId, fallbackProfileId, StringComparison.Ordinal)
			&& assignedProfileId is not null
			&& _profiles.GetProfiles()
				.Any(profile => string.Equals(profile.Id, assignedProfileId, StringComparison.Ordinal));
	}

	private async Task ApplyAsync(
		DeviceSurfaceSession session,
		DeviceSurfaceProjection projection,
		CancellationToken cancellationToken,
		bool force = false)
	{
		// The current folder was deleted under the device: the projection falls back to the profile's
		// start folder, and the stale id must not survive in the history either.
		var fellBack = session.FolderId is not null
			&& !string.Equals(session.FolderId, projection.FolderId, StringComparison.Ordinal);

		session.ProfileId = projection.ProfileId;
		session.FolderId = projection.FolderId;
		if (projection.IsFallbackProfile)
		{
			session.FallbackProfileId = projection.ProfileId;
		}
		else if (!string.Equals(projection.ProfileId, session.FallbackProfileId, StringComparison.Ordinal))
		{
			session.FallbackProfileId = null;
		}

		if (fellBack && projection.ProfileId is { } profileId)
		{
			session.PruneHistory(profileId,
				FoldersOf(profileId).Select(folder => folder.Id).ToHashSet(StringComparer.Ordinal));
		}

		Subscribe(session, projection.Subscriptions);

		// A session discarded while this rebuild was in flight must not have a surface delivered after
		// its close, and must not re-subscribe a connection Unsubscribe has already dropped.
		if (session.Closed)
		{
			Unsubscribe(session);
			return;
		}

		await PushSurfaceAsync(session, projection, force, cancellationToken);

		// After the surface push, never before it: a key picture must not reach a device ahead of the surface
		// it was drawn from. Every rebuild reaches it, a rebuild that pushed nothing included.
		session.KeyImages?.Update(projection);
	}

	private async Task PushSurfaceAsync(
		DeviceSurfaceSession session,
		DeviceSurfaceProjection projection,
		bool force,
		CancellationToken cancellationToken)
	{
		// Nothing reaches a provider before its open returned; the open's own rebuild delivers revision 1.
		if (!session.Online || !session.Opened)
		{
			return;
		}

		// The whole point of the rule: a rebuild that lands on the same content is not a change, so
		// nothing is pushed and the revision the provider is rendering stays valid.
		if (!force && session.LastPushed is { } last && DeviceSurfaceComparison.SameContent(last, projection.Surface))
		{
			return;
		}

		var surface = session.Advance(projection.Surface, projection.WidgetFolderIds);
		try
		{
			await session.Provider.PushAsync(session.DeviceId.ToString(), surface, cancellationToken);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.Error(exception, "Failed to push a surface to device {DeviceId}", session.DeviceId);
		}
	}

	private bool TryApplyNavigation(DeviceSurfaceSession session, DeckNavigationCommand command)
	{
		switch (command.Command)
		{
			case DeckNavigationCommands.ChangeTo:
			{
				if (command.FolderId is not { Length: > 0 } folderId)
				{
					return false;
				}

				var profileId = command.ProfileId ?? session.ProfileId;
				if (profileId is null
					|| !FoldersOf(profileId)
						.Any(folder =>
							string.Equals(folder.Id, folderId, StringComparison.Ordinal)))
				{
					return false;
				}

				session.PushHistory();
				session.ProfileId = profileId;
				session.FolderId = folderId;
				return true;
			}

			case DeckNavigationCommands.Parent:
			{
				if (session.ProfileId is not { } profileId)
				{
					return false;
				}

				var folders = FoldersOf(profileId);
				var current = folders.FirstOrDefault(folder =>
					string.Equals(folder.Id, session.FolderId, StringComparison.Ordinal));
				if (current?.ParentId is not { Length: > 0 } parentId
					|| folders.All(folder => !string.Equals(folder.Id, parentId, StringComparison.Ordinal)))
				{
					return false;
				}

				session.PushHistory();
				session.FolderId = parentId;
				return true;
			}

			case DeckNavigationCommands.Back:
			{
				// Matches the client exactly, quirk included: "back" consumes history without pushing
				// the folder it leaves, so a back never becomes forward.
				while (session.PopHistory() is { } previous)
				{
					var profileId = previous.ProfileId ?? session.ProfileId;
					if (profileId is null
						|| !FoldersOf(profileId)
							.Any(folder =>
								string.Equals(folder.Id, previous.FolderId, StringComparison.Ordinal)))
					{
						continue;
					}

					session.ProfileId = profileId;
					session.FolderId = previous.FolderId;
					return true;
				}

				return false;
			}

			default:
				return false;
		}
	}

	// Called inside the session gate so a racing close or presence change is seen; published after it.
	private DeckClientChange? TrackLocked(DeviceSurfaceSession session)
	{
		var clientId = DeviceOrigin.For(session.DeviceId);
		return !session.Closed
			&& session.Online
			&& session.ProfileId is { } profileId
			&& session.FolderId is { } folderId
				? _deckClients.Report(clientId, session.DeviceId, profileId, folderId)
				: _deckClients.Remove(clientId);
	}

	private IReadOnlyList<Folder> FoldersOf(string profileId)
	{
		return _profiles.GetFoldersForProfile(profileId);
	}

	private async Task ReportFolderChanged(
		DeviceSurfaceSession session,
		DeviceSurfaceProjection projection,
		DeckNavigationCommand command,
		CancellationToken cancellationToken)
	{
		if (projection.FolderId is not { } folderId || projection.ProfileId is not { } profileId)
		{
			return;
		}

		// OnFolderReported does not raise the event itself - the client's report handler publishes it
		// separately - so a device session has to do both or device navigation stops driving automations.
		if (!command.IsResync)
		{
			_bus.Publish(new EventOccurrence(EventIds.Qualify(EventIds.FolderChanged),
				new Dictionary<string, object?>(StringComparer.Ordinal)
				{
					["folderId"] = folderId,
					["folderName"] = projection.FolderName ?? string.Empty,
					["profileId"] = profileId,
					["deviceId"] = session.DeviceId.ToString(),
					["clientId"] = DeviceOrigin.For(session.DeviceId)
				}));
		}

		if (Guid.TryParse(folderId, out var persistedFolderId))
		{
			await _focus.OnFolderReported(session.DeviceId,
				persistedFolderId,
				command.NavigationToken,
				command.IsResync,
				cancellationToken);
		}
	}

	private void Subscribe(DeviceSurfaceSession session, IReadOnlyList<DeviceSurfaceSubscription> subscriptions)
	{
		var connectionId = DeviceSessionGroups.For(session.DeviceId);
		foreach (var previous in session.Subscriptions)
		{
			_widgetStateSubscriptions.Remove(connectionId, previous.WidgetId.ToString());
			_labelSubscriptions.Remove(connectionId, previous.WidgetId.ToString(), previous.StateId);
		}

		foreach (var subscription in subscriptions)
		{
			_widgetStateSubscriptions.Add(connectionId, subscription.WidgetId.ToString());
			// Keyed by (widget, state): re-registering on every rebuild is what keeps label pushes
			// arriving after the widget's state has moved on.
			_labelSubscriptions.Add(connectionId, subscription.WidgetId.ToString(), subscription.StateId);
		}

		session.Subscriptions = subscriptions;
	}

	private void Unsubscribe(DeviceSurfaceSession session)
	{
		var connectionId = DeviceSessionGroups.For(session.DeviceId);
		_widgetStateSubscriptions.RemoveConnection(connectionId);
		_labelSubscriptions.RemoveConnection(connectionId);
		session.Subscriptions = [];
	}

	private async Task DiscardAsync(DeviceSurfaceSession session, string? reason, bool notifyProvider)
	{
		_sessions.TryRemove(session.DeviceId, out _);

		// Taken so the session is never disposed underneath a rebuild that is already inside the gate:
		// disposing it there would fail that rebuild on its own Release, which NavigateAsync surfaces to
		// its caller as an ObjectDisposedException.
		DeckClientChange? clientChange;
		await session.Gate.WaitAsync(CancellationToken.None);
		try
		{
			session.Closed = true;
			Unsubscribe(session);
			clientChange = _deckClients.Remove(DeviceOrigin.For(session.DeviceId));
		}
		finally
		{
			session.Gate.Release();
		}

		_deckClients.Publish(clientChange);

		if (session.Presses is { } presses)
		{
			await presses.CancelAllAsync();
		}

		if (session.KeyImages is { } keyImages)
		{
			await keyImages.DisposeAsync();
		}

		if (notifyProvider)
		{
			try
			{
				await session.Provider.CloseAsync(session.DeviceId.ToString(), reason, CancellationToken.None);
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				_logger.Error(exception,
					"Provider failed to close the session for device {DeviceId}",
					session.DeviceId);
			}
		}

		session.Dispose();
	}
}
