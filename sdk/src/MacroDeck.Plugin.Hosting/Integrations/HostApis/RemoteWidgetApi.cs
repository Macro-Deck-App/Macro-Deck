using System.Text.Json;
using MacroDeck.Plugin.Hosting.Transport;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Errors;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Widgets;
using Serilog;

namespace MacroDeck.Plugin.Hosting.Integrations.HostApis;

/// <summary>Proxies <see cref="IWidgetApi"/> over <c>host.invoke</c> against <see cref="HostApis.Widgets"/>.
/// <see cref="GetWidgets"/> and <see cref="Exists"/> are served from <see cref="HostStateCache"/>;
/// <see cref="ApplyAsync"/> is a real round trip.</summary>
internal sealed class RemoteWidgetApi : IWidgetApi, IDisposable
{
	private readonly IHostInvoker _invoker;
	private readonly PluginConnectionState _connectionState;
	private readonly HostStateCache _stateCache;
	private readonly ILogger _logger;
	private readonly Lock _gate = new();
	private readonly List<Subscription> _subscriptions = [];
	private Task _raising = Task.CompletedTask;

	public RemoteWidgetApi(
		IHostInvoker invoker,
		PluginConnectionState connectionState,
		HostStateCache stateCache,
		ILogger? logger = null)
	{
		_invoker = invoker;
		_connectionState = connectionState;
		_stateCache = stateCache;
		_logger = (logger ?? Log.Logger).ForContext<RemoteWidgetApi>();
		Lifecycle = new LifecycleView(this);
		_stateCache.WidgetsChanged += OnWidgetsChanged;
	}

	public IWidgetApi Lifecycle { get; }

	public event EventHandler? WidgetsChanged
	{
		add => Subscribe(value, false);
		remove => Unsubscribe(value, false);
	}

	public void ReleaseLifecycleHandlers()
	{
		lock (_gate)
		{
			_subscriptions.RemoveAll(subscription => subscription.Lifecycle);
		}
	}

	public void Dispose()
	{
		_stateCache.WidgetsChanged -= OnWidgetsChanged;
	}

	public IReadOnlyList<WidgetTargetInfo> GetWidgets()
	{
		return _stateCache.GetList<WidgetTargetInfo>(Protocol.Callbacks.HostApis.Widgets);
	}

	public bool Exists(string widgetId)
	{
		return GetWidgets().Any(widget => string.Equals(widget.Id, widgetId, StringComparison.Ordinal));
	}

	public async Task<bool> ApplyAsync(WidgetAppearanceRequest request, CancellationToken cancellationToken = default)
	{
		// Negotiated null (no session yet) is treated as v1, defensively - the older, narrower shape a
		// host that has not yet told us its version can be assumed to still understand.
		object arguments = _connectionState.NegotiatedVersion is >= 2
			? ToV2(request)
			: ToV1(request);

		var result = await _invoker.InvokeAsync(Protocol.Callbacks.HostApis.Widgets,
			HostOperations.Widgets.Apply,
			arguments,
			cancellationToken);
		return result?.Deserialize<bool>(PluginProtocolJson.Options) ?? false;
	}

	// SetStateAsync/AdvanceStateAsync are deliberately left on their interface defaults: an explicit
	// state write needs a new Widgets operation and DTOs in the plugin protocol, a separate versioned
	// surface this change does not touch. A remote plugin influences state by providing it instead.

	public Task InvalidateIconAsync(string actionId, CancellationToken cancellationToken = default)
	{
		return _invoker.InvokeAsync(Protocol.Callbacks.HostApis.Widgets,
			HostOperations.Widgets.InvalidateIcon,
			new WidgetsInvalidateIconArguments { ActionId = actionId },
			cancellationToken);
	}

	public async Task<WidgetDataSnapshot?> GetWidgetDataAsync(
		string widgetId,
		CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrEmpty(widgetId);

		JsonElement? result;
		try
		{
			result = await _invoker.InvokeAsync(Protocol.Callbacks.HostApis.Widgets,
					HostOperations.Widgets.GetData,
					new WidgetsGetDataArguments { WidgetId = widgetId },
					cancellationToken)
				.ConfigureAwait(false);
		}
		catch (HostInvocationException exception) when (exception.Code == ProtocolErrorCodes.CapabilityUnsupported)
		{
			// A Macro Deck that predates the operation: the documented answer is "not known".
			return null;
		}

		return result?.Deserialize<WidgetDataDto?>(PluginProtocolJson.Options) is { } data
			? new WidgetDataSnapshot(data.WidgetId, data.WidgetTypeId, data.Data.Clone())
			{
				Placement = ToPlacement(data.Placement)
			}
			: null;
	}

