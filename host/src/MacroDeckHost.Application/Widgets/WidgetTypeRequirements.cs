using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Integrations;

namespace MacroDeckHost.Application.Widgets;

public interface IWidgetTypeRequirements
{
	bool IsMet(WidgetTypeCatalogEntry entry);
}

public sealed class WidgetTypeRequirements : IWidgetTypeRequirements
{
	private static readonly HashSet<string> _kindCapabilities = new(StringComparer.Ordinal)
	{
		WidgetTypeCapabilities.MusicPlayer,
		WidgetTypeCapabilities.Weather,
		WidgetTypeCapabilities.Calendar,
		WidgetTypeCapabilities.EmailInbox,
		WidgetTypeCapabilities.BatteryProvider
	};

	private readonly IIntegrationRegistry _integrations;
	private readonly IAiAgentRegistry _aiAgents;

	public WidgetTypeRequirements(IIntegrationRegistry integrations, IAiAgentRegistry aiAgents)
	{
		_integrations = integrations;
		_aiAgents = aiAgents;
	}

	public bool IsMet(WidgetTypeCatalogEntry entry)
	{
		ArgumentNullException.ThrowIfNull(entry);

		return entry.Descriptor.RequiresAnyOf is not { Count: > 0 } requirements
			|| requirements.Any(IsProvided);
	}

	private bool IsProvided(WidgetTypeRequirement requirement)
	{
		if (string.Equals(requirement.Capability, WidgetTypeCapabilities.AiAgentProvider, StringComparison.Ordinal))
		{
			return _aiAgents.GetSources().Any(source => Includes(source, requirement.Feature));
		}

		return requirement.Feature is null
			&& _kindCapabilities.Contains(requirement.Capability)
			&& _integrations.Integrations.Any(integration => _integrations.IsEnabled(integration.Id)
				&& ProvidedCapabilityCatalog.For(integration)
					.Any(capability
						=> string.Equals(capability.Kind, requirement.Capability, StringComparison.Ordinal)));
	}

	private static bool Includes(AiAgentSource source, string? feature)
	{
		return feature switch
		{
			null => true,
			WidgetTypeCapabilities.AiAgentFeatures.Sessions => source.HasSessions,
			WidgetTypeCapabilities.AiAgentFeatures.Interactions => source.HasInteractions,
			WidgetTypeCapabilities.AiAgentFeatures.Usage => source.HasUsage,
			_ => false
		};
	}
}
