using System.Globalization;
using MacroDeckHost.Integrations.Jira.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.Jira;

namespace MacroDeckHost.Integrations.Jira.Widgets;

internal static class JiraWidgetSample
{
	private static readonly Uri _site = new("https://your-team.atlassian.net/");

	public static JiraViewState Build(JiraWidgetOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		var rows = Rows();
		var state = new JiraViewState { Available = true, Site = _site };
		return options.View switch
		{
			JiraWidgetType.IssueView => state with
			{
				Title = options.DisplayName ?? rows[1].Key,
				Issue = rows[1]
			},
			JiraWidgetType.SprintView => state with
			{
				Title = options.DisplayName is { } name ? name : Strings.Sample.SprintName(),
				Progress = 0.6,
				ProgressText = Strings.SprintProgress(Number(12), Number(20)),
				Remaining = Strings.DaysLeft(4)
			},
			JiraWidgetType.QueryView => state with
			{
				Title = options.DisplayName is { } name ? name : Strings.Sample.QueryName(),
				Count = Number(rows.Count),
				Rows = rows
			},
			_ => state with
			{
				Title = options.DisplayName is { } name ? name : Strings.AssignedTitle(),
				Count = Number(rows.Count),
				Rows = rows
			}
		};
	}

	private static List<JiraRow> Rows()
	{
		var assignee = Strings.Sample.Assignee();
		return
		[
			new JiraRow("PROJ-128",
				Strings.Sample.FirstSummary(),
				Strings.Sample.StatusInProgress(),
				JiraViewStateResolver.CategoryColor(JiraStatusCategories.InProgress),
				assignee),
			new JiraRow("PROJ-123",
				Strings.Sample.SecondSummary(),
				Strings.Sample.StatusToDo(),
				JiraViewStateResolver.CategoryColor(JiraStatusCategories.New),
				assignee),
			new JiraRow("PROJ-117",
				Strings.Sample.ThirdSummary(),
				Strings.Sample.StatusInReview(),
				JiraViewStateResolver.CategoryColor(JiraStatusCategories.InProgress),
				assignee)
		];
	}

	private static string Number(int value)
	{
		return value.ToString("N0", CultureInfo.CurrentCulture);
	}
}
