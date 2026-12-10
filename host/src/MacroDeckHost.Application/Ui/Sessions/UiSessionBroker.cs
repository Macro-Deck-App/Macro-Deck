using System.Collections.Concurrent;
using System.Text.Json;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Sdk.Actions;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Model.Versioning;
using MacroDeckHost.Application.Actions;
using MacroDeckHost.Application.Applications;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.HostLocking;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Application.Ui.Sessions.InProcess;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.UiSessions;
using MacroDeckHost.Localization;
using Serilog;

namespace MacroDeckHost.Application.Ui.Sessions;

public sealed class UiSessionBroker : IUiSessionBroker, IUiEventOriginTracker, IDisposable
{
	private const string ProviderFaultMessage = "The provider of this view stopped responding.";

	private const string ProviderReloadedMessage
		= "The provider of this view was updated and the view has to be built again.";

	private const string ProviderDisconnectedMessage = "The plugin serving this view disconnected.";

	private readonly IUiSessionProviderResolver _resolver;
	private readonly IUiTransport _transport;
	private readonly UiSessionRegistry _registry;
	private readonly IPluginSessionRegistry _pluginSessions;
	private readonly IIntegrationRegistry _integrations;
	private readonly TimeProvider _timeProvider;
	private readonly IHostLockState? _lockState;
	private readonly HostBrowserGrants? _browserGrants;
	private readonly ILogger _logger;

	private static readonly HashSet<string> _discreteEvents = new(StringComparer.Ordinal)
	{
		UiComponentEvents.Press,
		UiComponentEvents.LongPress,
		UiComponentEvents.DoublePress,
		UiComponentEvents.Tap,
		UiComponentEvents.Change,
		UiComponentEvents.Adjust,
		UiComponentEvents.Swipe,
		UiComponentEvents.DragEnd
	};

	private readonly ConcurrentDictionary<string, SessionContext> _contexts = new(StringComparer.Ordinal);

	public UiSessionBroker(
		IUiSessionProviderResolver resolver,
		IUiTransport transport,
		UiSessionRegistry registry,
		IPluginSessionRegistry pluginSessions,
		IIntegrationRegistry integrations,
		TimeProvider timeProvider,
		ILogger logger,
		IHostLockState? lockState = null,
		HostBrowserGrants? browserGrants = null)
	{
		_lockState = lockState;
		_browserGrants = browserGrants;
		_resolver = resolver;
		_transport = transport;
		_registry = registry;
		_pluginSessions = pluginSessions;
		_integrations = integrations;
		_timeProvider = timeProvider;
		_logger = logger.ForContext<UiSessionBroker>();

		_registry.Ended += OnSessionEnded;
		_pluginSessions.SessionEnded += OnPluginSessionEnded;
		_integrations.AvailabilityChanged += OnIntegrationAvailabilityChanged;
	}

	public UiSessionOpenTicket Open(string providerId, UiSurface surface, string ownerPrincipal)
	{
		ArgumentException.ThrowIfNullOrEmpty(providerId);
		ArgumentNullException.ThrowIfNull(surface);

		var provider = _resolver.Resolve(providerId);
		if (provider is null)
		{
			return UiSessionOpenTicket.Rejected(UiSessionErrorCodes.ProviderUnavailable,
				"No provider serves that id.");
		}

		// The context is published before the registry record is, not after: a terminal transition
		// landing between the two would find no context, and the session would then never complete its
		// ticket and never dispose its pumps.
		var sessionId = Guid.CreateVersion7().ToString("N");
		var context = new SessionContext
		{
			SessionId = sessionId,
			ProviderId = providerId,
			Provider = provider,
			MaxTreeBytes = MaxTreeBytesFor(provider, surface),
			PluginSessionId = CurrentPluginSessionId(providerId),
			Outbound = new UiSessionWorkPump(sessionId, _logger),
			ProviderPump = new UiSessionWorkPump(sessionId, _logger)
		};

		_contexts[sessionId] = context;

		var created = _registry.Create(sessionId, providerId, surface, ownerPrincipal ?? string.Empty);
		if (!created.Accepted)
		{
			_contexts.TryRemove(sessionId, out _);
			_ = DisposePumpsAsync(context);

			return UiSessionOpenTicket.Rejected(created.Code!, created.Message!);
		}

		context.ProviderPump.Enqueue(_ => OpenOnProviderAsync(context, providerId, sessionId, surface));
		_ = ArmOpenDeadlineAsync(context);

		return new UiSessionOpenTicket { Accepted = true, SessionId = sessionId, Ready = context.Ready.Task };
	}

	public async Task<UiSessionOpenTicket> OpenAsync(
		string providerId,
		UiSurface surface,
		string ownerPrincipal,
		CancellationToken cancellationToken)
	{
		var ticket = Open(providerId, surface, ownerPrincipal);
		if (!ticket.Accepted)
		{
			return ticket;
		}

		return await ticket.Ready.WaitAsync(cancellationToken).ConfigureAwait(false);
	}

	public Task CloseAsync(string sessionId, string reason, CancellationToken cancellationToken)
	{
		_registry.TryClose(sessionId, reason);
		return Task.CompletedTask;
	}

