namespace MacroDeckHost.Integrations.GitHub.State;

internal enum GitHubFailureKind
{
	Unauthorized,
	MissingPermission,
	NotFound,
	FeatureDisabled,
	FeatureUnavailable,
	RateLimited,
	Unreachable,
	Timeout,
	Invalid
}

internal enum GitHubRateBucket
{
	Core,
	Search,
	GraphQl
}

internal sealed record GitHubFailure(GitHubFailureKind Kind, GitHubRateBucket? Bucket = null)
{
	public bool IsPermission
		=> Kind is GitHubFailureKind.MissingPermission
			or GitHubFailureKind.FeatureDisabled
			or GitHubFailureKind.FeatureUnavailable;
}

internal sealed record GitHubDemandResult
{
	public object? Data { get; init; }

	public GitHubFailure? Failure { get; init; }

	public DateTimeOffset FetchedAt { get; init; }

	public bool Stale { get; init; }

	public bool HasData => Data is not null;

	public T? As<T>()
		where T : class
	{
		return Data as T;
	}

	public bool SameContent(GitHubDemandResult? other)
	{
		return other is not null && Equals(Data, other.Data) && Failure == other.Failure && Stale == other.Stale;
	}
}
