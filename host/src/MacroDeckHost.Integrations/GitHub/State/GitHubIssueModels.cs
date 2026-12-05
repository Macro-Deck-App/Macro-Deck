namespace MacroDeckHost.Integrations.GitHub.State;

internal sealed record GitHubLabel(string Name, string Color);

internal sealed record GitHubIssueSearch(long Total, GitHubList<GitHubIssueItem> Items);

internal sealed record GitHubIssueItem
{
	public required string Id { get; init; }

	public required long Number { get; init; }

	public required string Title { get; init; }

	public required string Url { get; init; }

	public required string Repository { get; init; }

	public bool IsPullRequest { get; init; }

	public string State { get; init; } = "OPEN";

	public bool IsDraft { get; init; }

	public string? Author { get; init; }

	public GitHubList<GitHubLabel> Labels { get; init; } = GitHubList<GitHubLabel>.Empty;

	public GitHubList<string> Assignees { get; init; } = GitHubList<string>.Empty;

	public string? Milestone { get; init; }

	public long Comments { get; init; }

	public DateTimeOffset? CreatedAt { get; init; }

	public DateTimeOffset? UpdatedAt { get; init; }

	public DateTimeOffset? ClosedAt { get; init; }

	public DateTimeOffset? MergedAt { get; init; }

	public string? ReviewDecision { get; init; }

	public string? ChecksState { get; init; }

	public string? Mergeable { get; init; }
}

internal sealed record GitHubIssue
{
	public required long Id { get; init; }

	public required long Number { get; init; }

	public required string Title { get; init; }

	public required string Url { get; init; }

	public string State { get; init; } = "open";

	public bool IsPullRequest { get; init; }

	public string? Author { get; init; }

	public GitHubList<string> Assignees { get; init; } = GitHubList<string>.Empty;

	public GitHubList<GitHubLabel> Labels { get; init; } = GitHubList<GitHubLabel>.Empty;

	public DateTimeOffset? CreatedAt { get; init; }

	public DateTimeOffset? UpdatedAt { get; init; }

	public DateTimeOffset? ClosedAt { get; init; }
}

internal sealed record GitHubPullRequest
{
	public required long Id { get; init; }

	public required long Number { get; init; }

	public required string Title { get; init; }

	public required string Url { get; init; }

	public string State { get; init; } = "open";

	public bool IsDraft { get; init; }

	public string? Author { get; init; }

	public string? Head { get; init; }

	public string? Base { get; init; }

	public DateTimeOffset? CreatedAt { get; init; }

	public DateTimeOffset? UpdatedAt { get; init; }

	public DateTimeOffset? ClosedAt { get; init; }

	public DateTimeOffset? MergedAt { get; init; }
}

internal sealed record GitHubIssueEvent
{
	public required long Id { get; init; }

	public required string Event { get; init; }

	public string? Actor { get; init; }

	public string? Assignee { get; init; }

	public long IssueNumber { get; init; }

	public string? IssueTitle { get; init; }

	public string? IssueUrl { get; init; }

	public bool IsPullRequest { get; init; }

	public DateTimeOffset? CreatedAt { get; init; }
}

internal sealed record GitHubTimelineEvent
{
	public required string Id { get; init; }

	public required string Type { get; init; }

	public string? Actor { get; init; }

	public string? Subject { get; init; }

	public bool SubjectIsTeam { get; init; }

	public DateTimeOffset? CreatedAt { get; init; }
}

internal sealed record GitHubCreatedIssue(long Number, string Url);

internal sealed record GitHubMilestone
{
	public required long Number { get; init; }

	public required string Title { get; init; }

	public string State { get; init; } = "open";

	public long OpenIssues { get; init; }

	public long ClosedIssues { get; init; }

	public DateTimeOffset? DueOn { get; init; }

	public string? Url { get; init; }

	public double Progress => OpenIssues + ClosedIssues == 0 ? 0 : (double)ClosedIssues / (OpenIssues + ClosedIssues);
}
