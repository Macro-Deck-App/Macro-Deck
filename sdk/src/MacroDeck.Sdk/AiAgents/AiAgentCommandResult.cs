using MacroDeck.Localization;

namespace MacroDeck.Sdk.AiAgents;

/// <summary>What became of an answer, a prompt or a session control.</summary>
/// <param name="Status">Whether it took effect.</param>
/// <param name="Message">Why not, shown to the user, or <c>null</c>.</param>
public sealed record AiAgentCommandResult(AiAgentCommandStatus Status, LocalizedText? Message = null)
{
	/// <summary>It took effect.</summary>
	public static AiAgentCommandResult Accepted { get; } = new(AiAgentCommandStatus.Accepted);

	/// <summary>The request was already settled.</summary>
	public static AiAgentCommandResult NoLongerPending { get; } = new(AiAgentCommandStatus.NoLongerPending);

	/// <summary>It had no effect, for the given reason.</summary>
	public static AiAgentCommandResult Rejected(LocalizedText? message = null)
	{
		return new AiAgentCommandResult(AiAgentCommandStatus.Rejected, message);
	}
}
