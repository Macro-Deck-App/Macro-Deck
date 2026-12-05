using MacroDeck.Sdk.Actions;
using ActionErrors = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Errors;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.OpenLatestWorkflowRun;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Params;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed class OpenLatestWorkflowRunAction(IGitHubActionTarget target)
	: GitHubAction(ActionId,
		ActionStrings.Name(),
		ActionStrings.Description(),
		target,
		[
			Repository(),
			Workflow(false),
			ActionParameter.Text(BranchParameter, Params.Branch(), Params.BranchDescription())
		])
{
	public const string ActionId = "open-latest-workflow-run";

	public const string BranchParameter = "branch";

	protected override async Task<ActionResult> RunAsync(GitHubActionRun run)
	{
		var repository = run.Repository();
		var runs = await run.Client()
			.GetWorkflowRunsAsync(repository,
				GitHubActionValues.Workflow(run.Value(WorkflowParameter)),
				null,
				run.Text(BranchParameter),
				1,
				run.CancellationToken);
		if (runs.Data.Items is not [{ Url: { } link }, ..]
			|| !Uri.TryCreate(link, UriKind.Absolute, out var url))
		{
			return ActionResult.Failed(ActionErrorCodes.NotFound, ActionErrors.NoRun());
		}

		return await OpenAsync(url, run.CancellationToken);
	}
}
