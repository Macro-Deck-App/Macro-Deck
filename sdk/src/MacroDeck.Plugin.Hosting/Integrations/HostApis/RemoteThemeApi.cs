using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Sdk.Themes;
using Serilog;

namespace MacroDeck.Plugin.Hosting.Integrations.HostApis;

internal sealed class RemoteThemeApi : IThemeApi, IDisposable
{
	private readonly HostStateCache _stateCache;
	private readonly ILogger _logger;
	private readonly Lock _gate = new();
	private readonly List<Subscription> _subscriptions = [];
	private ThemeInfo? _current;
	private Task _raising = Task.CompletedTask;

	public RemoteThemeApi(HostStateCache stateCache, ILogger logger)
	{
		_stateCache = stateCache;
		_logger = logger.ForContext<RemoteThemeApi>();
		Lifecycle = new LifecycleView(this);
		_stateCache.ThemeChanged += OnThemeChanged;
		Update();
	}

	public IThemeApi Lifecycle { get; }

	public ThemeInfo? Current
	{
		get
		{
			lock (_gate)
			{
				return _current;
			}
		}
	}

	public event EventHandler<ThemeChangedEventArgs>? Changed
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
		_stateCache.ThemeChanged -= OnThemeChanged;
	}

	private void OnThemeChanged()
	{
		if (Update() is not { } theme)
		{
			return;
		}

		var args = new ThemeChangedEventArgs(theme);

		// Raised off the receive loop and in push order, so a slow or throwing handler cannot stall the connection.
		lock (_gate)
		{
			_raising = _raising.ContinueWith(_ => Raise(args),
				CancellationToken.None,
				TaskContinuationOptions.None,
				TaskScheduler.Default);
		}
	}

	private ThemeInfo? Update()
	{
		var theme = ThemeWire.ToTheme(_stateCache.Get<ThemeStateDto>(Protocol.Callbacks.HostApis.Theme));
		lock (_gate)
		{
			if (theme is null || ThemeWire.Same(_current, theme))
			{
				return null;
			}

			_current = theme;
			return theme;
		}
	}

	private void Raise(ThemeChangedEventArgs args)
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
				subscription.Handler(this, args);
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				_logger.Warning(exception, "A theme Changed handler failed");
			}
		}
	}

	private void Subscribe(EventHandler<ThemeChangedEventArgs>? handler, bool lifecycle)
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

	private void Unsubscribe(EventHandler<ThemeChangedEventArgs>? handler, bool lifecycle)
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

	private sealed record Subscription(EventHandler<ThemeChangedEventArgs> Handler, bool Lifecycle);

	private sealed class LifecycleView(RemoteThemeApi api) : IThemeApi
	{
		public ThemeInfo? Current => api.Current;

		public event EventHandler<ThemeChangedEventArgs>? Changed
		{
			add => api.Subscribe(value, true);
			remove => api.Unsubscribe(value, true);
		}
	}
}
