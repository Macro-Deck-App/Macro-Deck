namespace MacroDeck.Sdk.AiAgents;

/// <summary>Implemented by integrations that report the sessions of AI agents: chats, coding agents,
/// autonomous agents, background tasks.</summary>
public interface IAiAgentSessionProvider : IAiAgentProvider
{
	/// <summary>The sessions worth showing: the active ones and the recently finished ones.</summary>
	/// <remarks>
	/// Return an empty list only when there are no sessions; throw when the read fails. The host keeps
	/// showing the last sessions it has after a failed read and marks them as out of date. A session whose
	/// id is not a valid resource local id, or that repeats an earlier id, is skipped. At most 100 sessions
	/// are kept, those with the latest activity first. Let <see cref="OperationCanceledException" /> propagate.
	/// </remarks>
	Task<IReadOnlyList<AiAgentSession>> GetSessionsAsync(CancellationToken cancellationToken);
}
