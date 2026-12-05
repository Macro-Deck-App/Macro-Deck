using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Logging;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.Protocol;
using Serilog;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Actions.CreateIssue;
using Errors = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Errors;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Params;

namespace MacroDeckHost.Integrations.Jira.Actions;

internal sealed class CreateIssueAction : JiraAction
{
	public const string ActionId = "create-issue";

	public const string ProjectParameter = "project";

	public const string IssueTypeParameter = "issueType";

	public const string SummaryParameter = "summary";

	public const string DescriptionParameter = "description";

	public const string PriorityParameter = "priority";

	public const string LabelsParameter = "labels";

	public const string AssignToMeParameter = "assignToMe";

	public const string AdditionalFieldsParameter = "additionalFields";

	public const string ResultVariableParameter = "resultVariable";

	private static readonly ILogger _logger = IntegrationLog.For<CreateIssueAction>(JiraIntegration.IntegrationId);

	public CreateIssueAction(IJiraActionTarget target)
		: base(ActionId,
			ActionStrings.Name(),
			ActionStrings.Description(),
			target,
			[
				ActionParameter.DynamicChoice(ProjectParameter, Params.Project(), required: true).AsSearchable(),
				ActionParameter.DynamicChoice(IssueTypeParameter, Params.IssueType(), required: true),
				ActionParameter.Text(SummaryParameter, Params.Summary(), required: true),
				ActionParameter.MultilineText(DescriptionParameter, Params.Description()),
				ActionParameter.DynamicChoice(PriorityParameter,
					Params.Priority(),
					placeholder: Params.PriorityPlaceholder()),
				ActionParameter.Text(LabelsParameter, Params.Labels(), Params.LabelsDescription()),
				ActionParameter.Toggle(AssignToMeParameter, Params.AssignToMe()),
				ActionParameter.Json(AdditionalFieldsParameter,
					Params.AdditionalFields(),
					Params.AdditionalFieldsDescription()),
				ActionParameter.Autocomplete(ResultVariableParameter,
					Params.ResultVariable(),
					Params.ResultVariableDescription(),
					optionsSourceId: HostOptionsSources.UserVariables)
			])
	{
	}

	protected override async Task<IReadOnlyList<ActionParameterOption>> OptionsAsync(
		DynamicOptionsContext context,
		JiraActionSession session,
		CancellationToken cancellationToken)
	{
		switch (context.ParameterName)
		{
			case ProjectParameter:
				return JiraOptions.Projects(await session.Client.GetProjectsAsync(cancellationToken));
			case IssueTypeParameter:
				return Text(context.CurrentParameters.GetValueOrDefault(ProjectParameter)) is { } project
					? JiraOptions.Named(await session.Client.GetIssueTypesAsync(project, cancellationToken))
					: [];
			case PriorityParameter:
				return JiraOptions.Named(await session.Client.GetPrioritiesAsync(cancellationToken));
			default:
				return [];
		}
	}

	protected override async Task<ActionResult> RunAsync(JiraActionSession session, ActionExecutionContext context)
	{
		var parameters = context.Parameters;
		if (Text(parameters.GetValueOrDefault(ProjectParameter)) is not { } project)
		{
			return ActionResult.Failed(ActionErrorCodes.InvalidParameter, Errors.SelectProject());
		}

		if (Text(parameters.GetValueOrDefault(IssueTypeParameter)) is not { } issueType)
		{
			return ActionResult.Failed(ActionErrorCodes.InvalidParameter, Errors.SelectIssueType());
		}

		if (Text(parameters.GetValueOrDefault(SummaryParameter)) is not { } summary)
		{
			return ActionResult.Failed(ActionErrorCodes.InvalidParameter, Errors.EnterSummary());
		}

		if (!TryAdditionalFields(parameters.GetValueOrDefault(AdditionalFieldsParameter), out var additional))
		{
			return ActionResult.Failed(ActionErrorCodes.InvalidParameter, Errors.InvalidAdditionalFields());
		}

		string? assignee = null;
		if (Flag(parameters.GetValueOrDefault(AssignToMeParameter)))
		{
			assignee = session.Snapshot.AccountId
				?? (await session.Client.GetMyselfAsync(context.CancellationToken)).AccountId;
		}

		var rawLabels = Text(parameters.GetValueOrDefault(LabelsParameter));
		var labels = (JiraWatchSettings.ParseList(rawLabels)
				?? rawLabels!.Split([',', ' ', '\n', ';'],
					StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
			.Distinct(StringComparer.Ordinal)
			.ToList();

		var key = await session.Client.CreateIssueAsync(new JiraNewIssue(project,
				issueType,
				summary,
				Text(parameters.GetValueOrDefault(DescriptionParameter)),
				Text(parameters.GetValueOrDefault(PriorityParameter)),
				labels,
				assignee,
				additional),
			context.CancellationToken);

		_logger.Information("Created Jira issue {Key} in {Project}", key, project);
		Target.Refresh(session.Snapshot.EntryId);

		if (Text(parameters.GetValueOrDefault(ResultVariableParameter)) is { } variable)
		{
			await ActionVariableTarget.WriteAsync(Target.UserVariables,
				Target.Variables,
				variable,
				UserVariableContext.From(context),
				VariableType.Text,
				key,
				_logger,
				context.CancellationToken);
		}

		return ActionResult.Success();
	}

	internal static bool TryAdditionalFields(object? value, out JsonObject? fields)
	{
		fields = null;
		var text = Text(value);
		if (text is null)
		{
			return true;
		}

		try
		{
			fields = JsonNode.Parse(text) as JsonObject;
			return fields is not null;
		}
		catch (JsonException)
		{
			return false;
		}
	}
}
