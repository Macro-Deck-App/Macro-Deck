using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using ActionErrors = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Errors;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Params;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal enum WorkflowRunCommand
{
	Rerun,
	RerunFailedJobs,
	Cancel
}

internal sealed class WorkflowRunCommandAction(IGitHubActionTarget target, WorkflowRunCommand command)
	: GitHubAction(ActionIdFor(command),
		NameFor(command),
		DescriptionFor(command),
		target,
		[
			Repository(),
			LiteralChoice(RunParameter,
				[Option(LatestRun, Params.RunLatest()), Option(RunById, Params.RunById())],
				Params.Run(),
				LatestRun),
			ActionParameter.Text(RunIdParameter, Params.RunId(), Params.RunIdDescription())
				.OnlyWhen(RunParameter, RunById),
			Workflow(false).OnlyWhen(RunParameter, LatestRun),
			ActionParameter.Text(BranchParameter, Params.Branch(), Params.BranchDescription())
				.OnlyWhen(RunParameter, LatestRun)
		])
{
	public const string RunParameter = "run";

	public const string RunIdParameter = "runId";

	public const string BranchParameter = "branch";

	public const string LatestRun = "latest";

	public const string RunById = "id";

	public const int LatestLimit = 10;

	public WorkflowRunCommand Command { get; } = command;

	protected override bool Writes => true;

	public static string ActionIdFor(WorkflowRunCommand command)
	{
		return command switch
		{
			WorkflowRunCommand.Rerun => "rerun-workflow-run",
			WorkflowRunCommand.RerunFailedJobs => "rerun-failed-jobs",
			_ => "cancel-workflow-run"
		};
	}

	protected override async Task<ActionResult> RunAsync(GitHubActionRun run)
	{
		var repository = run.Repository();
		var client = run.Client();
		var runId = await ResolveAsync(run, client, repository);
		switch (Command)
		{
			case WorkflowRunCommand.Rerun:
				await client.RerunWorkflowRunAsync(repository, runId, run.CancellationToken);
				break;
			case WorkflowRunCommand.RerunFailedJobs:
				await client.RerunFailedJobsAsync(repository, runId, run.CancellationToken);
				break;
			default:
				await client.CancelWorkflowRunAsync(repository, runId, run.CancellationToken);
				break;
		}

		var entryId = run.EntryId();
		Target.RefreshWhere(entryId,
			demand => demand.Kind is GitHubDemandKind.WorkflowRuns or GitHubDemandKind.WorkflowRun
				&& SameRepository(demand, repository));
		if (Command != WorkflowRunCommand.Cancel)
		{
			Target.WatchRun(entryId, repository, runId);
		}

		return ActionResult.Success();
	}

	private static LocalizedText NameFor(WorkflowRunCommand command)
	{
		return command switch
		{
			WorkflowRunCommand.Rerun => Strings.RerunWorkflowRun.Name(),
			WorkflowRunCommand.RerunFailedJobs => Strings.RerunFailedJobs.Name(),
			_ => Strings.CancelWorkflowRun.Name()
		};
	}

	private static LocalizedText DescriptionFor(WorkflowRunCommand command)
	{
		return command switch
		{
			WorkflowRunCommand.Rerun => Strings.RerunWorkflowRun.Description(),
			WorkflowRunCommand.RerunFailedJobs => Strings.RerunFailedJobs.Description(),
			_ => Strings.CancelWorkflowRun.Description()
		};
	}

	private async Task<long> ResolveAsync(GitHubActionRun run, IGitHubClient client, string repository)
	{
		GitHubWorkflowRun? target;
		if (string.Equals(run.Text(RunParameter), RunById, StringComparison.Ordinal))
		{
			var id = GitHubActionValues.Id(run.Value(RunIdParameter)) ?? throw Invalid(ActionErrors.EnterRunId());
			target = (await client.GetWorkflowRunAsync(repository, id, run.CancellationToken)).Data;
		}
		else
		{
			var runs = await client.GetWorkflowRunsAsync(repository,
				GitHubActionValues.Workflow(run.Value(WorkflowParameter)),
				null,
				run.Text(BranchParameter),
				LatestLimit,
				run.CancellationToken);
			target = Command == WorkflowRunCommand.Cancel
				? runs.Data.Items.FirstOrDefault(candidate => !candidate.IsCompleted)
				: runs.Data.Items.Count > 0
					? runs.Data.Items[0]
					: null;
		}

		if (target is null || Command == WorkflowRunCommand.Cancel && target.IsCompleted)
		{
			throw new GitHubActionException(ActionResult.Failed(ActionErrorCodes.NotFound,
				Command == WorkflowRunCommand.Cancel ? ActionErrors.NoActiveRun() : ActionErrors.NoRun()));
		}

		if (Command != WorkflowRunCommand.Cancel && !target.IsCompleted)
		{
			throw new GitHubActionException(ActionResult.Failed(ActionErrorCodes.Unavailable,
				ActionErrors.RunNotFinished()));
		}

		if (Command == WorkflowRunCommand.RerunFailedJobs && !target.IsFailed && target.Conclusion != "cancelled")
		{
			throw new GitHubActionException(ActionResult.Failed(ActionErrorCodes.Unavailable,
				ActionErrors.RunNotFailed()));
		}

		return target.Id;
	}
}
