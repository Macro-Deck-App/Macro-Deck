using System.Text.Json.Serialization;
using MacroDeck.Localization;
using MacroDeck.Sdk.AiAgents;

namespace MacroDeckHost.Application.Ui.Transport.Messages.Integrations;

public class GetIntegrationAiAgentsRequest
{
	public string IntegrationId { get; set; } = string.Empty;
}

public class GetIntegrationAiAgentsResponse
{
	public bool Found { get; set; }

	public bool Available { get; set; }

	public bool HasSessions { get; set; }

	public bool HasUsage { get; set; }

	public bool IsConnected { get; set; }

	public int PendingRequests { get; set; }

	public List<IntegrationAiAgentSessionDto> Sessions { get; set; } = [];

	public List<IntegrationAiAgentAccountDto> Accounts { get; set; } = [];
}

public class IntegrationAiAgentSessionDto
{
	public string Ref { get; set; } = string.Empty;

	public string Title { get; set; } = string.Empty;

	public string? AgentName { get; set; }

	public string? Model { get; set; }

	public string? Project { get; set; }

	[JsonConverter(typeof(JsonStringEnumConverter))]
	public AiAgentSessionStatus Status { get; set; }

	public DateTimeOffset? LastActivityAt { get; set; }

	public int PendingRequests { get; set; }

	public bool IsStale { get; set; }
}

public class IntegrationAiAgentAccountDto
{
	public string Ref { get; set; } = string.Empty;

	public string Name { get; set; } = string.Empty;

	public string? Plan { get; set; }

	[JsonConverter(typeof(JsonStringEnumConverter))]
	public AiAgentUsageAvailability Availability { get; set; }

	public LocalizedText? StatusMessage { get; set; }

	public DateTimeOffset? UpdatedAt { get; set; }

	public bool IsStale { get; set; }

	public List<IntegrationAiAgentLimitDto> Limits { get; set; } = [];
}

public class IntegrationAiAgentLimitDto
{
	public string Ref { get; set; } = string.Empty;

	public LocalizedText Name { get; set; }

	public string Scope { get; set; } = string.Empty;

	public double? UsedPercent { get; set; }

	public DateTimeOffset? ResetsAt { get; set; }
}
