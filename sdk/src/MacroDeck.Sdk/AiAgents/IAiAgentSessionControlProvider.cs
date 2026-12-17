namespace MacroDeck.Sdk.AiAgents;

/// <summary>
/// Implemented in addition by session providers whose sessions take follow-up prompts or can be stopped,
/// paused or resumed. Which of these a session supports right now is stated per session in
/// <see cref="AiAgentSession.AcceptsPrompts" /> and <see cref="AiAgentSession.SupportedControls" />; the host
/// offers nothing else.
/// </summary>
/// <remarks>
/// Both methods run only because a user pressed something, and never while the computer is locked. The host
/// never repeats a call on its own. Return <see cref="AiAgentCommandStatus.Rejected" /> for a command that
/// had no effect. A thrown exception or a timeout is shown as an unknown outcome, because the command may
/// have taken effect.
/// </remarks>
public interface IAiAgentSessionControlProvider : IAiAgentSessionProvider
{
	/// <summary>Sends a follow-up prompt to a session with <see cref="AiAgentSession.AcceptsPrompts" />.
	/// Complete as soon as the prompt is handed over, not when the agent has finished answering it.</summary>
	Task<AiAgentCommandResult> SendPromptAsync(string sessionId, string prompt, CancellationToken cancellationToken);

	/// <summary>Stops, pauses or resumes a session that lists <paramref name="control" /> in
	/// <see cref="AiAgentSession.SupportedControls" />.</summary>
	Task<AiAgentCommandResult> ControlSessionAsync(
		string sessionId,
		AiAgentSessionControl control,
		CancellationToken cancellationToken);
}
