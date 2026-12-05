namespace MacroDeckHost.Integrations.GitHub.State;

internal sealed record GitHubStatusComponent(string Id, string Name, string Status);

internal sealed record GitHubStatusIncident
{
	public required string Id { get; init; }

	public required string Name { get; init; }

	public required string Status { get; init; }

	public string? Impact { get; init; }

	public string? Url { get; init; }

	public DateTimeOffset? UpdatedAt { get; init; }
}

internal sealed record GitHubStatusSummary
{
	public required string Indicator { get; init; }

	public string? Description { get; init; }

	public DateTimeOffset? UpdatedAt { get; init; }

	public GitHubList<GitHubStatusComponent> Components { get; init; } = GitHubList<GitHubStatusComponent>.Empty;

	public GitHubList<GitHubStatusIncident> Incidents { get; init; } = GitHubList<GitHubStatusIncident>.Empty;
}
