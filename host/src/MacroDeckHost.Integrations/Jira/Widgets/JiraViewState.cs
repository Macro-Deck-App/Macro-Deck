using System.Globalization;
using MacroDeck.Localization;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.Connections;
using MacroDeckHost.Integrations.Jira.Protocol;
using MacroDeckHost.Integrations.Jira.State;
using MacroDeckHost.Integrations.Jira.Variables;
using Errors = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Errors;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.Jira;

namespace MacroDeckHost.Integrations.Jira.Widgets;

internal sealed record JiraRow(
	string Key,
	LocalizedText Summary,
	LocalizedText Status,
	string Color,
	LocalizedText Assignee);

internal sealed record JiraViewState
{
	public const string DefaultTitle = "Jira";

	public static readonly JiraViewState NotConfigured = new() { Message = Strings.NotConfigured() };

	public LocalizedText Title { get; init; } = DefaultTitle;

	public bool Available { get; init; }

	public bool Connecting { get; init; }

	public LocalizedText Message { get; init; }

	public string? Count { get; init; }

	public IReadOnlyList<JiraRow> Rows { get; init; } = [];

	public JiraRow? Issue { get; init; }

	public double Progress { get; init; }

	public LocalizedText ProgressText { get; init; }

	public LocalizedText Remaining { get; init; }

	public Uri? Site { get; init; }

	public Uri? HeaderUrl { get; init; }

	public bool Equals(JiraViewState? other)
	{
		return other is not null
			&& Title.Equals(other.Title)
			&& Available == other.Available
			&& Connecting == other.Connecting
			&& Message.Equals(other.Message)
			&& Count == other.Count
			&& Rows.SequenceEqual(other.Rows)
			&& Equals(Issue, other.Issue)
			&& Progress.Equals(other.Progress)
			&& ProgressText.Equals(other.ProgressText)
			&& Remaining.Equals(other.Remaining)
			&& Site == other.Site
			&& HeaderUrl == other.HeaderUrl;
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(Title, Available, Count, Rows.Count, Issue);
	}
}

internal static class JiraViewStateResolver
{
	private const string NewColor = "#8590a2";
	private const string InProgressColor = "#579dff";
	private const string DoneColor = "#4bce97";
	private const string UnknownColor = "#8b8b8b";

	public static JiraViewState Resolve(
		JiraWidgetOptions options,
		IJiraInstances instances,
		DateTimeOffset now,
		TimeZoneInfo zone)
	{
		var all = instances.Instances;
		if (all.Count == 0)
		{
			return JiraViewState.NotConfigured with { Title = Title(options, null) };
		}

		var snapshot = options.InstanceId is null ? all[0] : instances.Find(options.InstanceId);
		if (snapshot is null)
		{
			return new JiraViewState { Title = Title(options, null), Message = Errors.InstanceNotFound() };
		}

		return Resolve(options, snapshot, now, zone);
	}

	public static JiraViewState Resolve(
		JiraWidgetOptions options,
		JiraSnapshot snapshot,
		DateTimeOffset now,
		TimeZoneInfo zone)
	{
		var target = JiraWidgetSettings.Target(options, snapshot);
		var title = Title(options, target);

		if (!snapshot.IsConnected)
		{
			var connecting = snapshot.Connection == JiraConnection.Connecting;
			return new JiraViewState
			{
				Title = title,
				Connecting = connecting,
				Message = connecting ? Strings.Connecting() : JiraText.Connection(snapshot.Connection)
			};
		}

		if (target is null)
		{
			return new JiraViewState
			{
				Title = title,
				Message = options.View switch
				{
					JiraWidgetType.QueryView => Strings.ChooseQuery(),
					JiraWidgetType.IssueView => Strings.ChooseIssue(),
					_ => Strings.ChooseBoard()
				}
			};
		}

		var site = snapshot.Site;
		var state = new JiraViewState { Title = title, Available = true, Site = site };
		if (target.Demand.Kind == JiraDemandKind.Board
			&& snapshot.Boards.FirstOrDefault(board => JiraWatchSettings.BoardValue(board.Id) == target.Demand.Value)
				?.Sprint is { } configured)
		{
			return Sprint(state, options, configured, now, zone);
		}

		if (!snapshot.Demands.TryGetValue(target.Demand, out var result))
		{
			return new JiraViewState { Title = title, Connecting = true, Message = Strings.Loading() };
		}

		if (result.Failure is { } failure)
		{
			return new JiraViewState { Title = title, Message = FailureMessage(target.Demand, failure) };
		}

		switch (target.Demand.Kind)
		{
			case JiraDemandKind.Issue when result.Issue is { } issue:
				return state with { Issue = Row(issue), HeaderUrl = JiraUrls.Issue(site, issue.Key) };
			case JiraDemandKind.Board when result.Sprint is { } sprint:
				return Sprint(state, options, sprint, now, zone);
			case JiraDemandKind.Assigned:
			case JiraDemandKind.Query:
				var jql = target.Demand.Kind == JiraDemandKind.Assigned
					? JiraInstance.AssignedListJql
					: target.Demand.Value;
				return state with
				{
					Count = result.Count?.ToString("N0", CultureInfo.CurrentCulture),
					Rows = [.. result.Issues.Select(Row)],
					HeaderUrl = JiraUrls.Search(site, jql)
				};
			default:
				return new JiraViewState
				{
					Title = title,
					Message = FailureMessage(target.Demand, JiraFailure.NotFound)
				};
		}
	}

