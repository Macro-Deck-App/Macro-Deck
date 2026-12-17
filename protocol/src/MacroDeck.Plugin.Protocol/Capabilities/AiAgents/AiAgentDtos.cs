using MacroDeck.Localization;

namespace MacroDeck.Plugin.Protocol.Capabilities.AiAgents;

/// <summary>The features an <c>ai-agent-provider</c> may support, in any combination. The host offers only
/// what <see cref="AiAgentDescribePayload.Features" /> lists and ignores a name it does not know.</summary>
public static class AiAgentFeatures
{
	/// <summary>The <c>sessions</c> operation.</summary>
	public const string Sessions = "sessions";

	/// <summary>The <c>prompt</c> and <c>control</c> operations.</summary>
	public const string SessionControl = "session-control";

	/// <summary>The <c>requests</c> and <c>respond</c> operations.</summary>
	public const string Interactions = "interactions";

	/// <summary>The <c>usage</c> operation.</summary>
	public const string Usage = "usage";
}

/// <summary>The section names a <c>state.update</c> for <c>ai-agent-provider</c> carries as its local
/// id.</summary>
public static class AiAgentSections
{
	/// <summary>Read <c>sessions</c> again.</summary>
	public const string Sessions = "sessions";

	/// <summary>Read <c>requests</c> again.</summary>
	public const string Requests = "requests";

	/// <summary>Read <c>usage</c> again.</summary>
	public const string Usage = "usage";
}

/// <summary>The full result of the <c>ai-agent-provider</c> capability's <c>describe</c> operation. It
/// carries no sessions, requests or usage: those are read on their own.</summary>
public sealed record AiAgentDescribePayload
{
	public required string ProviderName { get; init; }

	/// <summary>Mirrors the SDK's <c>IAiAgentProvider.AccentColor</c>. Absent from older plugins.</summary>
	public string? AccentColor { get; init; }

	/// <summary>Names from <see cref="AiAgentFeatures" />.</summary>
	public required IReadOnlyList<string> Features { get; init; }
}

/// <summary>Mirrors the SDK's <c>AiAgentSession</c>. <see cref="Status" /> and
/// <see cref="SupportedControls" /> are strings, not enums - see <c>ActionParameterDto</c>'s
/// remarks.</summary>
public sealed record AiAgentSessionDto
{
	public required string Id { get; init; }

	public required string Title { get; init; }

	public string? Description { get; init; }

	public string? AgentName { get; init; }

	/// <summary>Mirrors the SDK's <c>AiAgentSession.Icon</c>. Absent means the integration's own icon.</summary>
	public AiAgentIconDto? Icon { get; init; }

	/// <summary>Mirrors the SDK's <c>AiAgentSession.AccentColor</c>.</summary>
	public string? AccentColor { get; init; }

	public string? Model { get; init; }

	public string? Kind { get; init; }

	public string? Project { get; init; }

	public string? WorkingDirectory { get; init; }

	/// <summary>One of the SDK's <c>AiAgentSessionStatus</c> member names. A name the reader does not know
	/// reads as <c>Unknown</c>.</summary>
	public required string Status { get; init; }

	public LocalizedText? Activity { get; init; }

	public DateTimeOffset? StartedAt { get; init; }

	public DateTimeOffset? LastActivityAt { get; init; }

	public string? AccountId { get; init; }

	public bool AcceptsPrompts { get; init; }

	/// <summary>Names of the SDK's <c>AiAgentSessionControl</c> members. A name the reader does not know is
	/// ignored.</summary>
	public IReadOnlyList<string>? SupportedControls { get; init; }
}

/// <summary>Mirrors the SDK's <c>AiAgentIcon</c>. A type the reader does not know shows the integration's own
/// icon.</summary>
public sealed record AiAgentIconDto
{
	public required string Type { get; init; }

	public required string Reference { get; init; }
}

/// <summary>Result of the <c>sessions</c> operation.</summary>
public sealed record AiAgentSessionsResult
{
	/// <summary>The latest activity first, at most <c>ProtocolLimits.MaxAiAgentSessions</c>.</summary>
	public required IReadOnlyList<AiAgentSessionDto> Sessions { get; init; }

	/// <summary>True when sessions were left out to keep within the limits.</summary>
	public bool Truncated { get; init; }
}

/// <summary>Mirrors the SDK's <c>AiAgentRequestOption</c>.</summary>
public sealed record AiAgentRequestOptionDto
{
	public required string Id { get; init; }

	public required LocalizedText Label { get; init; }

	public LocalizedText? Description { get; init; }

	/// <summary>One of the SDK's <c>AiAgentOptionStyle</c> member names. Absent or unknown reads as
	/// <c>Default</c>.</summary>
	public string? Style { get; init; }
}

/// <summary>Mirrors the SDK's <c>AiAgentRequest</c>.</summary>
public sealed record AiAgentRequestDto
{
	public required string Id { get; init; }

