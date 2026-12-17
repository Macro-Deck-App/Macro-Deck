using MacroDeck.Sdk.AiAgents;

namespace MacroDeckHost.Application.AiAgents;

public interface IAiAgentSyncSignal
{
	event Action<string, AiAgentDataSection?>? Requested;

	void Request(string integrationId, AiAgentDataSection? section);
}

public sealed class AiAgentSyncSignal : IAiAgentSyncSignal
{
	public event Action<string, AiAgentDataSection?>? Requested;

	public void Request(string integrationId, AiAgentDataSection? section)
	{
		if (!string.IsNullOrEmpty(integrationId))
		{
			Requested?.Invoke(integrationId, section);
		}
	}
}