	public bool CloseOwned(string? sessionId, string principal, string reason)
	{
		var session = _registry.Find(sessionId);
		if (session is null || !string.Equals(session.OwnerPrincipal, principal, StringComparison.Ordinal))
		{
			return false;
		}

		return _registry.TryClose(sessionId, reason);
	}

	public UiAttachSessionResponse Attach(string? sessionId, string connectionId, string principal)
	{
		var outcome = _registry.Attach(sessionId, connectionId, principal ?? string.Empty);

		if (!outcome.Accepted)
		{
			return new UiAttachSessionResponse
			{
				Accepted = false,
				SessionId = sessionId ?? string.Empty,
				Code = outcome.Code,
				Message = outcome.Message
			};
		}

		if (_contexts.TryGetValue(sessionId!, out var context))
		{
			lock (context.Gate)
			{
				context.PendingAttachments.Add(connectionId);
			}

			// The connection joins the pending set first, so a snapshot already on its way carries it -
			// which is what makes asking again unnecessary rather than merely wasteful.
			RequestSnapshotUnlessOneIsComing(context);
		}

		return new UiAttachSessionResponse
		{
			Accepted = true,
			SessionId = sessionId!,
			SurfaceKind = outcome.SurfaceKind,
			SessionMode = outcome.SessionMode,
			Revision = outcome.Revision
		};
	}

	public void Detach(string? sessionId, string connectionId)
	{
		var outcome = _registry.Detach(sessionId, connectionId);
		if (!outcome.Detached || !_contexts.TryGetValue(sessionId!, out var context))
		{
			return;
		}

		lock (context.Gate)
		{
			context.PendingAttachments.Remove(connectionId);
			context.EstablishedAttachments.Remove(connectionId);
			context.ClientsByConnection.Remove(connectionId);
			context.LastEventByConnection.Remove(connectionId);
		}

		var group = UiSessionGroups.For(sessionId!);
		context.Outbound.Enqueue(ct => _transport.RemoveFromGroup(connectionId, group, ct));
	}

	public void DetachConnection(string connectionId)
	{
		foreach (var sessionId in _registry.SessionIdsFor(connectionId))
		{
			Detach(sessionId, connectionId);
		}
	}

	public UiSendEventResponse SendEvent(UiSendEventRequest request, string connectionId, string? actingClientId = null)
	{
		ArgumentNullException.ThrowIfNull(request);

		var session = _registry.Find(request.SessionId);
		if (session is null)
		{
			return _registry.WasEnded(request.SessionId)
				? Refused(UiSessionErrorCodes.SessionClosed, "This session has ended.")
				: Refused(UiSessionErrorCodes.SessionNotFound, "There is no session with that id.");
		}

		if (!_registry.IsAttached(request.SessionId, connectionId))
		{
			return Refused(UiSessionErrorCodes.SessionForbidden, "This connection is not attached to that session.");
		}

		if (!_contexts.TryGetValue(request.SessionId, out var context))
		{
			return Refused(UiSessionErrorCodes.SessionNotFound, "There is no session with that id.");
		}

		if (!string.IsNullOrEmpty(actingClientId))
		{
			lock (context.Gate)
			{
				context.ClientsByConnection[connectionId] = actingClientId;
			}
		}

		if (IsRefusedWhileLocked(context, session.Surface, request.Name))
		{
			ReportLocked(session.Surface, request.Name, actingClientId);
			return Refused(UiSessionErrorCodes.HostLocked, "The host is locked.");
		}

		if (!string.IsNullOrEmpty(actingClientId) && _discreteEvents.Contains(request.Name))
		{
			lock (context.Gate)
			{
				context.LastEventByConnection[connectionId] = _timeProvider.GetUtcNow();
			}
		}

		var command = new UiSessionEventCommand
		{
			NodeId = request.NodeId,
			Name = request.Name,
			Data = request.Data,
			// Forwarded unchanged even when it names an older tree: the model says the revision exists so
			// the host can discard, not that it must, and the provider is authoritative over its own tree.
			Revision = request.Revision,
			ClientId = actingClientId
		};

		if (string.Equals(command.Name, UiComponentEvents.PointerMove, StringComparison.Ordinal))
		{
			context.ProviderPump.EnqueueReplaceable(connectionId + "\n" + command.NodeId,
				ct => DispatchEventAsync(context, command, ct));
		}
		else
		{
			// Only a client that names itself acts for a user; any other web connection opens no host page.
			var grantsBrowser = !string.IsNullOrEmpty(actingClientId);
			context.ProviderPump.Enqueue(ct => DispatchEventAsync(context, command, ct, grantsBrowser));
		}

		return new UiSendEventResponse { Accepted = true };
	}

