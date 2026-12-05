using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Connections;

internal static class GitHubDemandFetcher
{
	public const int DefaultLimit = 20;

	public static readonly TimeSpan Fast = TimeSpan.FromSeconds(60);

	public static readonly TimeSpan Active = TimeSpan.FromMinutes(2);

	public static readonly TimeSpan Normal = TimeSpan.FromMinutes(5);

	public static readonly TimeSpan Slow = TimeSpan.FromMinutes(15);

	public static TimeSpan DefaultInterval(GitHubDemandKind kind)
	{
		return kind switch
		{
			GitHubDemandKind.Notifications => Fast,
			GitHubDemandKind.IssueSearch
				or GitHubDemandKind.Issues
				or GitHubDemandKind.PullRequests
				or GitHubDemandKind.IssueEvents
				or GitHubDemandKind.Timeline
				or GitHubDemandKind.WorkflowRuns
				or GitHubDemandKind.WorkflowRun
				or GitHubDemandKind.Compare
				or GitHubDemandKind.CombinedStatus
				or GitHubDemandKind.CheckRuns => Active,
			GitHubDemandKind.Contributions
				or GitHubDemandKind.TrafficViews
				or GitHubDemandKind.TrafficClones
				or GitHubDemandKind.DependabotAlerts
				or GitHubDemandKind.CodeScanningAlerts
				or GitHubDemandKind.SecretScanningAlerts
				or GitHubDemandKind.ProjectItems
				or GitHubDemandKind.Milestones
				or GitHubDemandKind.CommitActivity
				or GitHubDemandKind.Workflows
				or GitHubDemandKind.Viewer => Slow,
			_ => Normal
		};
	}

