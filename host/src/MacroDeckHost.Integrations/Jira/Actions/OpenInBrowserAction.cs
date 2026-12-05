using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.Protocol;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Actions.OpenInBrowser;
using Errors = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Errors;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Params;

namespace MacroDeckHost.Integrations.Jira.Actions;

internal sealed class OpenInBrowserAction : JiraAction
{
	public const string ActionId = "open-in-browser";

	public const string TargetParameter = "target";

	public const string IssueKeyParameter = "issueKey";

	public const string ProjectParameter = "project";

	public const string BoardParameter = "board";

	public const string JqlParameter = "jql";

	public const string IssueTarget = "issue";

	public const string ProjectTarget = "project";

	public const string BoardTarget = "board";

	public const string FilterTarget = "filter";

	public OpenInBrowserAction(IJiraActionTarget target)
		: base(ActionId,
			ActionStrings.Name(),
			ActionStrings.Description(),
			target,
			[
				ActionParameter.Choice(TargetParameter,
					[
						new ActionParameterOption { Value = IssueTarget, Label = Params.TargetIssue() },
						new ActionParameterOption { Value = ProjectTarget, Label = Params.TargetProject() },
						new ActionParameterOption { Value = BoardTarget, Label = Params.TargetBoard() },
						new ActionParameterOption { Value = FilterTarget, Label = Params.TargetFilter() }
					],
					Params.Target(),
					defaultValue: IssueTarget,
					required: true),
				ActionParameter.Text(IssueKeyParameter,
						Params.IssueKey(),
						Params.IssueKeyDescription(),
						JiraWatchSettings.ExampleIssueKey)
					.OnlyWhen(TargetParameter, IssueTarget),
				ActionParameter.DynamicChoice(ProjectParameter, Params.Project())
					.AsSearchable()
					.OnlyWhen(TargetParameter, ProjectTarget),
				ActionParameter.Autocomplete(BoardParameter, Params.Board(), Params.BoardDescription())
					.OnlyWhen(TargetParameter, BoardTarget),
				ActionParameter.MultilineText(JqlParameter, Params.Jql(), Params.JqlDescription())
					.OnlyWhen(TargetParameter, FilterTarget)
			])
	{
	}

	protected override async Task<IReadOnlyList<ActionParameterOption>> OptionsAsync(
		DynamicOptionsContext context,
		JiraActionSession session,
		CancellationToken cancellationToken)
	{
		return context.ParameterName switch
		{
			ProjectParameter => JiraOptions.Projects(await session.Client.GetProjectsAsync(cancellationToken)),
			BoardParameter =>
			[
				.. session.Snapshot.Boards.Select(board => new ActionParameterOption
				{
					Value = JiraWatchSettings.BoardValue(board.Id),
					Label = board.Name
				})
			],
			_ => []
		};
	}

	protected override async Task<ActionResult> RunAsync(JiraActionSession session, ActionExecutionContext context)
	{
		var parameters = context.Parameters;
		var site = session.Snapshot.Site;
		Uri url;
		switch (Text(parameters.GetValueOrDefault(TargetParameter)) ?? IssueTarget)
		{
			case ProjectTarget:
				if (Text(parameters.GetValueOrDefault(ProjectParameter)) is not { } project)
				{
					return ActionResult.Failed(ActionErrorCodes.InvalidParameter, Errors.SelectProject());
				}

				url = JiraUrls.Project(site, project);
				break;
			case BoardTarget:
				if (JiraWatchSettings.ParseBoard(Text(parameters.GetValueOrDefault(BoardParameter))) is not { } board)
				{
					return ActionResult.Failed(ActionErrorCodes.InvalidParameter, Errors.SelectBoard());
				}

				url = JiraUrls.Board(site, board);
				break;
			case FilterTarget:
				if (Text(parameters.GetValueOrDefault(JqlParameter)) is not { } jql)
				{
					return ActionResult.Failed(ActionErrorCodes.InvalidParameter, Errors.EnterJql());
				}

				url = JiraUrls.Search(site, jql);
				break;
			default:
				var key = JiraWatchSettings.NormalizeIssueKey(Text(parameters.GetValueOrDefault(IssueKeyParameter)));
				if (key is null)
				{
					return InvalidIssueKey();
				}

				url = JiraUrls.Issue(site, key);
				break;
		}

		var result = await Target.Browser.OpenAsync(url, context.CancellationToken);
		var failure = JiraText.Browser(result);
		return failure.IsEmpty
			? ActionResult.Success()
			: ActionResult.Failed(ActionErrorCodes.Unavailable, failure);
	}
}