	public FlushUiSessionResponse FlushSession(FlushUiSessionRequest request, string connectionId)
	{
		ArgumentNullException.ThrowIfNull(request);

		if (_registry.Find(request.SessionId) is null)
		{
			return _registry.WasEnded(request.SessionId)
				? RefusedFlush(UiSessionErrorCodes.SessionClosed, "This session has ended.")
				: RefusedFlush(UiSessionErrorCodes.SessionNotFound, "There is no session with that id.");
		}

		if (!_registry.IsAttached(request.SessionId, connectionId))
		{
			return RefusedFlush(UiSessionErrorCodes.SessionForbidden,
				"This connection is not attached to that session.");
		}

		if (!_contexts.TryGetValue(request.SessionId, out var context))
		{
			return RefusedFlush(UiSessionErrorCodes.SessionNotFound, "There is no session with that id.");
		}

		var flushed = new UiSessionFlushedEvent { SessionId = request.SessionId, FlushId = request.FlushId };
		context.ProviderPump.Enqueue(ct => FlushOnProviderAsync(context, connectionId, flushed, ct));

		return new FlushUiSessionResponse { Accepted = true };
	}

	private async Task FlushOnProviderAsync(
		SessionContext context,
		string connectionId,
		UiSessionFlushedEvent flushed,
		CancellationToken cancellationToken)
	{
		try
		{
			await context.Provider.FlushAsync(context.SessionId, cancellationToken).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			return;
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			UiSessionLog.ProviderCallFailed(_logger, context.SessionId, "flush", exception);
		}

		// Answered even when the provider failed: the client waits for it before saving, and what was reported
		// up to here is already queued ahead of it on the outbound pump.
		context.Outbound.Enqueue(ct => _transport.SendToConnection(connectionId, flushed, ct));
	}

	private bool IsRefusedWhileLocked(SessionContext context, UiSurface surface, string eventName)
	{
		return _lockState?.IsLocked == true
			&& context.Provider.GatedByHostLock
			&& surface.Kind is UiSurfaceKinds.Widget or UiSurfaceKinds.Dialog
			&& !string.Equals(eventName, UiComponentEvents.Reveal, StringComparison.Ordinal);
	}

	private void ReportLocked(UiSurface surface, string eventName, string? actingClientId)
	{
		if (string.IsNullOrEmpty(actingClientId) || !_discreteEvents.Contains(eventName))
		{
			return;
		}

		var evt = UiEventFeedback.Failed(ActionExecutionErrorCodes.HostLocked,
			AppStrings.Errors.Common.HostLocked(),
			surface,
			eventName);

		_ = _transport.SendToGroup(UiClientGroups.For(actingClientId), evt);
	}

	public bool IsClientAttached(string providerId, string sessionId, string clientId)
	{
		if (string.IsNullOrEmpty(clientId)
			|| !Owns(providerId, sessionId)
			|| !_contexts.TryGetValue(sessionId, out var context))
		{
			return false;
		}

		string[] connections;
		lock (context.Gate)
		{
			connections =
			[
				.. context.ClientsByConnection
					.Where(pair => string.Equals(pair.Value, clientId, StringComparison.Ordinal))
					.Select(pair => pair.Key)
			];
		}

		return connections.Any(connectionId => _registry.IsAttached(sessionId, connectionId));
	}

	public string? TakeRecentEventConnection(string providerId, string sessionId, string clientId, TimeSpan within)
	{
		if (string.IsNullOrEmpty(clientId)
			|| !Owns(providerId, sessionId)
			|| !_contexts.TryGetValue(sessionId, out var context))
		{
			return null;
		}

		var since = _timeProvider.GetUtcNow() - within;
		(string ConnectionId, DateTimeOffset At)[] candidates;
		lock (context.Gate)
		{
			candidates =
			[
				.. context.LastEventByConnection
					.Where(pair => pair.Value >= since
						&& context.ClientsByConnection.TryGetValue(pair.Key, out var owner)
						&& string.Equals(owner, clientId, StringComparison.Ordinal))
					.Select(pair => (pair.Key, pair.Value))
			];
		}

		foreach (var candidate in candidates.OrderByDescending(candidate => candidate.At))
		{
			if (!_registry.IsAttached(sessionId, candidate.ConnectionId))
			{
				continue;
			}

			lock (context.Gate)
			{
				if (context.LastEventByConnection.TryGetValue(candidate.ConnectionId, out var at) && at == candidate.At)
				{
					context.LastEventByConnection.Remove(candidate.ConnectionId);
					return candidate.ConnectionId;
				}
			}
		}

		return null;
	}

	public UiSurface? SurfaceOf(string sessionId)
	{
		return _registry.Find(sessionId)?.Surface;
	}

	public async Task<UiRawJson?> FirstTreeAsync(string sessionId, CancellationToken cancellationToken)
	{
		if (!_contexts.TryGetValue(sessionId, out var context) || !_registry.HoldForHost(sessionId))
		{
			return null;
		}

		return await context.FirstTree.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
	}

	public IUiHostObservation? ObserveHost(string sessionId, IUiHostObserver observer)
	{
		ArgumentNullException.ThrowIfNull(observer);
		if (!_contexts.TryGetValue(sessionId, out var context) || !_registry.HoldForHost(sessionId))
		{
			return null;
		}

		lock (context.Gate)
		{
			context.HostObservers.Add(observer);
		}

		// A session that ended between the lookup and the add has already told its observers.
		if (!_contexts.ContainsKey(sessionId))
		{
			lock (context.Gate)
			{
				context.HostObservers.Remove(observer);
			}

			return null;
		}

		// The broker keeps no tree past the first, so an observer joining later is served the next snapshot,
		// which is the one already on its way when there is one.
		RequestSnapshotUnlessOneIsComing(context);
		return new HostObservation(this, context, observer);
	}

