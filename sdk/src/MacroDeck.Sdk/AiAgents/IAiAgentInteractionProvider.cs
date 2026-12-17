namespace MacroDeck.Sdk.AiAgents;

/// <summary>Implemented by integrations whose agents ask the user something: for a permission, a
/// confirmation, a choice or a text.</summary>
public interface IAiAgentInteractionProvider : IAiAgentProvider
{
	/// <summary>The requests that wait for an answer right now.</summary>
	/// <remarks>
	/// <para>
	/// The list is the truth: a request that is missing from it is no longer shown or answerable anywhere.
	/// Leave a request out as soon as it was answered elsewhere, was withdrawn or has expired, and raise
	/// <see cref="IAiAgentProvider.Changed" />. Throw when the read fails; the host then withdraws the
	/// requests until a read succeeds, because it cannot tell which of them are still open.
	/// </para>
	/// <para>
	/// A request whose id is not a valid resource local id, or that repeats an earlier id, is skipped. At
	/// most 50 requests are kept, the oldest first, and the user is told when there are more.
	/// </para>
	/// </remarks>
	Task<IReadOnlyList<AiAgentRequest>> GetPendingRequestsAsync(CancellationToken cancellationToken);

	/// <summary>Delivers the user's answer to one request.</summary>
	/// <remarks>
	/// <para>
	/// Called only because a user answered this exact request. The host never answers on its own: an expired
	/// request, a timeout, a lost connection or a locked computer only withdraws the request. It never sends
	/// a second answer while the first is still running, and never repeats one.
	/// </para>
	/// <para>
	/// Return <see cref="AiAgentCommandStatus.Accepted" /> when the answer took effect,
	/// <see cref="AiAgentCommandStatus.NoLongerPending" /> when the request was already settled, and
	/// <see cref="AiAgentCommandStatus.Rejected" /> when the answer had no effect and the request is still
	/// open. Throwing, or not completing in time, leaves the outcome unknown: the host blocks the request
	/// until a later <see cref="GetPendingRequestsAsync" /> still lists it.
	/// </para>
	/// </remarks>
	Task<AiAgentCommandResult> RespondAsync(AiAgentResponse response, CancellationToken cancellationToken);
}
