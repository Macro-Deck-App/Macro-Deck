namespace MacroDeck.Sdk.AiAgents;

/// <summary>What <see cref="IAiAgentSessionControlProvider.ControlSessionAsync" /> can do with a
/// session.</summary>
public enum AiAgentSessionControl
{
	/// <summary>Ends what the session is doing.</summary>
	Stop = 0,

	/// <summary>Halts the session so that it can be resumed.</summary>
	Pause = 1,

	/// <summary>Continues a paused session.</summary>
	Resume = 2
}