	public string? SessionId { get; init; }

	/// <summary>One of the SDK's <c>AiAgentRequestKind</c> member names. A name the reader does not know
	/// reads as <c>Unknown</c>, which is shown but never answered.</summary>
	public required string Kind { get; init; }

	public required LocalizedText Title { get; init; }

	public LocalizedText? Message { get; init; }

	public IReadOnlyList<AiAgentRequestOptionDto>? Options { get; init; }

	public int MinSelections { get; init; } = 1;

	public int? MaxSelections { get; init; }

	public LocalizedText? Placeholder { get; init; }

	public DateTimeOffset? CreatedAt { get; init; }

	public DateTimeOffset? ExpiresAt { get; init; }

	public bool IsDismissible { get; init; }

	/// <summary>True when the title, the message or the options were shortened, by the provider or to keep
	/// within the limits. The host tells the user.</summary>
	public bool IsTruncated { get; init; }
}

/// <summary>Result of the <c>requests</c> operation: every request that waits for an answer. A request
/// missing from it is no longer answerable.</summary>
public sealed record AiAgentRequestsResult
{
	/// <summary>The oldest first, at most <c>ProtocolLimits.MaxAiAgentRequests</c>.</summary>
	public required IReadOnlyList<AiAgentRequestDto> Requests { get; init; }

	/// <summary>True when requests were left out to keep within the limits.</summary>
	public bool Truncated { get; init; }
}

/// <summary>Mirrors the SDK's <c>AiAgentUsageLimit</c>.</summary>
public sealed record AiAgentUsageLimitDto
{
	public required string Id { get; init; }

	public required LocalizedText Name { get; init; }

	public string? Kind { get; init; }

	public string? Unit { get; init; }

	public string? Currency { get; init; }

	public decimal? Used { get; init; }

	public decimal? Limit { get; init; }

	public decimal? Remaining { get; init; }

	public double? UsedPercent { get; init; }

	public long? WindowSeconds { get; init; }

	public DateTimeOffset? ResetsAt { get; init; }

	public string? Model { get; init; }

	public string? SessionId { get; init; }
}

/// <summary>Mirrors the SDK's <c>AiAgentUsageAccount</c>.</summary>
public sealed record AiAgentUsageAccountDto
{
	public required string Id { get; init; }

	public required string Name { get; init; }

	public string? Plan { get; init; }

	/// <summary>One of the SDK's <c>AiAgentUsageAvailability</c> member names. A name the reader does not
	/// know reads as <c>Unknown</c>.</summary>
	public required string Availability { get; init; }

	public LocalizedText? StatusMessage { get; init; }

	public DateTimeOffset? UpdatedAt { get; init; }

	/// <summary>At most <c>ProtocolLimits.MaxAiAgentUsageLimits</c>.</summary>
	public required IReadOnlyList<AiAgentUsageLimitDto> Limits { get; init; }
}

/// <summary>Result of the <c>usage</c> operation.</summary>
public sealed record AiAgentUsageResult
{
	/// <summary>At most <c>ProtocolLimits.MaxAiAgentUsageAccounts</c>.</summary>
	public required IReadOnlyList<AiAgentUsageAccountDto> Accounts { get; init; }

	/// <summary>True when accounts or limits were left out to keep within the limits.</summary>
	public bool Truncated { get; init; }
}

/// <summary>Arguments for the <c>respond</c> operation: a user's answer to one request.</summary>
public sealed record AiAgentRespondArguments
{
	public required string RequestId { get; init; }

	/// <summary>One of the SDK's <c>AiAgentResponseKind</c> member names except <c>Unknown</c>. Any other
	/// value is refused with <c>INVALID_PAYLOAD</c> and never reaches the provider.</summary>
	public required string Kind { get; init; }

	public IReadOnlyList<string>? SelectedOptionIds { get; init; }

	public string? Text { get; init; }
}

/// <summary>Arguments for the <c>prompt</c> operation.</summary>
public sealed record AiAgentPromptArguments
{
	public required string SessionId { get; init; }

	public required string Prompt { get; init; }
}

/// <summary>Arguments for the <c>control</c> operation.</summary>
public sealed record AiAgentControlArguments
{
	public required string SessionId { get; init; }

	/// <summary>One of the SDK's <c>AiAgentSessionControl</c> member names. Any other value is refused with
	/// <c>INVALID_PAYLOAD</c>.</summary>
	public required string Control { get; init; }
}

/// <summary>Result of <c>respond</c>, <c>prompt</c> and <c>control</c>.</summary>
public sealed record AiAgentCommandResultDto
{
	/// <summary>One of the SDK's <c>AiAgentCommandStatus</c> member names. A name the reader does not know
	/// reads as <c>Unknown</c>, an outcome nobody can tell.</summary>
	public required string Status { get; init; }

	public LocalizedText? Message { get; init; }
}
