namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubWidgetDefinitions
{
	public static IReadOnlyList<IGitHubWidgetDefinition> All { get; } =
	[
		new GitHubActivityWidget(),
		new GitHubIssuesWidget(),
		new GitHubPullRequestsWidget(),
		new GitHubActionsWidget(),
		new GitHubNotificationsWidget(),
		new GitHubRepositoryWidget(),
		new GitHubCommitsWidget(),
		new GitHubActivityFeedWidget(),
		new GitHubReleasesWidget(),
		new GitHubDeploymentsWidget(),
		new GitHubSecurityAlertsWidget(),
		new GitHubBranchStatusWidget(),
		new GitHubMilestoneWidget(),
		new GitHubProjectWidget(),
		new GitHubTrafficWidget(),
		new GitHubStatusWidget()
	];
}
