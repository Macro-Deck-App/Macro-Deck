using MacroDeck.Sdk.Actions;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.OpenIssueList;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Params;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed class OpenIssueListAction(IGitHubActionTarget target)
	: GitHubAction(ActionId,
		ActionStrings.Name(),
		ActionStrings.Description(),
		target,
		[
			.. GitHubListScope.Parameters(),
			ActionParameter.Choice(StateParameter,
				[
					Option(OpenState, Params.StateOpen()),
					Option(ClosedState, Params.StateClosed()),
					Option(AllStates, Params.StateAll())
				],
				Params.State(),
				defaultValue: OpenState),
			ActionParameter.Text(AssigneeParameter, Params.Assignee(), Params.LoginDescription()),
			ActionParameter.Text(GitHubListScope.AuthorParameter, Params.Author(), Params.LoginDescription()),
			ActionParameter.Text(GitHubListScope.LabelsParameter, Params.Labels(), Params.LabelsDescription()),
			ActionParameter.Text(MilestoneParameter, Params.Milestone())
		])
{
	public const string ActionId = "open-issue-list";

	public const string StateParameter = "state";

	public const string AssigneeParameter = "assignee";

	public const string MilestoneParameter = "milestone";

	public const string OpenState = "open";

	public const string ClosedState = "closed";

	public const string AllStates = "all";

	protected override Task<ActionResult> RunAsync(GitHubActionRun run)
	{
		var state = run.Text(StateParameter) switch
		{
			ClosedState => ClosedState,
			AllStates => null,
			_ => OpenState
		};
		var filter = GitHubListScope.Filter(run,
		[
			("state", state),
			("assignee", GitHubActionValues.Login(run.Value(AssigneeParameter))),
			("author", GitHubActionValues.Login(run.Value(GitHubListScope.AuthorParameter))),
			("milestone", run.Text(MilestoneParameter))
		]);
		return OpenAsync(GitHubActionUrls.IssueList(run.Endpoints, filter), run.CancellationToken);
	}
}