	public async Task<WidgetDataWriteResult> SetWidgetDataAsync(
		string widgetId,
		JsonElement data,
		CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrEmpty(widgetId);

		try
		{
			await _invoker.InvokeAsync(Protocol.Callbacks.HostApis.Widgets,
					HostOperations.Widgets.SetData,
					new WidgetsSetDataArguments { WidgetId = widgetId, Data = data },
					cancellationToken)
				.ConfigureAwait(false);
		}
		catch (HostInvocationException exception) when (WriteErrorOf(exception.Code) is { } error)
		{
			return WidgetDataWriteResult.Failed(error, exception.Message);
		}

		return WidgetDataWriteResult.Succeeded();
	}

	public async Task<OwnedWidgetList?> GetOwnedWidgetsAsync(CancellationToken cancellationToken = default)
	{
		JsonElement? result;
		try
		{
			result = await _invoker.InvokeAsync(Protocol.Callbacks.HostApis.Widgets,
					HostOperations.Widgets.ListOwned,
					null,
					cancellationToken)
				.ConfigureAwait(false);
		}
		catch (HostInvocationException exception) when (exception.Code == ProtocolErrorCodes.CapabilityUnsupported)
		{
			return null;
		}

		return result?.Deserialize<WidgetsListOwnedResult?>(PluginProtocolJson.Options) is { } list
			? new OwnedWidgetList
			{
				Widgets =
				[
					.. list.Widgets.Select(widget => new OwnedWidget
					{
						WidgetId = widget.WidgetId, WidgetTypeId = widget.WidgetTypeId
					})
				],
				IsTruncated = list.Truncated
			}
			: null;
	}

	private static WidgetDataWriteError? WriteErrorOf(string code)
	{
		return code switch
		{
			ProtocolErrorCodes.CapabilityUnsupported => WidgetDataWriteError.Unsupported,
			ProtocolErrorCodes.WidgetNotFound => WidgetDataWriteError.NotFound,
			ProtocolErrorCodes.WidgetNotOwned => WidgetDataWriteError.NotOwned,
			ProtocolErrorCodes.WidgetDataInvalid => WidgetDataWriteError.InvalidData,
			ProtocolErrorCodes.PayloadTooLarge => WidgetDataWriteError.TooLarge,
			ProtocolErrorCodes.RateLimited => WidgetDataWriteError.RateLimited,
			_ => null
		};
	}

	private static WidgetGridPlacement? ToPlacement(WidgetGridPlacementDto? dto)
	{
		return dto is null
			? null
			: new WidgetGridPlacement
			{
				ProfileId = dto.ProfileId,
				FolderId = dto.FolderId,
				Column = dto.Column,
				Row = dto.Row,
				ColumnSpan = dto.ColumnSpan,
				RowSpan = dto.RowSpan,
				FolderColumns = dto.FolderColumns,
				FolderRows = dto.FolderRows,
				IsPinned = dto.IsPinned
			};
	}

	private void OnWidgetsChanged()
	{
		// Raised off the receive loop and in push order, so a slow or throwing handler cannot stall the connection.
		lock (_gate)
		{
			_raising = _raising.ContinueWith(_ => Raise(),
				CancellationToken.None,
				TaskContinuationOptions.None,
				TaskScheduler.Default);
		}
	}

	private void Raise()
	{
		Subscription[] subscriptions;
		lock (_gate)
		{
			subscriptions = [.. _subscriptions];
		}

		foreach (var subscription in subscriptions)
		{
			try
			{
				subscription.Handler(this, EventArgs.Empty);
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				_logger.Warning(exception, "A WidgetsChanged handler failed");
			}
		}
	}

	private void Subscribe(EventHandler? handler, bool lifecycle)
	{
		if (handler is null)
		{
			return;
		}

		lock (_gate)
		{
			_subscriptions.Add(new Subscription(handler, lifecycle));
		}
	}

	private void Unsubscribe(EventHandler? handler, bool lifecycle)
	{
		if (handler is null)
		{
			return;
		}

		lock (_gate)
		{
			var index = _subscriptions.FindLastIndex(subscription =>
				subscription.Lifecycle == lifecycle && subscription.Handler == handler);
			if (index >= 0)
			{
				_subscriptions.RemoveAt(index);
			}
		}
	}

	private static WidgetsApplyArgumentsV1 ToV1(WidgetAppearanceRequest request)
	{
		return new WidgetsApplyArgumentsV1
		{
			WidgetId = request.WidgetId,
			Patch = ToPatchDto(request.Patch),
			State = StateSelectorOf(request.ResolveStateIds()),
			ClearProperties = [.. request.ClearProperties.Select(property => (int)property)]
		};
	}

