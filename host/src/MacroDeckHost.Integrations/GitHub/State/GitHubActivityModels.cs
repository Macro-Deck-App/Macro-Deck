using MacroDeckHost.Integrations.GitHub.Auth;

namespace MacroDeckHost.Integrations.GitHub.State;

internal sealed record GitHubViewer
{
	public required string Login { get; init; }

	public string? Name { get; init; }

	public long Id { get; init; }

	public string? AvatarUrl { get; init; }

	public string? Url { get; init; }

	public required GitHubGrantedScopes Scopes { get; init; }
}

internal sealed record GitHubContributionDay(DateOnly Date, int Count, int Level, string? Color);

internal sealed record GitHubContributions(long Total, GitHubList<GitHubContributionDay> Days);

internal sealed record GitHubNotification
{
	public required string Id { get; init; }

	public required string Repository { get; init; }

	public required string Title { get; init; }

	public required string SubjectType { get; init; }

	public string? Reason { get; init; }

	public bool Unread { get; init; }

	public string? SubjectApiUrl { get; init; }

	public string? Url { get; init; }

	public DateTimeOffset? UpdatedAt { get; init; }
}

internal sealed record GitHubNotifications(GitHubList<GitHubNotification> Items)
{
	public int UnreadCount => Items.Count(item => item.Unread);
}

internal sealed record GitHubEvent
{
	public required string Id { get; init; }

	public required string Type { get; init; }

	public string? Actor { get; init; }

	public string? Repository { get; init; }

	public string? Action { get; init; }

	public string? Ref { get; init; }

	public long? Number { get; init; }

	public string? Title { get; init; }

	public string? Url { get; init; }

	public int Size { get; init; }

	public DateTimeOffset? CreatedAt { get; init; }
}

internal sealed record GitHubCommit
{
	public required string Sha { get; init; }

	public required string Message { get; init; }

	public string? Author { get; init; }

	public string? Url { get; init; }

	public DateTimeOffset? Date { get; init; }
}

internal sealed record GitHubWeeklyCommits(DateOnly Week, int Total, GitHubList<int> Days);

internal sealed record GitHubCommitActivity(bool Pending, GitHubList<GitHubWeeklyCommits> Weeks);
