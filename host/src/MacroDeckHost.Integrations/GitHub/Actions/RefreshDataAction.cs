using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.GitHub.State;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.RefreshData;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Params;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed class RefreshDataAction(IGitHubActionTarget target)
	: GitHubAction(ActionId,
		ActionStrings.Name(),
		ActionStrings.Description(),
		target,
		[
			ActionParameter.Choice(KindParameter,
				[
					Option(AllData, Params.DataAll()),
					Option(NotificationsData, Params.DataNotifications()),
					Option(IssuesData, Params.DataIssues()),
					Option(PullRequestsData, Params.DataPullRequests()),
					Option(WorkflowRunsData, Params.DataWorkflowRuns()),
					Option(ReleasesData, Params.DataReleases()),
					Option(RepositoriesData, Params.DataRepositories())
				],
				Params.DataKind(),
				defaultValue: AllData)
		])
{
	public const string ActionId = "refresh";

	public const string KindParameter = "kind";

	public const string AllData = "all";

	public const string NotificationsData = "notifications";

	public const string IssuesData = "issues";

	public const string PullRequestsData = "pullRequests";

	public const string WorkflowRunsData = "workflowRuns";

	public const string ReleasesData = "releases";

	public const string RepositoriesData = "repositories";

	public static Func<GitHubDemand, bool> Matching(string? kind)
	{
		return kind switch
		{
			NotificationsData => demand => demand.Kind == GitHubDemandKind.Notifications,
			IssuesData => demand => demand.Kind is GitHubDemandKind.Issues
				or GitHubDemandKind.IssueSearch
				or GitHubDemandKind.IssueEvents
				or GitHubDemandKind.Timeline,
			PullRequestsData => demand => demand.Kind is GitHubDemandKind.PullRequests
				or GitHubDemandKind.IssueSearch
				or GitHubDemandKind.Timeline,
			WorkflowRunsData => demand => demand.Kind is GitHubDemandKind.WorkflowRuns
				or GitHubDemandKind.WorkflowRun
				or GitHubDemandKind.Workflows
				or GitHubDemandKind.CheckRuns
				or GitHubDemandKind.CombinedStatus,
			ReleasesData => demand => demand.Kind is GitHubDemandKind.LatestRelease or GitHubDemandKind.Releases,
			RepositoriesData => demand => demand.Kind is GitHubDemandKind.Repository
				or GitHubDemandKind.Commits
				or GitHubDemandKind.RepositoryEvents,
			_ => _ => true
		};
	}

	protected override Task<ActionResult> RunAsync(GitHubActionRun run)
	{
		Target.RefreshWhere(run.EntryId(), Matching(run.Text(KindParameter)));
		return Task.FromResult(ActionResult.Success());
	}
}
