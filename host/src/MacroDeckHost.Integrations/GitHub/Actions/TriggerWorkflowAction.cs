using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.GitHub.State;
using ActionErrors = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Errors;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.TriggerWorkflow;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Params;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed class TriggerWorkflowAction(IGitHubActionTarget target)
	: GitHubAction(ActionId,
		ActionStrings.Name(),
		ActionStrings.Description(),
		target,
		[
			Repository(),
			Workflow(true),
			ActionParameter.Text(RefParameter, Params.Ref(), Params.RefDescription()),
			ActionParameter.Json(InputsParameter, Params.Inputs(), Params.InputsDescription())
		])
{
	public const string ActionId = "trigger-workflow";

	public const string RefParameter = "ref";

	public const string InputsParameter = "inputs";

	protected override bool Writes => true;

	protected override async Task<ActionResult> RunAsync(GitHubActionRun run)
	{
		var repository = run.Repository();
		var workflow = GitHubActionValues.Workflow(run.Value(WorkflowParameter))
			?? throw Invalid(ActionErrors.EnterWorkflow());
		if (!GitHubActionValues.TryInputs(run.Value(InputsParameter), out var inputs))
		{
			throw Invalid(ActionErrors.InvalidInputs());
		}

		var client = run.Client();
		var reference = run.Text(RefParameter);
		if (reference is null)
		{
			reference = await client.GetDefaultBranchAsync(repository, run.CancellationToken)
				?? throw Invalid(ActionErrors.EnterRef());
		}

		await client.DispatchWorkflowAsync(repository, workflow, reference, inputs, run.CancellationToken);
		Target.RefreshWhere(run.EntryId(),
			demand => demand.Kind == GitHubDemandKind.WorkflowRuns && SameRepository(demand, repository));
		return ActionResult.Success();
	}
}