	public bool DispatchHostEvent(string sessionId, UiSessionEventCommand command)
	{
		if (!_contexts.TryGetValue(sessionId, out var context))
		{
			return false;
		}

		context.ProviderPump.Enqueue(ct => DispatchEventAsync(context, command, ct, true));
		return true;
	}

	public UiSessionIngestResult PublishSnapshot(string providerId, string sessionId, UiRawJson tree)
	{
		return Ingest(providerId, sessionId, tree, UiPayloadShape.Tree);
	}

	public UiSessionIngestResult PublishPatch(string providerId, string sessionId, UiRawJson patch)
	{
		return Ingest(providerId, sessionId, patch, UiPayloadShape.Patch);
	}

	public void PublishFault(string providerId, string sessionId, string code, string? message)
	{
		if (!Owns(providerId, sessionId))
		{
			return;
		}

		// The provider's own text never reaches the client - it may carry an exception type, a stack
		// trace or a host path - but it is the only description of what went wrong, so it is logged.
		UiSessionLog.ProviderReportedFault(_logger, sessionId, providerId, code, message);

		_registry.TryInvalidate(sessionId, UiSessionErrorCodes.ProviderFaulted, ProviderFaultMessage, true);
	}

	public void PublishReload(string providerId, string sessionId)
	{
		if (!Owns(providerId, sessionId))
		{
			return;
		}

		UiSessionLog.ProviderReloaded(_logger, sessionId, providerId);

		_registry.TryInvalidate(sessionId, UiSessionErrorCodes.ProviderReloaded, ProviderReloadedMessage, true);
	}

	public UiSessionIngestResult PublishParameterValues(
		string providerId,
		string sessionId,
		IReadOnlyDictionary<string, JsonElement> values)
	{
		ArgumentNullException.ThrowIfNull(values);

		var session = _registry.Find(sessionId);
		if (session is null
			|| !string.Equals(session.ProviderId, providerId, StringComparison.Ordinal)
			|| !_contexts.TryGetValue(sessionId, out var context))
		{
			return UiSessionIngestResult.Reject(UiSessionErrorCodes.SessionNotFound,
				"That session is not open for this provider.");
		}

		if (ConfiguredActionOf(session.Surface) is not { } action)
		{
			UiSessionLog.ParameterValuesIgnored(_logger, sessionId, providerId);
			return UiSessionIngestResult.Accept();
		}

		var accepted = ReportedParameterValueFilter.Filter(action.Parameters, values, out var dropped);
		if (dropped.Count > 0)
		{
			UiSessionLog.ParameterValuesDropped(_logger, sessionId, providerId, dropped);
		}

		if (accepted.Count == 0)
		{
			return UiSessionIngestResult.Accept();
		}

		if (JsonSerializer.SerializeToUtf8Bytes(accepted).Length > context.MaxTreeBytes)
		{
			return UiSessionIngestResult.Reject(UiSessionErrorCodes.PayloadTooLarge,
				"The reported values are larger than the host can relay.");
		}

		var group = UiSessionGroups.For(sessionId);
		var message = new UiSessionParameterValuesReportedEvent { SessionId = sessionId, Values = accepted };
		context.Outbound.Enqueue(ct => _transport.SendToGroup(group, message, ct));

		return UiSessionIngestResult.Accept();
	}

	private IActionDefinition? ConfiguredActionOf(UiSurface surface)
	{
		if (!string.Equals(surface.Kind, UiSurfaceKinds.Config, StringComparison.Ordinal)
			|| AttributeText(surface, UiConfigSurfaceAttributes.EntryPoint) != UiConfigEntryPoints.ActionConfig
			|| AttributeText(surface, UiConfigSurfaceAttributes.IntegrationId) is not { Length: > 0 } integrationId
			|| AttributeText(surface, UiConfigSurfaceAttributes.ActionId) is not { Length: > 0 } actionId)
		{
			return null;
		}

		return _integrations.FindAction(integrationId, actionId);
	}

	private static string? AttributeText(UiSurface surface, string name)
	{
		return surface.Attributes.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.String
			? value.GetString()
			: null;
	}

	public void SweepDraining()
	{
		_registry.SweepDraining();
	}

	public void Dispose()
	{
		_registry.Ended -= OnSessionEnded;
		_pluginSessions.SessionEnded -= OnPluginSessionEnded;
		_integrations.AvailabilityChanged -= OnIntegrationAvailabilityChanged;
	}

	private static UiSendEventResponse Refused(string code, string message)
	{
		return new UiSendEventResponse { Accepted = false, Code = code, Message = message };
	}

	private static FlushUiSessionResponse RefusedFlush(string code, string message)
	{
		return new FlushUiSessionResponse { Accepted = false, Code = code, Message = message };
	}

