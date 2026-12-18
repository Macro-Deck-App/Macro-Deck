namespace MacroDeck.Sdk.AiAgents;

/// <summary>Implemented by integrations that report the usage and limits of AI accounts.</summary>
public interface IAiAgentUsageProvider : IAiAgentProvider
{
	/// <summary>The accounts and their limits.</summary>
	/// <remarks>
	/// An account whose usage cannot be read right now stays in the list with
	/// <see cref="AiAgentUsageAvailability.Unavailable" /> and its last known limits. Throw only when nothing
	/// can be reported at all; the host then keeps showing the last usage it has and marks it as out of date.
	/// Accounts and limits whose id is not a valid resource local id, or that repeat an earlier id, are
	/// skipped. At most 32 accounts with 32 limits each are kept.
	/// </remarks>
	Task<IReadOnlyList<AiAgentUsageAccount>> GetUsageAsync(CancellationToken cancellationToken);
}