	public static async Task<GitHubResponse<object>> FetchAsync(
		IGitHubClient client,
		GitHubDemand demand,
		string? login,
		DateTimeOffset now,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(client);
		ArgumentNullException.ThrowIfNull(demand);

		var p = demand.Params;
		var limit = p.Limit > 0 ? p.Limit : DefaultLimit;
		return demand.Kind switch
		{
			GitHubDemandKind.Viewer => Box(await client.GetViewerAsync(cancellationToken)),
			GitHubDemandKind.Contributions => Box(await client.GetContributionsAsync(p.Login ?? Require(login),
				now.AddDays(-Math.Clamp(p.Days ?? 365, 1, 365)),
				now,
				cancellationToken)),
			GitHubDemandKind.IssueSearch => Box(await client.SearchIssuesAsync(Require(p.Query),
				limit,
				cancellationToken)),
			GitHubDemandKind.Issues => Box(await client.GetIssuesAsync(Require(p.Repository),
				new GitHubIssueQuery
				{
					State = p.State ?? "all",
					Sort = p.Sort ?? "created",
					Since = p.Since,
					Limit = limit
				},
				cancellationToken)),
			GitHubDemandKind.PullRequests => Box(await client.GetPullRequestsAsync(Require(p.Repository),
				p.State ?? "open",
				p.Sort ?? "created",
				limit,
				cancellationToken)),
			GitHubDemandKind.IssueEvents => Box(await client.GetIssueEventsAsync(Require(p.Repository),
				limit,
				cancellationToken)),
			GitHubDemandKind.Timeline => Box(await client.GetTimelineEventsAsync(Require(p.Repository),
				p.Number ?? 0,
				cancellationToken)),
			GitHubDemandKind.Workflows => Box(await client.GetWorkflowsAsync(Require(p.Repository), cancellationToken)),
			GitHubDemandKind.WorkflowRuns => Box(await client.GetWorkflowRunsAsync(Require(p.Repository),
				p.Workflow,
				p.State,
				p.Ref,
				limit,
				cancellationToken)),
			GitHubDemandKind.WorkflowRun => Box(await client.GetWorkflowRunAsync(Require(p.Repository),
				p.Number ?? 0,
				cancellationToken)),
			GitHubDemandKind.Notifications => Box(await client.GetNotificationsAsync(p.All,
				p.Repository,
				limit,
				cancellationToken)),
			GitHubDemandKind.Repository => Box(await client.GetRepositoryAsync(Require(p.Repository),
				cancellationToken)),
			GitHubDemandKind.LatestRelease => Box(await client.GetLatestReleaseAsync(Require(p.Repository),
				cancellationToken)),
			GitHubDemandKind.Releases => Box(await client.GetReleasesAsync(Require(p.Repository),
				limit,
				cancellationToken)),
			GitHubDemandKind.Commits => Box(await client.GetCommitsAsync(Require(p.Repository),
				p.Ref,
				limit,
				cancellationToken)),
			GitHubDemandKind.CommitActivity => Box(await client.GetCommitActivityAsync(Require(p.Repository),
				cancellationToken)),
			GitHubDemandKind.RepositoryEvents => Box(await client.GetRepositoryEventsAsync(Require(p.Repository),
				limit,
				cancellationToken)),
			GitHubDemandKind.ReceivedEvents => Box(await client.GetReceivedEventsAsync(p.Login ?? Require(login),
				limit,
				cancellationToken)),
			GitHubDemandKind.Deployments => Box(await client.GetDeploymentsAsync(Require(p.Repository),
				p.Environment,
				limit,
				cancellationToken)),
			GitHubDemandKind.Environments => Box(await client.GetEnvironmentsAsync(Require(p.Repository),
				cancellationToken)),
			GitHubDemandKind.DependabotAlerts => Box(await client.GetDependabotAlertsAsync(Require(p.Repository),
				limit,
				cancellationToken)),
			GitHubDemandKind.CodeScanningAlerts => Box(await client.GetCodeScanningAlertsAsync(Require(p.Repository),
				limit,
				cancellationToken)),
			GitHubDemandKind.SecretScanningAlerts => Box(await client.GetSecretScanningAlertsAsync(
				Require(p.Repository),
				limit,
				cancellationToken)),
			GitHubDemandKind.Compare => Box(await client.CompareAsync(Require(p.Repository),
				p.Base ?? await DefaultBranchAsync(client, Require(p.Repository), cancellationToken),
				Require(p.Head),
				cancellationToken)),
			GitHubDemandKind.CombinedStatus => Box(await client.GetCombinedStatusAsync(Require(p.Repository),
				Require(p.Ref),
				cancellationToken)),
			GitHubDemandKind.CheckRuns => Box(await client.GetCheckRunsAsync(Require(p.Repository),
				Require(p.Ref),
				limit,
				cancellationToken)),
			GitHubDemandKind.Milestones => Box(await client.GetMilestonesAsync(Require(p.Repository),
				p.State ?? "open",
				limit,
				cancellationToken)),
			GitHubDemandKind.ProjectItems => Box(await client.GetProjectItemsAsync(p.Owner ?? Require(login),
				p.Number ?? 0,
				limit,
				cancellationToken)),
			GitHubDemandKind.TrafficViews => Box(await client.GetTrafficViewsAsync(Require(p.Repository),
				cancellationToken)),
			GitHubDemandKind.TrafficClones => Box(await client.GetTrafficClonesAsync(Require(p.Repository),
				cancellationToken)),
			_ => throw new GitHubException(GitHubFailureKind.Invalid,
				$"The {demand.Kind} demand is not fetched through an account.")
		};
	}

	private static GitHubResponse<object> Box<T>(GitHubResponse<T> response)
		where T : notnull
	{
		return new GitHubResponse<object>(response.Data, response.Date, response.PollInterval)
		{
			NotModified = response.NotModified
		};
	}

	private static async Task<string> DefaultBranchAsync(
		IGitHubClient client,
		string repository,
		CancellationToken cancellationToken)
	{
		return Require(await client.GetDefaultBranchAsync(repository, cancellationToken));
	}

	private static string Require(string? value)
	{
		return string.IsNullOrWhiteSpace(value)
			? throw new GitHubException(GitHubFailureKind.Invalid, "The demand is missing a required parameter.")
			: value;
	}
}
