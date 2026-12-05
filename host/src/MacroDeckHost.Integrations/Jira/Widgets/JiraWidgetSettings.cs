using System.Globalization;
using System.Text.Json;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.State;
using MacroDeckHost.Integrations.Ui;

namespace MacroDeckHost.Integrations.Jira.Widgets;

internal sealed record JiraWidgetOptions
{
	public string? InstanceId { get; init; }

	public string? DisplayName { get; init; }

	public string View { get; init; } = JiraWidgetType.AssignedView;

	public string? Query { get; init; }

	public string? Jql { get; init; }

	public string? IssueKey { get; init; }

	public string? Board { get; init; }
}

internal sealed record JiraWidgetTarget(JiraDemand Demand, string? Name);

internal static class JiraWidgetSettings
{
	public static JiraWidgetOptions Parse(JsonElement data)
	{
		var view = ReadString(data, JiraWidgetType.ViewKey);

		return new JiraWidgetOptions
		{
			InstanceId = ReadString(data, JiraWidgetType.InstanceKey),
			DisplayName = ReadString(data, JiraWidgetType.DisplayNameKey),
			View = view is not null && JiraWidgetType.Views.Contains(view, StringComparer.Ordinal)
				? view
				: JiraWidgetType.AssignedView,
			Query = ReadString(data, JiraWidgetType.QueryKey),
			Jql = ReadString(data, JiraWidgetType.JqlKey),
			IssueKey = ReadString(data, JiraWidgetType.IssueKeyKey),
			Board = ReadString(data, JiraWidgetType.BoardKey)
		};
	}

	public static string? BackgroundColor(JsonElement data)
	{
		return WidgetBackgroundColor.Normalize(ReadString(data, JiraWidgetType.BackgroundColorKey));
	}

	public static JiraWidgetTarget? Target(JiraWidgetOptions options, JiraSnapshot snapshot)
	{
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(snapshot);

		switch (options.View)
		{
			case JiraWidgetType.QueryView:
				if (options.Jql is { } jql)
				{
					return new JiraWidgetTarget(new JiraDemand(JiraDemandKind.Query, jql), null);
				}

				var saved = options.Query is { } name
					? snapshot.Queries.FirstOrDefault(query
						=> string.Equals(query.Name, name, StringComparison.Ordinal))
					: snapshot.Queries.Count > 0
						? snapshot.Queries[0]
						: null;
				return saved is null
					? null
					: new JiraWidgetTarget(new JiraDemand(JiraDemandKind.Query, saved.Jql), saved.Name);
			case JiraWidgetType.IssueView:
				return JiraWatchSettings.NormalizeIssueKey(options.IssueKey) is { } key
					? new JiraWidgetTarget(new JiraDemand(JiraDemandKind.Issue, key), key)
					: null;
			case JiraWidgetType.SprintView:
				var board = JiraWatchSettings.ParseBoard(options.Board)
					?? (snapshot.Boards.Count > 0 ? snapshot.Boards[0].Id : null);
				return board is { } id
					? new JiraWidgetTarget(BoardDemand(id),
						snapshot.Boards.FirstOrDefault(configured => configured.Id == id)?.Name)
					: null;
			default:
				return new JiraWidgetTarget(JiraDemand.Assigned, null);
		}
	}

	public static JiraDemand BoardDemand(long boardId)
	{
		return new JiraDemand(JiraDemandKind.Board, boardId.ToString(CultureInfo.InvariantCulture));
	}

	private static string? ReadString(JsonElement data, string name)
	{
		return data.ValueKind == JsonValueKind.Object
			&& data.TryGetProperty(name, out var value)
			&& value.ValueKind == JsonValueKind.String
			&& value.GetString()?.Trim() is { Length: > 0 } text
				? text
				: null;
	}
}
