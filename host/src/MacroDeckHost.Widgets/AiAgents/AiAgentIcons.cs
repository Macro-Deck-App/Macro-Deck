using System.Security.Cryptography;
using System.Text;
using MacroDeck.Sdk;
using MacroDeck.Sdk.AiAgents;
using MacroDeck.Ui.Model.Resources;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Plugins.IconPacks;
using MacroDeckHost.Application.Ui.Resources;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Widgets.AiAgents;

internal sealed class AiAgentIcons
{
	private readonly IIntegrationRegistry? _integrations;
	private readonly Dictionary<string, UiResource?> _integrationIcons = new(StringComparer.Ordinal);
	private readonly Dictionary<string, IIntegration> _known = new(StringComparer.Ordinal);
	private readonly ILogger _logger;
	private readonly IPluginIconUiResources? _pluginIcons;
	private readonly IUiResourceStore _resources;
	private readonly Dictionary<(string IntegrationId, string Reference), UiResource?> _sessionIcons = new();
	private readonly Lock _sync = new();

	public AiAgentIcons(
		IUiResourceStore resources,
		IIntegrationRegistry? integrations,
		IPluginIconUiResources? pluginIcons,
		ILogger logger)
	{
		_resources = resources;
		_integrations = integrations;
		_pluginIcons = pluginIcons;
		_logger = logger;
	}

	public event Action? Changed;

	public UiResource? For(string integrationId, AiAgentIcon? icon)
	{
		var integration = _integrations?.Integrations
			.FirstOrDefault(candidate => string.Equals(candidate.Id, integrationId, StringComparison.Ordinal));
		if (integration is null)
		{
			return null;
		}

		Track(integration);

		return (icon is null ? null : Own(integrationId, icon)) ?? Integration(integration);
	}

	public UiResource? For(AiAgentSessionEntry? session)
	{
		return session is null ? null : For(session.IntegrationId, session.Session.Icon);
	}

	private UiResource? Own(string integrationId, AiAgentIcon icon)
	{
		if (_pluginIcons is null
			|| icon.Type != AiAgentIcon.PluginIconType
			|| !PluginIconReferences.TryParse(icon.Reference, out var key, out var name))
		{
			return null;
		}

		var cacheKey = (integrationId, icon.Reference);
		lock (_sync)
		{
			if (_sessionIcons.TryGetValue(cacheKey, out var known))
			{
				return known;
			}

			_sessionIcons[cacheKey] = null;
		}

		// Resolving renders the icon, so it runs off the caller's dispatch lock and refreshes when done.
		_ = Task.Run(() => ResolveAsync(_pluginIcons, cacheKey, key, name));

		return null;
	}

	private async Task ResolveAsync(
		IPluginIconUiResources pluginIcons,
		(string IntegrationId, string Reference) cacheKey,
		string key,
		string name)
	{
		try
		{
			var result = await pluginIcons.GetHandleAsync(cacheKey.IntegrationId, key, name, CancellationToken.None)
				.ConfigureAwait(false);
			if (result is not { Status: PluginIconResourceStatus.Found, Handle: { } handle })
			{
				return;
			}

			lock (_sync)
			{
				_sessionIcons[cacheKey] = handle;
			}

			Changed?.Invoke();
		}
#pragma warning disable CA1031 // A session icon that cannot be resolved falls back to the integration's icon.
		catch (Exception exception)
#pragma warning restore CA1031
		{
			_logger.Debug(exception,
				"Resolving the AI agent session icon {Reference} of {IntegrationId} failed",
				cacheKey.Reference,
				cacheKey.IntegrationId);
		}
	}

	// A plugin that is registered again may ship other icons, so its cached ones go with the old instance.
	private void Track(IIntegration integration)
	{
		lock (_sync)
		{
			if (_known.TryGetValue(integration.Id, out var known) && ReferenceEquals(known, integration))
			{
				return;
			}

			_known[integration.Id] = integration;
			_integrationIcons.Remove(integration.Id);
			foreach (var key in _sessionIcons.Keys.Where(key => key.IntegrationId == integration.Id).ToList())
			{
				_sessionIcons.Remove(key);
			}
		}
	}

	private UiResource? Integration(IIntegration integration)
	{
		var integrationId = integration.Id;
		lock (_sync)
		{
			if (_integrationIcons.TryGetValue(integrationId, out var known))
			{
				return known;
			}
		}

		UiResource? handle = null;
		if (integration is IIntegrationIconProvider provider && provider.GetIcon() is { Length: > 0 } bytes)
		{
			handle = _resources.Register(new UiResourceRegistration
			{
				OwnerId = AiAgentWidgetTypes.OwnerId,
				Name = "integration." + Slug(integrationId),
				MediaType = provider.IconMimeType,
				Content = bytes
			});
		}

		lock (_sync)
		{
			_integrationIcons[integrationId] = handle;
		}

		return handle;
	}

	private static string Slug(string value)
	{
		var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));

		return Convert.ToHexStringLower(hash.AsSpan(0, 8));
	}
}
