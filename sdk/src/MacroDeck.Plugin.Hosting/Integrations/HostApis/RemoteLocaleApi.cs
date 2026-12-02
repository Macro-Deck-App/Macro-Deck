using System.Globalization;
using System.Text.Json;
using MacroDeck.Plugin.Hosting.Transport;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Locale;
using Serilog;

namespace MacroDeck.Plugin.Hosting.Integrations.HostApis;

internal sealed class RemoteLocaleApi : ILocaleApi, IDisposable
{
	private readonly IHostInvoker _invoker;
	private readonly HostStateCache _stateCache;
	private readonly ILogger _logger;
	private readonly Lock _gate = new();
	private readonly List<EventHandler<LanguageChangedEventArgs>> _handlers = [];
	private string? _lastCulture;
	private Task _raising = Task.CompletedTask;

	public RemoteLocaleApi(IHostInvoker invoker, HostStateCache stateCache, ILogger logger)
	{
		_invoker = invoker;
		_stateCache = stateCache;
		_logger = logger.ForContext<RemoteLocaleApi>();
		_stateCache.LocaleChanged += OnLocaleChanged;
		_lastCulture = PushedCulture();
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
				_handlers.Add(value);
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

	public async Task<TimeOfDayFormat> GetTimeOfDayFormatAsync(CancellationToken cancellationToken = default)
	{
		JsonElement? result;
		try
		{
			result = await _invoker.InvokeAsync(Protocol.Callbacks.HostApis.Locale,
				HostOperations.Locale.TimeOfDayFormat,
				null,
				cancellationToken);
		}
		catch (HostInvocationException)
		{
			return await LocalLocaleApi.Instance.GetTimeOfDayFormatAsync(cancellationToken);
		}

		var answer = result?.Deserialize<LocaleTimeOfDayFormatResult>(PluginProtocolJson.Options);
		return new TimeOfDayFormat(CultureOf(answer?.Culture),
			answer?.HourCycle is HourCycles.H12 ? HourCycles.H12 : HourCycles.H23);
	}

	public async Task<CultureInfo> GetLanguageAsync(CancellationToken cancellationToken = default)
	{
		JsonElement? result;
		try
		{
			result = await _invoker.InvokeAsync(Protocol.Callbacks.HostApis.Locale,
				HostOperations.Locale.Language,
				null,
				cancellationToken);
		}
		catch (HostInvocationException)
		{
			return CultureInfo.CurrentUICulture;
		}

		string? culture;
		try
		{
			culture = result?.Deserialize<LocaleLanguageResult>(PluginProtocolJson.Options)?.Culture;
		}
		catch (JsonException)
		{
			culture = null;
		}

		return LanguageOf(culture) ?? CultureInfo.CurrentUICulture;
	}

	public void ReleaseLifecycleHandlers()
	{
		lock (_gate)
		{
			_handlers.Clear();
		}
	}

	public void Dispose()
	{
		_stateCache.LocaleChanged -= OnLocaleChanged;
	}

	private void OnLocaleChanged()
	{
		var culture = PushedCulture();
		if (LanguageOf(culture) is not { } language)
		{
			return;
		}

		lock (_gate)
		{
			var previous = _lastCulture;
			_lastCulture = culture;
			if (previous is null || string.Equals(previous, culture, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			var args = new LanguageChangedEventArgs(language);

			// Raised off the receive loop and in push order, so a slow or throwing handler cannot stall the connection.
			_raising = _raising.ContinueWith(_ => Raise(args),
				CancellationToken.None,
				TaskContinuationOptions.None,
				TaskScheduler.Default);
		}
	}

	private string? PushedCulture()
	{
		return _stateCache.Get<LocaleStateDto>(Protocol.Callbacks.HostApis.Locale)?.Culture is { Length: > 0 } culture
			? culture
			: null;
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

	private static CultureInfo? LanguageOf(string? name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return null;
		}

		try
		{
			return CultureInfo.GetCultureInfo(name);
		}
		catch (CultureNotFoundException)
		{
			return null;
		}
	}

	private static CultureInfo CultureOf(string? name)
	{
		return LanguageOf(name) ?? CultureInfo.CurrentCulture;
	}
}
