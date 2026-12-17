namespace MacroDeck.Sdk.AiAgents;

/// <summary>The session kinds the host has a name for. <see cref="AiAgentSession.Kind" /> is not limited to
/// them.</summary>
public static class AiAgentSessionKinds
{
	/// <summary>A conversation with a user.</summary>
	public const string Chat = "chat";

	/// <summary>An agent that works on code.</summary>
	public const string Coding = "coding";

	/// <summary>An agent that pursues a goal on its own.</summary>
	public const string Autonomous = "autonomous";

	/// <summary>A task that runs in the background.</summary>
	public const string BackgroundTask = "background-task";
}
