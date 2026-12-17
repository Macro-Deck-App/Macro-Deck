using MacroDeck.Localization;

namespace MacroDeck.Sdk.AiAgents;

/// <summary>One session of an AI agent, as <see cref="IAiAgentSessionProvider.GetSessionsAsync" /> reports
/// it. Only the id, the title and the status are required; whatever is left out is not shown.</summary>
/// <remarks>Names and titles are cut to 200 characters, the description and the activity to 1000.</remarks>
public sealed record AiAgentSession
{
	/// <summary>A valid resource local id, unique within the provider. Keep it for as long as the session
	/// exists: a widget that shows one chosen session stores it.</summary>
	public required string Id { get; init; }

	/// <summary>What the user knows the session by.</summary>
	public required string Title { get; init; }

	/// <summary>What the session is about.</summary>
	public string? Description { get; init; }

	/// <summary>The agent that runs the session, when the provider offers several.</summary>
	public string? AgentName { get; init; }

	/// <summary>Shown next to the session and its requests, so that sessions of different agents can be told
	/// apart. Without one, or when it cannot be resolved, the host shows the integration's own icon.</summary>
	public AiAgentIcon? Icon { get; init; }

	/// <summary>Accent colour of this session as <c>#rrggbb</c>, for a provider whose agents have colours of
	/// their own. Without one the provider's <see cref="IAiAgentProvider.AccentColor" /> applies.</summary>
	public string? AccentColor { get; init; }

	/// <summary>The model in use.</summary>
	public string? Model { get; init; }

	/// <summary>One of <see cref="AiAgentSessionKinds" />, or a value of the provider's own. The host shows a
	/// value it does not know as "Other".</summary>
	public string? Kind { get; init; }

	/// <summary>The project the session works on.</summary>
	public string? Project { get; init; }

	/// <summary>The directory the session works in.</summary>
	public string? WorkingDirectory { get; init; }

	/// <summary>What the session is doing. A session with a pending request is shown as waiting whatever this
	/// says.</summary>
	public required AiAgentSessionStatus Status { get; init; }

	/// <summary>The current step in a few words, e.g. "Running tests".</summary>
	public LocalizedText? Activity { get; init; }

	/// <summary>When the session started.</summary>
	public DateTimeOffset? StartedAt { get; init; }

	/// <summary>When the session last did something. Sessions are sorted by it.</summary>
	public DateTimeOffset? LastActivityAt { get; init; }

	/// <summary>The <see cref="AiAgentUsageAccount.Id" /> the session counts towards.</summary>
	public string? AccountId { get; init; }

	/// <summary>Whether the session takes a follow-up prompt right now. Only read from an
	/// <see cref="IAiAgentSessionControlProvider" />.</summary>
	public bool AcceptsPrompts { get; init; }

	/// <summary>The controls that work right now. Only read from an
	/// <see cref="IAiAgentSessionControlProvider" />.</summary>
	public IReadOnlyList<AiAgentSessionControl> SupportedControls { get; init; } = [];
}
