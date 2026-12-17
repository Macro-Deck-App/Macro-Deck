namespace MacroDeck.Sdk.AiAgents;

/// <summary>The parts of an AI agent provider's data the host reads separately.</summary>
public enum AiAgentDataSection
{
	/// <summary>What <see cref="IAiAgentSessionProvider.GetSessionsAsync" /> returns.</summary>
	Sessions = 0,

	/// <summary>What <see cref="IAiAgentInteractionProvider.GetPendingRequestsAsync" /> returns.</summary>
	Requests = 1,

	/// <summary>What <see cref="IAiAgentUsageProvider.GetUsageAsync" /> returns.</summary>
	Usage = 2
}