	private static WidgetsApplyArgumentsV2 ToV2(WidgetAppearanceRequest request)
	{
		return new WidgetsApplyArgumentsV2
		{
			WidgetId = request.WidgetId,
			Patch = ToPatchDto(request.Patch),
			StateIds = request.ResolveStateIds(),
			ClearProperties = [.. request.ClearProperties.Select(property => (int)property)]
		};
	}

	private static WidgetAppearancePatchDto ToPatchDto(WidgetAppearancePatch patch)
	{
		return new WidgetAppearancePatchDto
		{
			Label = patch.Label,
			BackgroundColor = patch.BackgroundColor,
			LabelColor = patch.LabelColor,
			IconId = patch.IconId,
			IconFit = patch.IconFit,
			IconZoom = patch.IconZoom,
			IconOffsetX = patch.IconOffsetX,
			IconOffsetY = patch.IconOffsetY,
			IconOpacity = patch.IconOpacity,
			IconColor = patch.IconColor,
			FontFaceId = patch.FontFaceId,
			FontSize = patch.FontSize,
			TextAlign = patch.TextAlign,
			LabelPosition = patch.LabelPosition,
			BorderStyle = patch.BorderStyle,
			BorderColor = patch.BorderColor,
			AccentColor = patch.AccentColor,
			IconAppearance = patch.IconAppearance,
			LabelNumber = patch.LabelNumber,
			SecondaryIconId = patch.SecondaryIconId,
			SecondaryIconFit = patch.SecondaryIconFit,
			SecondaryIconZoom = patch.SecondaryIconZoom,
			SecondaryIconOffsetX = patch.SecondaryIconOffsetX,
			SecondaryIconOffsetY = patch.SecondaryIconOffsetY,
			SecondaryIconOpacity = patch.SecondaryIconOpacity,
			SecondaryIconColor = patch.SecondaryIconColor,
			SecondaryIconPlacement = patch.SecondaryIconPlacement,
			SecondaryIconAppearance = patch.SecondaryIconAppearance
		};
	}

	/// <summary>
	/// The closest a v1 wire request can come to <paramref name="stateIds" />: the legacy selector has no
	/// way to name an arbitrary id, so anything other than the recognised legacy ids falls back to
	/// "current" rather than guessing.
	/// </summary>
	private static int StateSelectorOf(IReadOnlyCollection<string> stateIds)
	{
		if (stateIds.Count != 1)
		{
			return (int)WidgetStateSelectorV1.Current;
		}

		var id = stateIds.First();

		if (WidgetStates.IsAll(id))
		{
			return (int)WidgetStateSelectorV1.Both;
		}

		if (string.Equals(id, "on", StringComparison.Ordinal))
		{
			return (int)WidgetStateSelectorV1.On;
		}

		if (string.Equals(id, "off", StringComparison.Ordinal))
		{
			return (int)WidgetStateSelectorV1.Off;
		}

		return (int)WidgetStateSelectorV1.Current;
	}

	// A private, unobsoleted mirror of the deprecated MacroDeck.Sdk.Widgets.WidgetStateSelector, so the
	// v1 fallback above can name its four values without triggering CS0618 for reading the very enum
	// this compatibility shim exists to translate away from.
	private enum WidgetStateSelectorV1
	{
		Current,
		On,
		Off,
		Both
	}

	private sealed record Subscription(EventHandler Handler, bool Lifecycle);

	private sealed class LifecycleView(RemoteWidgetApi api) : IWidgetApi
	{
		public event EventHandler? WidgetsChanged
		{
			add => api.Subscribe(value, true);
			remove => api.Unsubscribe(value, true);
		}

		public IReadOnlyList<WidgetTargetInfo> GetWidgets()
		{
			return api.GetWidgets();
		}

		public bool Exists(string widgetId)
		{
			return api.Exists(widgetId);
		}

		public Task<bool> ApplyAsync(WidgetAppearanceRequest request, CancellationToken cancellationToken = default)
		{
			return api.ApplyAsync(request, cancellationToken);
		}

		public Task InvalidateIconAsync(string actionId, CancellationToken cancellationToken = default)
		{
			return api.InvalidateIconAsync(actionId, cancellationToken);
		}

		public Task<WidgetDataSnapshot?> GetWidgetDataAsync(
			string widgetId,
			CancellationToken cancellationToken = default)
		{
			return api.GetWidgetDataAsync(widgetId, cancellationToken);
		}

		public Task<WidgetDataWriteResult> SetWidgetDataAsync(
			string widgetId,
			JsonElement data,
			CancellationToken cancellationToken = default)
		{
			return api.SetWidgetDataAsync(widgetId, data, cancellationToken);
		}

		public Task<OwnedWidgetList?> GetOwnedWidgetsAsync(CancellationToken cancellationToken = default)
		{
			return api.GetOwnedWidgetsAsync(cancellationToken);
		}
	}
}
