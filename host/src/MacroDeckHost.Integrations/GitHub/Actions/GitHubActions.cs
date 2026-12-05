using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal interface IGitHubActionTarget
{
	IReadOnlyList<GitHubAccountSnapshot> Accounts { get; }

	IHostBrowser Browser { get; }

	IUserVariableApi? UserVariables { get; }

	IVariableApi? Variables { get; }

	IGitHubClient? ClientFor(string entryId);

	void Refresh(string entryId, GitHubDemand? demand = null);

	void RefreshWhere(string entryId, Func<GitHubDemand, bool> predicate);

	void WatchRun(string entryId, string repository, long runId)
	{
	}
}

internal static class GitHubActions
{
	public static IReadOnlyList<IActionDefinition> Create(IGitHubActionTarget target)
	{
		ArgumentNullException.ThrowIfNull(target);

		return
		[
			new OpenRepositoryAction(target),
			new OpenIssueListAction(target),
			new OpenPullRequestListAction(target),
			new OpenReviewQueueAction(target),
			new OpenNotificationsAction(target),
			new OpenLatestReleaseAction(target),
			new OpenLatestWorkflowRunAction(target),
			new OpenProjectAction(target),
			new CreateIssueAction(target),
			new TriggerWorkflowAction(target),
			new WorkflowRunCommandAction(target, WorkflowRunCommand.Rerun),
			new WorkflowRunCommandAction(target, WorkflowRunCommand.RerunFailedJobs),
			new WorkflowRunCommandAction(target, WorkflowRunCommand.Cancel),
			new MarkNotificationsReadAction(target),
			new RefreshDataAction(target)
		];
	}
}
