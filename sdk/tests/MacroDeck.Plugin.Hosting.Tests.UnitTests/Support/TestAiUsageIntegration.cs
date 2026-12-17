using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.AiAgents;

namespace MacroDeck.Plugin.Hosting.Tests.UnitTests.Support;

internal sealed class TestAiUsageIntegration(params AiAgentUsageAccount[] accounts)
	: IPluginIntegration, IAiAgentUsageProvider
{
	public event EventHandler<AiAgentChangedEventArgs>? Changed
	{
		add { }
		remove { }
	}

	public Task<IReadOnlyList<AiAgentUsageAccount>> GetUsageAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<AiAgentUsageAccount>>(accounts);
	}

	public IReadOnlyList<IActionDefinition> Actions { get; } = [];

	public Task InitializeAsync(IIntegrationContext context)
	{
		return Task.CompletedTask;
	}

	public Task ShutdownAsync()
	{
		return Task.CompletedTask;
	}
}
