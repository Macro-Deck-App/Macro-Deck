namespace MacroDeck.Sdk.AiAgents;

/// <summary>Says what <see cref="IAiAgentProvider.Changed" /> is about.</summary>
/// <param name="section">The part that changed, or <c>null</c> when any of them may have.</param>
public sealed class AiAgentChangedEventArgs(AiAgentDataSection? section = null) : EventArgs
{
	/// <summary>The part that changed, or <c>null</c> when any of them may have.</summary>
	public AiAgentDataSection? Section { get; } = section;
}
