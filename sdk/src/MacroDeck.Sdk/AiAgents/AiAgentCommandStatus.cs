namespace MacroDeck.Sdk.AiAgents;

/// <summary>Whether an answer, a prompt or a session control took effect.</summary>
public enum AiAgentCommandStatus
{
	/// <summary>The provider cannot tell. The host treats it like a timeout.</summary>
	Unknown = 0,

	/// <summary>It took effect.</summary>
	Accepted = 1,

	/// <summary>The request was already settled: answered elsewhere, withdrawn or expired. This answer had no
	/// effect.</summary>
	NoLongerPending = 2,

	/// <summary>It had no effect, and trying again is safe.</summary>
	Rejected = 3
}
