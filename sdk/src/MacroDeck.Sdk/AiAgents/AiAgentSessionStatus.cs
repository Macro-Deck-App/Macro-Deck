namespace MacroDeck.Sdk.AiAgents;

/// <summary>What a session is doing.</summary>
public enum AiAgentSessionStatus
{
	/// <summary>The provider cannot tell.</summary>
	Unknown = 0,

	/// <summary>Open, and waiting for nothing in particular.</summary>
	Idle = 1,

	/// <summary>Working.</summary>
	Running = 2,

	/// <summary>Cannot continue without the user.</summary>
	WaitingForUser = 3,

	/// <summary>Paused, and resumable.</summary>
	Paused = 4,

	/// <summary>Finished.</summary>
	Completed = 5,

	/// <summary>Ended with an error.</summary>
	Failed = 6,

	/// <summary>Ended by the user before it finished.</summary>
	Stopped = 7
}
