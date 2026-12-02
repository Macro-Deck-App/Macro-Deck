using System.Globalization;
using MacroDeck.Sdk.Locale;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Application.Locale;

public sealed class InProcessLocaleApi : ILocaleApi, IDisposable
{
	private readonly ILocaleApi _locale;
	private readonly ILogger _logger;
	private readonly Lock _gate = new();
	private readonly List<EventHandler<LanguageChangedEventArgs>> _handlers = [];
	private Task _raising = Task.CompletedTask;
	private bool _disposed;

	public InProcessLocaleApi(ILocaleApi locale, ILogger logger)
	{
		_locale = locale;
		_logger = logger.ForContext<InProcessLocaleApi>();
		_locale.LanguageChanged += OnLanguageChanged;
	}

	public event EventHandler<LanguageChangedEventArgs>? LanguageChanged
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

	public Task<TimeOfDayFormat> GetTimeOfDayFormatAsync(CancellationToken cancellationToken = default)
	{
		return _locale.GetTimeOfDayFormatAsync(cancellationToken);
	}

	public Task<CultureInfo> GetLanguageAsync(CancellationToken cancellationToken = default)
	{
		return _locale.GetLanguageAsync(cancellationToken);
	}

	public void Dispose()
	{
		_locale.LanguageChanged -= OnLanguageChanged;
		lock (_gate)
		{
			_disposed = true;
			_handlers.Clear();
		}
	}

	private void OnLanguageChanged(object? sender, LanguageChangedEventArgs args)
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

	private void Raise(LanguageChangedEventArgs args)
	{
		EventHandler<LanguageChangedEventArgs>[] handlers;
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
				_logger.Warning(exception, "A LanguageChanged handler failed");
			}
		}
	}
}
