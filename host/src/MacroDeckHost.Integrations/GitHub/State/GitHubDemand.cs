namespace MacroDeckHost.Integrations.GitHub.State;

internal enum GitHubDemandKind
{
	Viewer,
	Contributions,
	IssueSearch,
	Issues,
	PullRequests,
	IssueEvents,
	Timeline,
	Workflows,
	WorkflowRuns,
	WorkflowRun,
	Notifications,
	Repository,
	LatestRelease,
	Releases,
	Commits,
	CommitActivity,
	RepositoryEvents,
	ReceivedEvents,
	Deployments,
	Environments,
	DependabotAlerts,
	CodeScanningAlerts,
	SecretScanningAlerts,
	Compare,
	CombinedStatus,
	CheckRuns,
	Milestones,
	ProjectItems,
	TrafficViews,
	TrafficClones,
	Status
}

internal sealed record GitHubDemandParams
{
	public static readonly GitHubDemandParams None = new();

	public string? Repository { get; init; }

	public string? Owner { get; init; }

	public string? Login { get; init; }

	public string? Query { get; init; }

	public string? Workflow { get; init; }

	public long? Number { get; init; }

	public string? Ref { get; init; }

	public string? Base { get; init; }

	public string? Head { get; init; }

	public string? State { get; init; }

	public string? Sort { get; init; }

	public string? Environment { get; init; }

	public DateTimeOffset? Since { get; init; }

	public int? Days { get; init; }

	public bool All { get; init; }

	public int Limit { get; init; }
}

internal sealed record GitHubDemand(GitHubDemandKind Kind, GitHubDemandParams Params)
{
	public static readonly GitHubDemand Viewer = new(GitHubDemandKind.Viewer, GitHubDemandParams.None);

	public static readonly GitHubDemand Status = new(GitHubDemandKind.Status, GitHubDemandParams.None);

	public static GitHubDemand Of(GitHubDemandKind kind, GitHubDemandParams? parameters = null)
	{
		return new GitHubDemand(kind, parameters ?? GitHubDemandParams.None);
	}

	public static GitHubDemand ForRepository(GitHubDemandKind kind, string repository, int limit = 0)
	{
		return new GitHubDemand(kind, new GitHubDemandParams { Repository = repository, Limit = limit });
	}

	public static GitHubDemand Search(string query, int limit)
	{
		return new GitHubDemand(GitHubDemandKind.IssueSearch, new GitHubDemandParams { Query = query, Limit = limit });
	}
}
