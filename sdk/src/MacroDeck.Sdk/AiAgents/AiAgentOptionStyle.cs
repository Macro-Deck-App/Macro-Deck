namespace MacroDeck.Sdk.AiAgents;

/// <summary>How an <see cref="AiAgentRequestOption" /> is emphasized. It has no effect on the
/// answer.</summary>
public enum AiAgentOptionStyle
{
	/// <summary>No emphasis.</summary>
	Default = 0,

	/// <summary>The expected answer.</summary>
	Primary = 1,

	/// <summary>An answer that refuses, or that has consequences.</summary>
	Danger = 2
}
