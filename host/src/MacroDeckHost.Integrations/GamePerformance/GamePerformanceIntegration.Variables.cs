using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.GamePerformance.Variables;

namespace MacroDeckHost.Integrations.GamePerformance;

public sealed partial class GamePerformanceIntegration : IVariableProvider
{
	public IReadOnlyList<VariableDefinition> Variables => GamePerformanceVariables.All;

	public ValueTask<VariableReading> ReadAsync(string localId, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(GamePerformanceVariables.Read(_hub.Snapshot, localId));
	}
}
