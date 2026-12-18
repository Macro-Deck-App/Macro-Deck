using MacroDeck.Localization;

namespace MacroDeck.Sdk.AiAgents;

/// <summary>
/// One thing that is counted for an account: a rate limit, a quota, a budget, or just a consumption without
/// an upper bound. Set the values the service reports; the host derives what follows from them and shows
/// nothing for what it cannot derive.
/// </summary>
public sealed record AiAgentUsageLimit
{
	/// <summary>A valid resource local id, unique within the account and stable across restarts, because
	/// widgets store it.</summary>
	public required string Id { get; init; }

	/// <summary>What the limit is called, e.g. "Weekly limit", cut to 200 characters.</summary>
	public required LocalizedText Name { get; init; }

	/// <summary>One of <see cref="AiAgentLimitKinds" />, or a value of the provider's own.</summary>
	public string? Kind { get; init; }

	/// <summary>One of <see cref="AiAgentUsageUnits" />, or a unit of the provider's own, which is shown as
	/// written after the number.</summary>
	public string? Unit { get; init; }

	/// <summary>The ISO 4217 code for <see cref="AiAgentUsageUnits.Currency" />, e.g. "EUR".</summary>
	public string? Currency { get; init; }

	/// <summary>The amount used.</summary>
	public decimal? Used { get; init; }

	/// <summary>The amount allowed, or <c>null</c> when there is no upper bound or it is not known.</summary>
	public decimal? Limit { get; init; }

	/// <summary>The amount left, when the service reports it. Otherwise it follows from
	/// <see cref="Limit" /> and <see cref="Used" />.</summary>
	public decimal? Remaining { get; init; }

	/// <summary>The used share from 0 to 100, for services that report nothing else. It may exceed 100.
	/// Otherwise it follows from the amounts.</summary>
	public double? UsedPercent { get; init; }

	/// <summary>The period the limit covers, e.g. five hours, or <c>null</c>.</summary>
	public TimeSpan? Window { get; init; }

	/// <summary>When the used amount drops back, or <c>null</c>.</summary>
	public DateTimeOffset? ResetsAt { get; init; }

	/// <summary>The model the limit applies to, or <c>null</c> for the whole account.</summary>
	public string? Model { get; init; }

	/// <summary>The <see cref="AiAgentSession.Id" /> the limit applies to, or <c>null</c>.</summary>
	public string? SessionId { get; init; }
}
