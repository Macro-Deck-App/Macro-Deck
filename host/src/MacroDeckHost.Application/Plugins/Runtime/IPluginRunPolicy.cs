using MacroDeckHost.Application.Integrations;

namespace MacroDeckHost.Application.Plugins.Runtime;

public interface IPluginRunPolicy
{
	bool MayRun(string pluginId);
}

public sealed class PluginRunPolicy : IPluginRunPolicy
{
	private readonly IIntegrationRegistry _registry;
	private readonly PluginSetupHolds _setupHolds;

	public PluginRunPolicy(IIntegrationRegistry registry, PluginSetupHolds setupHolds)
	{
		_registry = registry;
		_setupHolds = setupHolds;
	}

	public bool MayRun(string pluginId)
	{
		return !_registry.IsExplicitlyDisabled(pluginId) || _setupHolds.IsHeld(pluginId);
	}
}
