using MacroDeck.Localization;

namespace MacroDeck.Sdk.AiAgents;

/// <summary>One answer of an <see cref="AiAgentRequest" />.</summary>
public sealed record AiAgentRequestOption
{
	/// <summary>A valid resource local id, unique within the request.</summary>
	public required string Id { get; init; }

	/// <summary>The text on the option, cut to 200 characters.</summary>
	public required LocalizedText Label { get; init; }

	/// <summary>What choosing it means, cut to 1000 characters.</summary>
	public LocalizedText? Description { get; init; }

	/// <summary>How the option is emphasized.</summary>
	public AiAgentOptionStyle Style { get; init; }
}
