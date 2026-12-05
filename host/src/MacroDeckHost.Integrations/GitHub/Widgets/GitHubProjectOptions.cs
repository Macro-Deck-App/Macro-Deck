using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubProjectGroup(string Key, string? Status, int Count);

internal sealed record GitHubProjectOptions
{
	public const string OwnerKey = "owner";

	public const string NumberKey = "number";

	public const string StatusKey = "status";

	public const string DoneStatusKey = "doneStatus";

	public const string DefaultDoneStatus = "Done";

	public const int Limit = 500;

	public string? Owner { get; init; }

	public int Number { get; init; }

	public string? Status { get; init; }

	public string DoneStatus { get; init; } = DefaultDoneStatus;

	public string Accent { get; init; } = GitHubWidgetStyle.Accent;

	public string? Title { get; init; }

	public GitHubDemand? Demand
		=> Number <= 0
			? null
			: GitHubDemand.Of(GitHubDemandKind.ProjectItems,
				new GitHubDemandParams { Owner = Owner, Number = Number, Limit = Limit });

	public static GitHubProjectOptions Parse(JsonElement data)
	{
		return new GitHubProjectOptions
		{
			Owner = GitHubWidgetData.String(data, OwnerKey)?.TrimStart('@'),
			Number = GitHubWidgetData.Int(data, NumberKey, 0, 0, int.MaxValue),
			Status = GitHubWidgetData.String(data, StatusKey),
			DoneStatus = GitHubWidgetData.String(data, DoneStatusKey) ?? DefaultDoneStatus,
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Accent),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public static IReadOnlyList<GitHubProjectGroup> Groups(GitHubProject? project)
	{
		return project is null
			? []
			:
			[
				.. project.Items.GroupBy(item => item.Status ?? string.Empty, StringComparer.OrdinalIgnoreCase)
					.Select(group => new GitHubProjectGroup("s" + group.Key,
						group.Key.Length == 0 ? null : group.First().Status,
						group.Count()))
			];
	}

	public static bool Partial(GitHubProject? project)
	{
		return project is not null && project.TotalCount > project.Items.Count;
	}

	public bool IsDone(string? status)
	{
		return string.Equals(status, DoneStatus, StringComparison.OrdinalIgnoreCase);
	}

	public double Progress(GitHubProject? project)
	{
		return project is not { Items.Count: > 0 }
			? 0
			: (double)project.Items.Count(item => IsDone(item.Status))
			/ Math.Max(project.Items.Count, project.TotalCount);
	}

	public string? ListedStatus(GitHubProject? project)
	{
		return Status ?? Groups(project).FirstOrDefault(group => !IsDone(group.Status))?.Status;
	}

	public IReadOnlyList<GitHubProjectItem> Listed(GitHubProject? project)
	{
		if (project is null)
		{
			return [];
		}

		var status = ListedStatus(project);
		return
		[
			.. project.Items.Where(item => string.Equals(item.Status, status, StringComparison.OrdinalIgnoreCase))
		];
	}
}
