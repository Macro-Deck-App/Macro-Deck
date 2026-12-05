using System.Text.Json;
using MacroDeck.Plugin.Hosting.Transport;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Errors;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Links;
using ILogger = Serilog.ILogger;

namespace MacroDeck.Plugin.Hosting.Integrations.HostApis;

internal sealed class RemoteHostBrowser(IHostInvoker invoker, HostStateCache stateCache, ILogger logger)
	: IHostBrowser
{
	private readonly ILogger _logger = logger.ForContext<RemoteHostBrowser>();

	public bool IsSupported => State?.Supported == true;

	private BrowserStateDto? State => stateCache.Get<BrowserStateDto>(Protocol.Callbacks.HostApis.Browser);

	public async Task<HostBrowserOpenResult> OpenAsync(Uri url, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(url);
		if (!url.IsAbsoluteUri || url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps)
		{
			throw new ArgumentException("Only absolute http and https URLs can be opened.", nameof(url));
		}

		cancellationToken.ThrowIfCancellationRequested();

		// A host that pushed no browser state predates the api; one that did answers every call itself, so a
		// plugin without host:browser learns NotAllowed rather than Unsupported.
		if (State is null)
		{
			return HostBrowserOpenResult.Unsupported;
		}

		try
		{
			var data = await invoker.InvokeAsync(Protocol.Callbacks.HostApis.Browser,
					HostOperations.Browser.Open,
					new BrowserOpenArguments { Url = url.AbsoluteUri },
					cancellationToken)
				.ConfigureAwait(false);
			return Parse(data);
		}
		catch (HostInvocationException exception)
		{
			cancellationToken.ThrowIfCancellationRequested();
			_logger.Debug("Macro Deck did not open a web page: {Code}", exception.Code);
			return exception.Code switch
			{
				ProtocolErrorCodes.BrowserNotAllowed => HostBrowserOpenResult.NotAllowed,
				ProtocolErrorCodes.RateLimited or ProtocolErrorCodes.QueueOverflow => HostBrowserOpenResult.Throttled,
				_ => HostBrowserOpenResult.Unsupported
			};
		}
	}

	private static HostBrowserOpenResult Parse(JsonElement? data)
	{
		BrowserOpenResultDto? result;
		try
		{
			result = data?.Deserialize<BrowserOpenResultDto>(PluginProtocolJson.Options);
		}
		catch (JsonException)
		{
			return HostBrowserOpenResult.Unsupported;
		}

		return result?.Result switch
		{
			nameof(HostBrowserOpenResult.Opened) => HostBrowserOpenResult.Opened,
			nameof(HostBrowserOpenResult.HostLocked) => HostBrowserOpenResult.HostLocked,
			nameof(HostBrowserOpenResult.OutsideInteraction) => HostBrowserOpenResult.OutsideInteraction,
			_ => HostBrowserOpenResult.Unsupported
		};
	}
}
