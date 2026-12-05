namespace MacroDeckHost.Integrations.GitHub.State;

internal sealed record GitHubRepository
{
	public required string FullName { get; init; }

	public string? Description { get; init; }

	public string? Url { get; init; }

	public bool Private { get; init; }

	public string? DefaultBranch { get; init; }

	public string? Language { get; init; }

	public long Stars { get; init; }

	public long Forks { get; init; }

	public long Watchers { get; init; }

	public long OpenIssues { get; init; }

	public long OpenPullRequests { get; init; }

	public DateTimeOffset? PushedAt { get; init; }
}

internal sealed record GitHubReleaseAsset(string Name, long DownloadCount, long Size, string? Url);

internal sealed record GitHubRelease
{
	public required long Id { get; init; }

	public required string TagName { get; init; }

	public string? Name { get; init; }

	public string? Url { get; init; }

	public bool Draft { get; init; }

	public bool Prerelease { get; init; }

	public string? Author { get; init; }

	public DateTimeOffset? PublishedAt { get; init; }

	public GitHubList<GitHubReleaseAsset> Assets { get; init; } = GitHubList<GitHubReleaseAsset>.Empty;

	public long Downloads => Assets.Sum(asset => asset.DownloadCount);
}

internal sealed record GitHubLatestRelease(GitHubRelease? Release);

internal sealed record GitHubDeploymentStatus
{
	public required long Id { get; init; }

	public required string State { get; init; }

	public string? Description { get; init; }

	public string? Url { get; init; }

	public DateTimeOffset? CreatedAt { get; init; }
}

internal sealed record GitHubDeployment
{
	public required long Id { get; init; }

	public required string Environment { get; init; }

	public string? Ref { get; init; }

	public string? Sha { get; init; }

	public string? Creator { get; init; }

	public DateTimeOffset? CreatedAt { get; init; }

	public GitHubDeploymentStatus? LatestStatus { get; init; }
}

internal sealed record GitHubEnvironment(string Name, string? Url, DateTimeOffset? UpdatedAt);

internal sealed record GitHubSecurityAlert
{
	public required long Number { get; init; }

	public required string Tool { get; init; }

	public string State { get; init; } = "open";

	public string? Severity { get; init; }

	public string? Summary { get; init; }

	public string? Package { get; init; }

	public string? Url { get; init; }

	public DateTimeOffset? CreatedAt { get; init; }
}

internal sealed record GitHubComparison(string Status, int AheadBy, int BehindBy, int TotalCommits, string? Url);

internal sealed record GitHubCommitStatus(string Context, string State, string? Description, string? Url);

internal sealed record GitHubCombinedStatus(string State, int TotalCount, GitHubList<GitHubCommitStatus> Statuses);

internal sealed record GitHubCheckRun(long Id, string Name, string Status, string? Conclusion, string? Url);

internal sealed record GitHubCheckRuns(long Total, GitHubList<GitHubCheckRun> Items);

internal sealed record GitHubProjectItem
{
	public required string Id { get; init; }

	public required string Title { get; init; }

	public required string Type { get; init; }

	public string? Status { get; init; }

	public long? Number { get; init; }

	public string? Repository { get; init; }

	public string? Url { get; init; }

	public string? State { get; init; }
}

internal sealed record GitHubProject(string Title, string? Url, long TotalCount, GitHubList<GitHubProjectItem> Items);

internal sealed record GitHubTrafficDay(DateOnly Date, long Count, long Uniques);

internal sealed record GitHubTraffic(long Count, long Uniques, GitHubList<GitHubTrafficDay> Days);

internal sealed record GitHubWorkflow(long Id, string Name, string Path, string State, string? Url);

internal sealed record GitHubWorkflowRun
{
	public required long Id { get; init; }

	public required string Name { get; init; }

	public required string Status { get; init; }

	public string? Conclusion { get; init; }

	public long WorkflowId { get; init; }

	public string? Path { get; init; }

	public int RunNumber { get; init; }

	public int RunAttempt { get; init; } = 1;

	public string? Event { get; init; }

	public string? Branch { get; init; }

	public string? HeadSha { get; init; }

	public string? Actor { get; init; }

	public string? Url { get; init; }

	public DateTimeOffset? CreatedAt { get; init; }

	public DateTimeOffset? UpdatedAt { get; init; }

	public DateTimeOffset? RunStartedAt { get; init; }

	public bool IsCompleted => string.Equals(Status, "completed", StringComparison.Ordinal);

	public bool IsFailed
		=> Conclusion is "failure" or "timed_out" or "startup_failure";
}

internal sealed record GitHubWorkflowRuns(long Total, GitHubList<GitHubWorkflowRun> Items);
