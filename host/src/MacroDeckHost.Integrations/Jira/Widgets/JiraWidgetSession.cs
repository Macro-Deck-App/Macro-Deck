using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Events;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Patches;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.Connections;
using MacroDeckHost.Integrations.Jira.State;

namespace MacroDeckHost.Integrations.Jira.Widgets;

internal sealed class JiraWidgetSession : IUiSession
{
	private readonly JiraWidgetOptions _options;
	private readonly IJiraInstances _instances;
	private readonly TimeProvider _time;
	private readonly UiState<JiraViewState> _state;
	private readonly UiState<JiraIconResources> _icons;
	private readonly UiView _view;
	private readonly Lock _sync = new();

	private Func<IUiResourceRegistry?>? _pendingIcons;
	private IUiEventOrigin? _origin;
	private (string EntryId, JiraDemand Demand)? _subscribed;
	private IDisposable? _subscription;
	private bool _disposed;

	public JiraWidgetSession(
		UiSurface surface,
		JiraWidgetOptions options,
		IJiraInstances instances,
		TimeProvider time,
		JiraIconResources icons,
		Func<IUiResourceRegistry?>? pendingIcons,
		string? backgroundColor)
	{
		ArgumentNullException.ThrowIfNull(surface);
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(instances);

		_options = options;
		_instances = instances;
		_time = time;
		_pendingIcons = pendingIcons;
		_icons = new UiState<JiraIconResources>(icons);
		_state = new UiState<JiraViewState>(Resolve());
		_view = new UiView(surface,
			JiraWidgetView.Build(_state,
				options,
				_icons,
				new JiraWidgetCommands(Open),
				UiWidgetSafeArea.RadiusOf(surface),
				backgroundColor));
		_view.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
		_view.HandlerFaulted += (_, fault)
			=> Faulted?.Invoke(this, new UiSessionFaultedEventArgs(fault.Exception.Message, fault.Exception));

		_instances.Changed += OnInstancesChanged;

		Refresh();
	}

	public event EventHandler? Changed;

	public event EventHandler<UiSessionFaultedEventArgs>? Faulted;

	public UiTree BuildTree()
	{
		return _view.Tree;
	}

	public IReadOnlyList<UiPatch> DrainPatches()
	{
		return _view.DrainPatches();
	}

	public void Dispatch(UiEvent uiEvent)
	{
		Deliver(uiEvent, null);
	}

	public void Dispatch(UiEvent uiEvent, IUiEventOrigin origin)
	{
		Deliver(uiEvent, origin);
	}

	public ValueTask DisposeAsync()
	{
		_instances.Changed -= OnInstancesChanged;

		IDisposable? subscription;
		lock (_sync)
		{
			_disposed = true;
			subscription = _subscription;
			_subscription = null;
			_subscribed = null;
		}

		subscription?.Dispose();
		_view.Dispose();

		return ValueTask.CompletedTask;
	}

	private void Deliver(UiEvent uiEvent, IUiEventOrigin? origin)
	{
		lock (_sync)
		{
			_origin = origin;
			try
			{
				_view.Dispatch(uiEvent);
			}
			finally
			{
				_origin = null;
			}
		}
	}

	private void OnInstancesChanged(object? sender, EventArgs args)
	{
		Refresh();
	}

	private UiEventOutcome Open(Uri? url)
	{
		if (url is null)
		{
			return UiEventOutcome.Rejected("Nothing to open.");
		}

		_ = OpenAsync(url, _origin);
		return UiEventOutcome.Accepted;
	}

	private async Task OpenAsync(Uri url, IUiEventOrigin? origin)
	{
		var result = await _instances.OpenAsync(url, CancellationToken.None).ConfigureAwait(false);
		if (result == HostBrowserOpenResult.Opened || origin is null)
		{
			return;
		}

		var message = JiraText.Browser(result);
		await origin.ReportFailureAsync(message).ConfigureAwait(false);
	}

	private JiraSnapshot? Snapshot()
	{
		var all = _instances.Instances;
		return _options.InstanceId is null
			? all.Count > 0 ? all[0] : null
			: _instances.Find(_options.InstanceId);
	}

	private JiraViewState Resolve()
	{
		return JiraViewStateResolver.Resolve(_options, _instances, _time.GetUtcNow(), _time.LocalTimeZone);
	}

	private void Refresh()
	{
		IDisposable? released = null;
		var subscribe = false;
		(string EntryId, JiraDemand Demand)? wanted = null;

		lock (_sync)
		{
			if (_disposed)
			{
				return;
			}

			var snapshot = Snapshot();
			if (snapshot is not null && JiraWidgetSettings.Target(_options, snapshot) is { } target)
			{
				wanted = (snapshot.EntryId, target.Demand);
			}

			if (wanted != _subscribed)
			{
				released = _subscription;
				_subscription = null;
				_subscribed = wanted;
				subscribe = wanted is not null;
			}

			var next = Resolve();
			if (next != _state.Value)
			{
				using (_view.Batch())
				{
					_state.Set(next);
				}
			}

			if (_pendingIcons?.Invoke() is { } registry)
			{
				_pendingIcons = null;
				_ = ResolveIconsAsync(registry);
			}
		}

		released?.Dispose();

		// Subscribe raises the hub event synchronously, so it runs outside this session lock.
		if (subscribe && wanted is { } demand)
		{
			var subscription = _instances.Subscribe(demand.EntryId, demand.Demand);
			lock (_sync)
			{
				if (!_disposed && _subscribed == wanted && _subscription is null)
				{
					_subscription = subscription;
					return;
				}
			}

			subscription.Dispose();
		}
	}

	private async Task ResolveIconsAsync(IUiResourceRegistry registry)
	{
		var icons = await JiraWidgetIcons.ResolveAsync(registry, CancellationToken.None).ConfigureAwait(false);

		lock (_sync)
		{
			if (_disposed)
			{
				return;
			}

			using (_view.Batch())
			{
				_icons.Set(icons);
			}
		}
	}
}
