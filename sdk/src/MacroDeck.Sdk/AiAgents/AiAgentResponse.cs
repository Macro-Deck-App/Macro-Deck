namespace MacroDeck.Sdk.AiAgents;

/// <summary>A user's answer to one <see cref="AiAgentRequest" />. The host has checked it against the request:
/// the kind fits, the options exist and their number is allowed.</summary>
public sealed record AiAgentResponse
{
	/// <summary>The <see cref="AiAgentRequest.Id" /> being answered.</summary>
	public required string RequestId { get; init; }

	/// <summary>What the user did.</summary>
	public required AiAgentResponseKind Kind { get; init; }

	/// <summary>The selected options with <see cref="AiAgentResponseKind.Answer" />, otherwise empty.</summary>
	public IReadOnlyList<string> SelectedOptionIds { get; init; } = [];

	/// <summary>The text for a <see cref="AiAgentRequestKind.Text" /> request, at most 8000 characters,
	/// otherwise <c>null</c>.</summary>
	public string? Text { get; init; }
}
