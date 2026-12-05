using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubMilestoneOptions
{
	public const string RepositoryKey = "repository";

	public const string MilestoneKey = "milestone";

	public const int Limit = GitHubPageSizes.Milestones;

	public string? Repository { get; init; }

	public string? Milestone { get; init; }

	public string Accent { get; init; } = GitHubWidgetStyle.Merged;

	public string? Title { get; init; }

	public GitHubDemand? Demand
		=> Repository is null
			? null
			: GitHubDemand.Of(GitHubDemandKind.Milestones,
				new GitHubDemandParams
				{
					Repository = Repository, State = Milestone is null ? "open" : "all", Limit = Limit
				});

	public static GitHubMilestoneOptions Parse(JsonElement data)
	{
		return new GitHubMilestoneOptions
		{
			Repository = GitHubUrls.NormalizeRepository(GitHubWidgetData.String(data, RepositoryKey)),
			Milestone = GitHubWidgetData.String(data, MilestoneKey),
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Merged),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public GitHubMilestone? Select(IReadOnlyList<GitHubMilestone>? milestones)
	{
		if (milestones is null)
		{
			return null;
		}

		if (Milestone is { } title)
		{
			return milestones
				.Where(candidate => string.Equals(candidate.Title, title, StringComparison.OrdinalIgnoreCase))
				.OrderBy(candidate => IsOpen(candidate) ? 0 : 1)
				.FirstOrDefault();
		}

		var open = milestones.Where(IsOpen).ToList();
		return open.Where(candidate => candidate.DueOn is not null)
				.OrderBy(candidate => candidate.DueOn)
				.FirstOrDefault()
			?? open.OrderBy(candidate => candidate.Number).FirstOrDefault();
	}

	public static bool IsOpen(GitHubMilestone milestone)
	{
		ArgumentNullException.ThrowIfNull(milestone);

		return string.Equals(milestone.State, "open", StringComparison.OrdinalIgnoreCase);
	}

	public static int? DaysLeft(GitHubMilestone milestone, DateTimeOffset now)
	{
		ArgumentNullException.ThrowIfNull(milestone);

		return milestone.DueOn is { } due
			? DateOnly.FromDateTime(due.UtcDateTime).DayNumber - DateOnly.FromDateTime(now.UtcDateTime).DayNumber
			: null;
	}
}
