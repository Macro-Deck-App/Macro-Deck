using MacroDeck.Localization;

namespace MacroDeck.Sdk.AiAgents;

/// <summary>One account and its limits, as <see cref="IAiAgentUsageProvider.GetUsageAsync" /> reports
/// them.</summary>
public sealed record AiAgentUsageAccount
{
	/// <summary>A valid resource local id, unique within the provider and stable across restarts, because
	/// widgets store it.</summary>
	public required string Id { get; init; }

	/// <summary>What the user knows the account by, cut to 200 characters.</summary>
	public required string Name { get; init; }

	/// <summary>The subscription or plan, e.g. "Pro".</summary>
	public string? Plan { get; init; }

	/// <summary>Whether the limits are current.</summary>
	public AiAgentUsageAvailability Availability { get; init; } = AiAgentUsageAvailability.Available;

	/// <summary>Why the usage is not available, shown to the user.</summary>
	public LocalizedText? StatusMessage { get; init; }

	/// <summary>When the limits were last brought up to date.</summary>
	public DateTimeOffset? UpdatedAt { get; init; }

	/// <summary>The limits in the order to show them.</summary>
	public IReadOnlyList<AiAgentUsageLimit> Limits { get; init; } = [];
}
