using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Logging;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.GitHub.State;
using Serilog;
using ActionErrors = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Errors;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.CreateIssue;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Params;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed class CreateIssueAction(IGitHubActionTarget target)
	: GitHubAction(ActionId,
		ActionStrings.Name(),
		ActionStrings.Description(),
		target,
		[
			Repository(),
			ActionParameter.Text(TitleParameter, Params.IssueTitle(), required: true),
			ActionParameter.MultilineText(BodyParameter, Params.IssueBody()),
			ActionParameter.Text(LabelsParameter, Params.Labels(), Params.LabelsDescription()),
			ActionParameter.Text(AssigneesParameter, Params.Assignees(), Params.AssigneesDescription()),
			new ActionParameter
			{
				Name = ResultVariableParameter,
				Type = ActionParameterType.Autocomplete,
				OptionsSourceId = HostOptionsSources.UserVariables,
				Label = Params.ResultVariable(),
				Description = Params.ResultVariableDescription(),
				LiteralOnly = true
			},
			LiteralChoice(ResultValueParameter,
				[Option(UrlResult, Params.ResultUrl()), Option(NumberResult, Params.ResultNumber())],
				Params.ResultValue(),
				UrlResult)
		])
{
	public const string ActionId = "create-issue";

	public const string TitleParameter = "title";

	public const string BodyParameter = "body";

	public const string LabelsParameter = "labels";

	public const string AssigneesParameter = "assignees";

	public const string ResultVariableParameter = "resultVariable";

	public const string ResultValueParameter = "resultValue";

	public const string UrlResult = "url";

	public const string NumberResult = "number";

	private static readonly ILogger _logger = IntegrationLog.For<CreateIssueAction>(GitHubIntegration.IntegrationId);

	protected override bool Writes => true;

	protected override async Task<ActionResult> RunAsync(GitHubActionRun run)
	{
		var repository = run.Repository();
		var title = run.Text(TitleParameter) ?? throw Invalid(ActionErrors.EnterTitle());
		var client = run.Client();
		var created = await client.CreateIssueAsync(repository,
			title,
			GitHubActionValues.Text(run.Value(BodyParameter)),
			GitHubActionValues.List(run.Value(LabelsParameter)),
			[.. GitHubActionValues.List(run.Value(AssigneesParameter)).Select(login => login.TrimStart('@'))],
			run.CancellationToken);

		_logger.Information("Created GitHub issue #{Number} in {Repository}", created.Number, repository);
		Target.RefreshWhere(run.EntryId(),
			demand => demand.Kind is GitHubDemandKind.IssueSearch
				|| demand.Kind is GitHubDemandKind.Issues or GitHubDemandKind.IssueEvents
				&& SameRepository(demand, repository));

		if (run.Text(ResultVariableParameter) is { } variable)
		{
			var number = string.Equals(run.Text(ResultValueParameter), NumberResult, StringComparison.Ordinal);
			await ActionVariableTarget.WriteAsync(Target.UserVariables,
				Target.Variables,
				variable,
				UserVariableContext.From(run.Context),
				number ? VariableType.Numeric : VariableType.Text,
				number ? created.Number : created.Url,
				_logger,
				run.CancellationToken);
		}

		return ActionResult.Success();
	}
}
