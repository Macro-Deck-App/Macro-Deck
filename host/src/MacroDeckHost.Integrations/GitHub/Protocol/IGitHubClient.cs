using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Protocol;

internal sealed record GitHubResponse<T>(T Data, DateTimeOffset? Date, TimeSpan? PollInterval = null)
{
	public bool NotModified { get; init; }
}

internal sealed record GitHubRateLimitState(int? Remaining, DateTimeOffset? Reset, DateTimeOffset? BlockedUntil);

internal sealed record GitHubIssueQuery
{
	public string State { get; init; } = "all";

	public string Sort { get; init; } = "created";

	public DateTimeOffset? Since { get; init; }

	public int Limit { get; init; } = 30;
}

internal interface IGitHubClient
{
	event EventHandler? Unauthorized;

	GitHubEndpoints Endpoints { get; }

	GitHubRateLimitState RateLimit(GitHubRateBucket bucket);

	Task<GitHubResponse<GitHubViewer>> GetViewerAsync(CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubContributions>> GetContributionsAsync(
		string login,
		DateTimeOffset from,
		DateTimeOffset to,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubIssueSearch>> SearchIssuesAsync(
		string query,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubIssue>>> GetIssuesAsync(
		string repository,
		GitHubIssueQuery query,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubPullRequest>>> GetPullRequestsAsync(
		string repository,
		string state,
		string sort,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubIssueEvent>>> GetIssueEventsAsync(
		string repository,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubTimelineEvent>>> GetTimelineEventsAsync(
		string repository,
		long number,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubWorkflow>>> GetWorkflowsAsync(
		string repository,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubWorkflowRuns>> GetWorkflowRunsAsync(
		string repository,
		string? workflow,
		string? status,
		string? branch,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubWorkflowRun>> GetWorkflowRunAsync(
		string repository,
		long runId,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubNotifications>> GetNotificationsAsync(
		bool all,
		string? repository,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubRepository>> GetRepositoryAsync(string repository, CancellationToken cancellationToken);

	Task<string?> GetDefaultBranchAsync(string repository, CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubLatestRelease>> GetLatestReleaseAsync(
		string repository,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubRelease>>> GetReleasesAsync(
		string repository,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubCommit>>> GetCommitsAsync(
		string repository,
		string? branch,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubCommitActivity>> GetCommitActivityAsync(
		string repository,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubEvent>>> GetRepositoryEventsAsync(
		string repository,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubEvent>>> GetReceivedEventsAsync(
		string login,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubDeployment>>> GetDeploymentsAsync(
		string repository,
		string? environment,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubDeploymentStatus>>> GetDeploymentStatusesAsync(
		string repository,
		long deploymentId,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubEnvironment>>> GetEnvironmentsAsync(
		string repository,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubSecurityAlert>>> GetDependabotAlertsAsync(
		string repository,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubSecurityAlert>>> GetCodeScanningAlertsAsync(
		string repository,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubSecurityAlert>>> GetSecretScanningAlertsAsync(
		string repository,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubComparison>> CompareAsync(
		string repository,
		string baseRef,
		string headRef,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubCombinedStatus>> GetCombinedStatusAsync(
		string repository,
		string reference,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubCheckRuns>> GetCheckRunsAsync(
		string repository,
		string reference,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubList<GitHubMilestone>>> GetMilestonesAsync(
		string repository,
		string state,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubProject>> GetProjectItemsAsync(
		string owner,
		long number,
		int limit,
		CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubTraffic>> GetTrafficViewsAsync(string repository, CancellationToken cancellationToken);

	Task<GitHubResponse<GitHubTraffic>> GetTrafficClonesAsync(string repository, CancellationToken cancellationToken);

	Task<GitHubCreatedIssue> CreateIssueAsync(
		string repository,
		string title,
		string? body,
		IReadOnlyList<string> labels,
		IReadOnlyList<string> assignees,
		CancellationToken cancellationToken);

	Task DispatchWorkflowAsync(
		string repository,
		string workflow,
		string reference,
		IReadOnlyDictionary<string, string> inputs,
		CancellationToken cancellationToken);

	Task RerunWorkflowRunAsync(string repository, long runId, CancellationToken cancellationToken);

	Task RerunFailedJobsAsync(string repository, long runId, CancellationToken cancellationToken);

	Task CancelWorkflowRunAsync(string repository, long runId, CancellationToken cancellationToken);

	Task MarkThreadReadAsync(string threadId, CancellationToken cancellationToken);

	Task MarkRepositoryNotificationsReadAsync(string repository, CancellationToken cancellationToken);

	Task MarkAllNotificationsReadAsync(CancellationToken cancellationToken);
}
