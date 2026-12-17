using MacroDeck.Localization;

namespace MacroDeck.Sdk.AiAgents;

/// <summary>Something an agent asks the user, as
/// <see cref="IAiAgentInteractionProvider.GetPendingRequestsAsync" /> reports it.</summary>
/// <remarks>
/// A request does not change. To ask something else, withdraw it and report a new one with a new id, so that
/// nobody answers a question they did not see.
/// </remarks>
public sealed record AiAgentRequest
{
	/// <summary>A valid resource local id, unique within the provider and never used again for another
	/// request. A request with an id that was already answered stays hidden.</summary>
	public required string Id { get; init; }

	/// <summary>The <see cref="AiAgentSession.Id" /> that asks, or <c>null</c> when no reported session
	/// does.</summary>
	public string? SessionId { get; init; }

	/// <summary>What kind of answer is expected.</summary>
	public required AiAgentRequestKind Kind { get; init; }

	/// <summary>The question in one line, cut to 200 characters.</summary>
	public required LocalizedText Title { get; init; }

	/// <summary>Everything the user needs to decide, e.g. the full command to run. Cut to 8000 characters; the
	/// user is then told that it was shortened.</summary>
	public LocalizedText? Message { get; init; }

	/// <summary>The answers to choose from, at most 20. Required for
	/// <see cref="AiAgentRequestKind.SingleChoice" /> and <see cref="AiAgentRequestKind.MultipleChoice" />.
	/// For <see cref="AiAgentRequestKind.Approval" /> and <see cref="AiAgentRequestKind.Confirmation" /> they
	/// replace the two default answers, e.g. "Allow once" and "Always allow".</summary>
	public IReadOnlyList<AiAgentRequestOption> Options { get; init; } = [];

	/// <summary>The fewest options to select for <see cref="AiAgentRequestKind.MultipleChoice" />.</summary>
	public int MinSelections { get; init; } = 1;

	/// <summary>The most options to select for <see cref="AiAgentRequestKind.MultipleChoice" />, or
	/// <c>null</c> for all of them.</summary>
	public int? MaxSelections { get; init; }

	/// <summary>The hint in the empty field of a <see cref="AiAgentRequestKind.Text" /> request.</summary>
	public LocalizedText? Placeholder { get; init; }

	/// <summary>When the agent asked.</summary>
	public DateTimeOffset? CreatedAt { get; init; }

	/// <summary>When the request stops being answerable. The host withdraws it then without sending
	/// anything; what an unanswered request means is up to the provider.</summary>
	public DateTimeOffset? ExpiresAt { get; init; }

	/// <summary>Whether the user may dismiss the request without answering it, which arrives as
	/// <see cref="AiAgentResponseKind.Dismiss" />.</summary>
	public bool IsDismissible { get; init; }

	/// <summary>Set it when the provider itself shortened the title, the message or the options, so that the
	/// user is told.</summary>
	public bool IsTruncated { get; init; }
}