	private bool Owns(string providerId, string sessionId)
	{
		var session = _registry.Find(sessionId);
		return session is not null && string.Equals(session.ProviderId, providerId, StringComparison.Ordinal);
	}

	private UiSessionIngestResult Ingest(string providerId, string sessionId, UiRawJson payload, UiPayloadShape shape)
	{
		if (!Owns(providerId, sessionId))
		{
			return UiSessionIngestResult.Reject(UiSessionErrorCodes.SessionNotFound,
				"That session is not open for this provider.");
		}

		if (!_contexts.TryGetValue(sessionId, out var context))
		{
			return UiSessionIngestResult.Reject(UiSessionErrorCodes.SessionNotFound,
				"That session is not open for this provider.");
		}

		// Only the host's own providers may declare host-sized icons; plugin trees keep the protocol limit.
		var maxResourceBytes = context.Provider is InProcessUiSessionProvider
			? HostUiResourceLimits.MaxHostIconResourceBytes
			: ProtocolLimits.MaxUiResourceBytes;
		var scan = UiPayloadValidator.Scan(payload.Utf8.Span, shape, maxResourceBytes, context.MaxTreeBytes);
		var decision = shape == UiPayloadShape.Tree
			? _registry.EvaluateSnapshot(sessionId, scan)
			: _registry.EvaluatePatch(sessionId, scan);

		switch (decision.Action)
		{
			case UiRelayAction.Deliver when shape == UiPayloadShape.Tree:
				Interlocked.Exchange(ref context.SnapshotsDelivered,
					Interlocked.Read(ref context.SnapshotsRequested));
				DeliverSnapshot(context, payload, decision.ToRevision);
				context.Ready.TrySetResult(UiSessionOpenTicket.Opened(sessionId));
				return UiSessionIngestResult.Accept();

			case UiRelayAction.Deliver:
				DeliverPatch(context, payload, decision.FromRevision, decision.ToRevision);
				return UiSessionIngestResult.Accept();

			case UiRelayAction.Resync:
				RequestResync(context);
				return UiSessionIngestResult.Reject(decision.Code!, "The host asked for a fresh tree instead.");

			case UiRelayAction.Terminate:
				_registry.TryInvalidate(sessionId,
					decision.Code!,
					decision.Code == UiSessionErrorCodes.RateLimited
						? "This view produced updates faster than the host can relay them."
						: "This view is larger than the host can relay.",
					decision.Retryable);
				return UiSessionIngestResult.Reject(decision.Code!, "The session was ended.");

			case UiRelayAction.Reject:
				return UiSessionIngestResult.Reject(decision.Code!, "The host refused this payload.");

			default:
				return UiSessionIngestResult.Accept();
		}
	}

	private void DeliverSnapshot(SessionContext context, UiRawJson tree, int revision)
	{
		string[] pending;
		bool toGroup;

		context.FirstTree.TrySetResult(tree);

		lock (context.Gate)
		{
			pending = [.. context.PendingAttachments];
			context.PendingAttachments.Clear();
			// A tree built for a late join can already carry a patch the registry will now ignore as stale,
			// so whoever is attached gets it too unless they already hold this revision.
			toGroup = context.EstablishedAttachments.Count > 0
				&& (pending.Length == 0 || context.ResyncRequested || context.GroupRevision != revision);
			context.ResyncRequested = false;
			context.GroupRevision = revision;

			foreach (var connectionId in pending)
			{
				context.EstablishedAttachments.Add(connectionId);
			}
		}

		NotifyHostObservers(context, observer => observer.OnSnapshot(tree, revision));

		var group = UiSessionGroups.For(context.SessionId);
		var message = new UiSessionTreeUpdatedEvent
		{
			SessionId = context.SessionId, Revision = revision, Tree = tree
		};

		context.Outbound.Enqueue(async ct =>
		{
			if (toGroup)
			{
				await _transport.SendToGroup(group, message, ct).ConfigureAwait(false);
			}

			// The tree reaches a newly attached client before that client can receive a group patch: the
			// unicast and the group join are one ordered step, never two racing ones.
			foreach (var connectionId in pending)
			{
				await _transport.SendToConnection(connectionId, message, ct).ConfigureAwait(false);
				await _transport.AddToGroup(connectionId, group, ct).ConfigureAwait(false);
			}
		});
	}

	private void DeliverPatch(SessionContext context, UiRawJson patch, int fromRevision, int toRevision)
	{
		var group = UiSessionGroups.For(context.SessionId);
		var message = new UiSessionPatchedEvent
		{
			SessionId = context.SessionId,
			FromRevision = fromRevision,
			ToRevision = toRevision,
			Patch = patch
		};

		lock (context.Gate)
		{
			context.GroupRevision = toRevision;
		}

		NotifyHostObservers(context, observer => observer.OnPatch(patch, fromRevision, toRevision));
		context.Outbound.Enqueue(ct => _transport.SendToGroup(group, message, ct));
	}