	internal static string CategoryColor(string? category)
	{
		return category switch
		{
			JiraStatusCategories.New => NewColor,
			JiraStatusCategories.InProgress => InProgressColor,
			JiraStatusCategories.Done => DoneColor,
			_ => UnknownColor
		};
	}

	private static JiraViewState Sprint(
		JiraViewState state,
		JiraWidgetOptions options,
		JiraSprintState sprint,
		DateTimeOffset now,
		TimeZoneInfo zone)
	{
		if (sprint.BoardMissing)
		{
			return new JiraViewState
			{
				Title = state.Title,
				Message = Strings.BoardNotFound(sprint.BoardId.ToString(CultureInfo.InvariantCulture))
			};
		}

		var board = JiraUrls.Board(state.Site!, sprint.BoardId);
		if (sprint.Sprint is not { } active)
		{
			return state with { Message = Strings.NoActiveSprint(), HeaderUrl = board };
		}

		var total = sprint.Total ?? 0;
		var done = sprint.Done ?? 0;
		return state with
		{
			Title = options.DisplayName ?? active.Name,
			Progress = total <= 0 ? 0 : Math.Clamp((double)done / total, 0, 1),
			ProgressText = Strings.SprintProgress(done.ToString("N0", CultureInfo.CurrentCulture),
				total.ToString("N0", CultureInfo.CurrentCulture)),
			Remaining = Remaining(active.EndDate, now, zone),
			HeaderUrl = board
		};
	}

	private static LocalizedText Remaining(DateTimeOffset? end, DateTimeOffset now, TimeZoneInfo zone)
	{
		if (end is not { } date)
		{
			return default;
		}

		if (date <= now)
		{
			return Strings.SprintEnded();
		}

		var days = JiraVariables.DaysLeft(date, now);
		return TimeZoneInfo.ConvertTime(date, zone).Date == TimeZoneInfo.ConvertTime(now, zone).Date
			? Strings.EndsToday()
			: Strings.DaysLeft((int)Math.Min(days, int.MaxValue));
	}

	private static LocalizedText FailureMessage(JiraDemand demand, JiraFailure failure)
	{
		return demand.Kind switch
		{
			JiraDemandKind.Query when failure == JiraFailure.Rejected => Strings.QueryRejected(),
			JiraDemandKind.Issue when failure is JiraFailure.NotFound or JiraFailure.Forbidden
				=> Errors.IssueNotFound(demand.Value),
			JiraDemandKind.Board when failure is JiraFailure.NotFound or JiraFailure.Forbidden
				=> Strings.BoardNotFound(demand.Value),
			_ => JiraText.Failure(failure)
		};
	}

	private static LocalizedText Title(JiraWidgetOptions options, JiraWidgetTarget? target)
	{
		if (options.DisplayName is { } name)
		{
			return name;
		}

		return options.View switch
		{
			JiraWidgetType.AssignedView => Strings.AssignedTitle(),
			JiraWidgetType.QueryView => target?.Name is { } query ? query : Strings.SearchTitle(),
			JiraWidgetType.IssueView => target?.Name is { } key ? key : JiraViewState.DefaultTitle,
			_ => Strings.SprintTitle()
		};
	}

	private static JiraRow Row(JiraIssue issue)
	{
		return new JiraRow(issue.Key,
			issue.Summary,
			issue.Status,
			CategoryColor(issue.StatusCategory),
			issue.Assignee is { Length: > 0 } assignee ? assignee : Strings.Unassigned());
	}
}
