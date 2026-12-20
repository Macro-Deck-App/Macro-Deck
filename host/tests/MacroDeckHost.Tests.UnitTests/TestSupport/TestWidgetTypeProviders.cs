using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Infrastructure.Integrations;

namespace MacroDeckHost.Tests.UnitTests.TestSupport;

internal static class TestWidgetTypeProviders
{
	/// <summary>A fresh, empty widget type registry - so a test about something else gets the built-in
	/// types and nothing more.</summary>
	public static IWidgetTypeRegistry Registry()
	{
		return new WidgetTypeRegistry(new RecordingMediator());
	}

	/// <summary>A widget-type-provider host wired to a fresh registry, for tests about something
	/// else.</summary>
	public static WidgetTypeProviderHost Host()
	{
		return new WidgetTypeProviderHost(Registry(), TimeProvider.System, Serilog.Core.Logger.None);
	}

	public static IWidgetTypeRequirements Requirements(IIntegrationRegistry integrations)
	{
		return new WidgetTypeRequirements(integrations, new AiAgentRegistry(integrations, new AiAgentSyncSignal()));
	}
}
