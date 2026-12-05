using System.Text.Json;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Errors;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeckHost.Application.Applications;
using MacroDeckHost.Application.Plugins;

namespace MacroDeckHost.Plugins.Capabilities.Callbacks;

public sealed class PluginBrowserCallbacks(HostBrowserService browser, IPluginBrowserAccessPolicy accessPolicy)
{
	public bool IsSupportedFor(string pluginId)
	{
		return accessPolicy.IsAllowed(pluginId) && browser.IsSupported;
	}

	public HostCallbackResult? Admit(string pluginId)
	{
		return accessPolicy.IsAllowed(pluginId)
			? null
			: HostCallbackResult.Fail(ProtocolErrorCodes.BrowserNotAllowed,
				ProtocolErrorMessages.For(ProtocolErrorCodes.BrowserNotAllowed));
	}

	public HostCallbackResult Execute(string pluginId, HostInvokePayload payload)
	{
		if (payload.Operation != HostOperations.Browser.Open
			|| Read(payload) is not { Url: not null } arguments
			|| !ExternalUrls.TryNormalizeWebUrl(arguments.Url, out var url))
		{
			return HostCallbackResult.Fail(ProtocolErrorCodes.InvalidPayload,
				ProtocolErrorMessages.For(ProtocolErrorCodes.InvalidPayload));
		}

		var result = browser.Open(pluginId, url);
		return HostCallbackResult.Ok(new BrowserOpenResultDto { Result = result.ToString() });
	}

	private static BrowserOpenArguments? Read(HostInvokePayload payload)
	{
		try
		{
			return payload.Arguments?.Deserialize<BrowserOpenArguments>(PluginProtocolJson.Options);
		}
		catch (JsonException)
		{
			return null;
		}
	}
}

public sealed class PluginBrowserInvokeRunner(
	IPluginCallbackRouter router,
	PluginBrowserCallbacks callbacks,
	Serilog.ILogger logger)
	: PluginBackgroundInvokeRunner(router, logger.ForContext<PluginBrowserInvokeRunner>(), "browser")
{
	protected override Task<HostCallbackResult?> AdmitAsync(
		string pluginId,
		HostInvokePayload payload,
		CancellationToken cancellationToken)
	{
		return Task.FromResult(callbacks.Admit(pluginId));
	}

	protected override Task<HostCallbackResult> ExecuteAsync(
		string pluginId,
		HostInvokePayload payload,
		CancellationToken cancellationToken)
	{
		return Task.FromResult(callbacks.Execute(pluginId, payload));
	}
}