	private void NotifyHostObservers(SessionContext context, Action<IUiHostObserver> notify)
	{
		IUiHostObserver[] observers;
		lock (context.Gate)
		{
			if (context.HostObservers.Count == 0)
			{
				return;
			}

			observers = [.. context.HostObservers];
		}

		foreach (var observer in observers)
		{
			try
			{
				notify(observer);
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				UiSessionLog.ProviderCallFailed(_logger, context.SessionId, "host observer", exception);
			}
		}
	}

	private void RequestResync(SessionContext context)
	{
		lock (context.Gate)
		{
			context.ResyncRequested = true;
		}

		RequestSnapshot(context);
	}

	/// <summary>
	/// Asks for a tree only when none is already on its way. <see cref="DeliverSnapshot" /> reads the
	/// pending attachments as it delivers rather than as it was asked, so an outstanding request already
	/// serves whoever has attached since - and a second one only puts the same tree in front of everyone
	/// attached twice. Opening and attaching race (opening runs on the provider pump, attaching arrives
	/// as its own client message), so either can be the one that finds a request already outstanding.
	/// A resync deliberately does not come through here: that one is asked for precisely because the
	/// tree in flight is the one being replaced.
	/// </summary>
	private void RequestSnapshotUnlessOneIsComing(SessionContext context)
	{
		if (Interlocked.Read(ref context.SnapshotsRequested) != Interlocked.Read(ref context.SnapshotsDelivered))
		{
			return;
		}

		RequestSnapshot(context);
	}

	// Armed on every outstanding request, not only the first: a provider that answers the opening
	// snapshot and then stops answering resync requests would otherwise leave the client permanently
	// stale with no invalidation at all, which is the frozen UI in its quietest form.
	private void RequestSnapshot(SessionContext context)
	{
		var ticket = Interlocked.Increment(ref context.SnapshotsRequested);
		context.ProviderPump.Enqueue(ct => RequestSnapshotAsync(context, ct));
		_ = ArmSnapshotDeadlineAsync(context, ticket);
	}

