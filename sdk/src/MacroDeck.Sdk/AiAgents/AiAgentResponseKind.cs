namespace MacroDeck.Sdk.AiAgents;

/// <summary>What the user did with an <see cref="AiAgentRequest" />.</summary>
public enum AiAgentResponseKind
{
	/// <summary>Not an answer. The host never sends it; treat it as invalid, never as an approval.</summary>
	Unknown = 0,

	/// <summary>Allowed or confirmed it.</summary>
	Approve = 1,

	/// <summary>Refused it.</summary>
	Deny = 2,

	/// <summary>Selected options or entered a text.</summary>
	Answer = 3,

	/// <summary>Dismissed it without an answer.</summary>
	Dismiss = 4
}
