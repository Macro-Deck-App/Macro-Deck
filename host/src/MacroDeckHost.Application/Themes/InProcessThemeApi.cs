using MacroDeck.Sdk.Themes;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Application.Themes;

public sealed class InProcessThemeApi : IThemeApi, IDisposable
{
	private readonly IThemeApi _theme;
	private readonly ILogger _logger;
	private readonly Lock _gate = new();
	private readonly List<EventHandler<ThemeChangedEventArgs>> _handlers = [];
	private Task _raising = Task.CompletedTask;
	private bool _disposed;

	public InProcessThemeApi(IThemeApi theme, ILogger logger)
	{
		_theme = theme;
		_logger = logger.ForContext<InProcessThemeApi>();
		_theme.Changed += OnThemeChanged;
	}

	public ThemeInfo? Current => _theme.Current;

	public event EventHandler<ThemeChangedEventArgs>? Changed
	{
		add
		{
			if (value is null)
			{
				return;
			}

			lock (_gate)
			{
				if (!_disposed)
				{
					_handlers.Add(value);
				}
			}
		}
		remove
		{
			if (value is null)
			{
				return;
			}

			lock (_gate)
			{
				var index = _handlers.LastIndexOf(value);
				if (index >= 0)
				{
					_handlers.RemoveAt(index);
				}
			}
		}
	}

	public void Dispose()
	{
		_theme.Changed -= OnThemeChanged;
		lock (_gate)
		{
			_disposed = true;
			_handlers.Clear();
		}
	}

	private void OnThemeChanged(object? sender, ThemeChangedEventArgs args)
	{
		lock (_gate)
		{
			if (_disposed || _handlers.Count == 0)
			{
				return;
			}

			_raising = _raising.ContinueWith(_ => Raise(args),
				CancellationToken.None,
				TaskContinuationOptions.None,
				TaskScheduler.Default);
		}
	}

	private void Raise(ThemeChangedEventArgs args)
	{
		EventHandler<ThemeChangedEventArgs>[] handlers;
		lock (_gate)
		{
			handlers = [.. _handlers];
		}

		foreach (var handler in handlers)
		{
			try
			{
				handler(this, args);
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				_logger.Warning(exception, "A theme Changed handler failed");
			}
		}
	}
}