	private async Task RequestSnapshotAsync(SessionContext context, CancellationToken cancellationToken)
	{
		// An attach queues its snapshot behind the provider open, so a declined open has already ended the
		// session by the time this runs, and the provider no longer knows the id.
		if (_registry.Find(context.SessionId) is null)
		{
			return;
		}

		try
		{
			await context.Provider.RequestSnapshotAsync(context.SessionId, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			UiSessionLog.ProviderCallFailed(_logger, context.SessionId, "snapshot", exception);
			FaultSession(context.SessionId, exception);
		}
	}

	private async Task DispatchEventAsync(
		SessionContext context,
		UiSessionEventCommand command,
		CancellationToken cancellationToken,
		bool grantsBrowser = false)
	{
		if (grantsBrowser && _discreteEvents.Contains(command.Name))
		{
			_browserGrants?.Grant(context.ProviderId);
		}

		try
		{
			await context.Provider.DispatchEventAsync(context.SessionId, command, cancellationToken)
				.ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			UiSessionLog.ProviderCallFailed(_logger, context.SessionId, "event", exception);
			FaultSession(context.SessionId, exception);
		}
	}

	private async Task OpenOnProviderAsync(
		SessionContext context,
		string providerId,
		string sessionId,
		UiSurface surface)
	{
		try
		{
			var outcome = await context.Provider.OpenAsync(new UiSessionOpenCommand
					{
						SessionId = sessionId, Surface = surface, UiModelVersion = UiModelVersions.Current
					},
					CancellationToken.None)
				.ConfigureAwait(false);

			if (!outcome.Accepted)
			{
				UiSessionLog.ProviderDeclinedOpen(_logger,
					sessionId,
					providerId,
					surface.Kind,
					outcome.RejectionCode ?? UiSessionErrorCodes.ProviderRejected);

				var declined = UiSessionOpenTicket.Rejected(
					outcome.RejectionCode ?? UiSessionErrorCodes.ProviderRejected,
					"The provider declined to serve that surface.");

				// Ready continues on another thread, so the session is invalidated before Ready completes:
				// whoever awaited it must never find the declined session still attachable.
				context.Declined = declined;
				_registry.TryInvalidate(sessionId,
					UiSessionErrorCodes.ProviderRejected,
					"The provider declined to serve that surface.",
					false);
				context.Ready.TrySetResult(declined);
				return;
			}

			_registry.MarkOpen(sessionId);
			RequestSnapshotUnlessOneIsComing(context);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			UiSessionLog.ProviderCallFailed(_logger, sessionId, "open", exception);
			FaultSession(sessionId, exception);
		}
	}

	private static async Task DisposePumpsAsync(SessionContext context)
	{
		await context.ProviderPump.DisposeAsync().ConfigureAwait(false);
		await context.Outbound.DisposeAsync().ConfigureAwait(false);
	}

	private async Task ArmSnapshotDeadlineAsync(SessionContext context, long ticket)
	{
		try
		{
			await Task.Delay(ProtocolTimeouts.CapabilityInvoke, _timeProvider, CancellationToken.None)
				.ConfigureAwait(false);

			if (Interlocked.Read(ref context.SnapshotsDelivered) >= ticket)
			{
				return;
			}

			_registry.TryInvalidate(context.SessionId,
				UiSessionErrorCodes.ProviderTimeout,
				"The provider of this view did not answer in time.",
				true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			UiSessionLog.ProviderCallFailed(_logger, context.SessionId, "deadline", exception);
		}
	}

	private async Task ArmOpenDeadlineAsync(SessionContext context)
	{
		try
		{
			var timeout = Task.Delay(ProtocolTimeouts.CapabilityInvoke, _timeProvider, CancellationToken.None);
			await Task.WhenAny(context.Ready.Task, timeout).ConfigureAwait(false);

			// Asks whether Ready completed, not which task WhenAny saw first: Ready continues asynchronously,
			// so a timer firing inline can win the race after the session has already opened.
			if (!context.Ready.Task.IsCompleted)
			{
				// Only bites while the session is still waiting for its provider. A session already ended
				// for another reason is gone from the registry, so a dead provider is never reported twice
				// under two different codes.
				_registry.TryInvalidate(context.SessionId,
					UiSessionErrorCodes.ProviderTimeout,
					"The provider of this view did not answer in time.",
					true);
			}
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			UiSessionLog.ProviderCallFailed(_logger, context.SessionId, "deadline", exception);
		}
	}

	// A call that failed because the link is already gone is that disconnection, not a second, separate
	// fault: reporting it as one would race the plugin session registry's own verdict and let the client
	// see either code for one death.
	private void FaultSession(string sessionId, Exception exception)
	{
		_registry.TryInvalidate(sessionId,
			exception is UiProviderDisconnectedException
				? UiSessionErrorCodes.ProviderDisconnected
				: UiSessionErrorCodes.ProviderFaulted,
			exception is UiProviderDisconnectedException ? ProviderDisconnectedMessage : ProviderFaultMessage,
			true);
	}

	// Matched on the plugin session id rather than the plugin id, the way PluginWebSocketEndpoint guards
	// the asset path: Detached fires for every socket drop and Pruned fires for the session a reconnect
	// replaced, so a plugin id alone would let one connection's teardown kill the UI sessions its own
	// replacement had already opened.
	private void OnPluginSessionEnded(object? sender, PluginSessionEndedEventArgs e)
	{
		foreach (var context in _contexts.Values)
		{
			if (string.Equals(context.PluginSessionId, e.SessionId, StringComparison.Ordinal))
			{
				_registry.TryInvalidate(context.SessionId,
					UiSessionErrorCodes.ProviderDisconnected,
					ProviderDisconnectedMessage,
					true);
			}
		}
	}

	private static int MaxTreeBytesFor(IUiSessionProvider provider, UiSurface surface)
	{
		return provider is InProcessUiSessionProvider && IsWidgetOwnSurface(surface)
			? HostUiResourceLimits.MaxHostWidgetTreeBytes
			: ProtocolLimits.MaxUiTreeBytes;
	}

	private static bool IsWidgetOwnSurface(UiSurface surface)
	{
		return surface.Kind switch
		{
			UiSurfaceKinds.Widget or UiSurfaceKinds.Preview => true,
			UiSurfaceKinds.Config => surface.Attributes.TryGetValue(UiConfigSurfaceAttributes.EntryPoint,
					out var entryPoint)
				&& entryPoint.ValueKind == JsonValueKind.String
				&& entryPoint.GetString() is UiConfigEntryPoints.WidgetConfig or UiConfigEntryPoints.WidgetSetup,
			_ => false
		};
	}

	private string? CurrentPluginSessionId(string providerId)
	{
		return _pluginSessions.Snapshot()
			.FirstOrDefault(session => string.Equals(session.PluginId, providerId, StringComparison.Ordinal))
			?.SessionId;
	}

	private void OnIntegrationAvailabilityChanged(object? sender, IntegrationAvailabilityChangedEventArgs e)
	{
		if (e.IsAvailable)
		{
			return;
		}

		InvalidateProvider(e.IntegrationId,
			UiSessionErrorCodes.ProviderUnavailable,
			"The integration serving this view is no longer available.");

		foreach (var session in _registry.SessionsForVirtualWidgetsOf(e.IntegrationId))
		{
			_registry.TryInvalidate(session.SessionId,
				UiSessionErrorCodes.ProviderUnavailable,
				"The integration serving this view is no longer available.",
				true);
		}
	}

	public void InvalidateWidgetSessions(Guid widgetId)
	{
		foreach (var session in _registry.SessionsForWidget(widgetId.ToString()))
		{
			_registry.TryInvalidate(session.SessionId,
				UiSessionErrorCodes.WidgetReconfigured,
				"The widget was reconfigured and its view has to be built again.",
				true);
		}
	}

	public void CloseWidgetSessions(Guid widgetId, string reason)
	{
		foreach (var session in _registry.SessionsForWidget(widgetId.ToString(), true))
		{
			_registry.TryClose(session.SessionId, reason);
		}
	}

	private void InvalidateProvider(string providerId, string code, string message)
	{
		foreach (var session in _registry.SessionsForProvider(providerId))
		{
			_registry.TryInvalidate(session.SessionId, code, message, true);
		}
	}

	private void OnSessionEnded(object? sender, UiSessionEndedEventArgs e)
	{
		if (!_contexts.TryRemove(e.Session.SessionId, out var context))
		{
			return;
		}

		var invalidated = e.Reason == UiSessionEndReason.Invalidated
			? new UiSessionInvalidatedEvent
			{
				SessionId = e.Session.SessionId,
				Code = e.Code ?? UiSessionErrorCodes.ProviderFaulted,
				Message = e.Message ?? ProviderFaultMessage,
				Retryable = e.Retryable
			}
			: null;

		var closed = invalidated is null
			? new UiSessionClosedEvent { SessionId = e.Session.SessionId, Reason = e.Message }
			: null;

		// Every terminal transition puts exactly one message in front of every attached client before the
		// session disappears. A session that vanishes silently leaves a client rendering a tree nothing
		// will ever update again - the frozen UI this whole path exists to prevent. Addressed per
		// connection rather than through the group, because a client that attached but has not been added
		// to the group yet must still hear about it, and must hear about it only once.
		var recipients = e.Session.Attachments;
		context.Outbound.Enqueue(async ct =>
		{
			foreach (var connectionId in recipients)
			{
				if (invalidated is not null)
				{
					await _transport.SendToConnection(connectionId, invalidated, ct).ConfigureAwait(false);
				}
				else
				{
					await _transport.SendToConnection(connectionId, closed!, ct).ConfigureAwait(false);
				}
			}
		});

		context.Ready.TrySetResult(context.Declined
			?? UiSessionOpenTicket.Rejected(e.Code ?? UiSessionErrorCodes.SessionClosed,
				e.Message ?? "The session ended."));
		context.FirstTree.TrySetResult(null);
		NotifyHostObservers(context, observer => observer.OnEnded(e.Reason, e.Code, e.Retryable));

		_ = TearDownAsync(context, e.Reason, e.Message ?? string.Empty);
	}

	private async Task TearDownAsync(SessionContext context, UiSessionEndReason reason, string message)
	{
		try
		{
			// Closed on every terminal transition, invalidation included. The provider's session object
			// owns a pump and its event subscriptions, and IUiProvider promises it is disposed when the
			// session ends "including when the host tears it down after a fault"; skipping the close for
			// an invalidation left both alive for the rest of the process.
			var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			context.ProviderPump.Enqueue(async ct =>
			{
				try
				{
					await context.Provider.CloseAsync(context.SessionId, message, ct).ConfigureAwait(false);
				}
				finally
				{
					completion.TrySetResult();
				}
			});

			await completion.Task.ConfigureAwait(false);
			await DisposePumpsAsync(context).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			UiSessionLog.ProviderCallFailed(_logger, context.SessionId, "close", exception);
		}
	}

	private sealed class SessionContext
	{
		// Counters rather than properties so Interlocked can address them.
		public long SnapshotsRequested;

		public long SnapshotsDelivered;

		public required string SessionId { get; init; }

		public required string ProviderId { get; init; }

		public required IUiSessionProvider Provider { get; init; }

		public required int MaxTreeBytes { get; init; }

		// The plugin session this UI session was opened under, or null for an in-process provider.
		public required string? PluginSessionId { get; init; }

		public required UiSessionWorkPump Outbound { get; init; }

		// Provider-bound calls run here rather than on the caller's thread, so no realtime operation and
		// no plugin inbound pump ever waits on a provider.
		public required UiSessionWorkPump ProviderPump { get; init; }

		public object Gate { get; } = new();

		public List<string> PendingAttachments { get; } = [];

		public HashSet<string> EstablishedAttachments { get; } = new(StringComparer.Ordinal);

		public Dictionary<string, string> ClientsByConnection { get; } = new(StringComparer.Ordinal);

		public Dictionary<string, DateTimeOffset> LastEventByConnection { get; } = new(StringComparer.Ordinal);

		public bool ResyncRequested { get; set; }

		public int GroupRevision { get; set; }

		public TaskCompletionSource<UiSessionOpenTicket> Ready { get; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public TaskCompletionSource<UiRawJson?> FirstTree { get; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public List<IUiHostObserver> HostObservers { get; } = [];

		public UiSessionOpenTicket? Declined { get; set; }
	}

	private sealed class HostObservation : IUiHostObservation
	{
		private readonly UiSessionBroker _broker;
		private readonly SessionContext _context;
		private readonly IUiHostObserver _observer;
		private int _disposed;

		public HostObservation(UiSessionBroker broker, SessionContext context, IUiHostObserver observer)
		{
			_broker = broker;
			_context = context;
			_observer = observer;
		}

		public void RequestResync()
		{
			if (Volatile.Read(ref _disposed) == 0 && _broker._contexts.ContainsKey(_context.SessionId))
			{
				_broker.RequestResync(_context);
			}
		}

		public void Dispose()
		{
			if (Interlocked.Exchange(ref _disposed, 1) != 0)
			{
				return;
			}

			lock (_context.Gate)
			{
				_context.HostObservers.Remove(_observer);
			}
		}
	}
}
