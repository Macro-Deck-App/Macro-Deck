using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubTrafficOptions
{
	public const string RepositoryKey = "repository";

	public const string ChartKey = "chart";

	public const string ViewsChart = "views";

	public const string UniqueViewsChart = "uniqueViews";

	public const string ClonesChart = "clones";

	public const string UniqueClonesChart = "uniqueClones";

	public static readonly IReadOnlyList<string> Charts =
		[ViewsChart, UniqueViewsChart, ClonesChart, UniqueClonesChart];

	public string? Repository { get; init; }

	public string Chart { get; init; } = ViewsChart;

	public string Accent { get; init; } = GitHubWidgetStyle.Accent;

	public string? Title { get; init; }

	public GitHubDemand Views => GitHubDemand.ForRepository(GitHubDemandKind.TrafficViews, Repository!);

	public GitHubDemand Clones => GitHubDemand.ForRepository(GitHubDemandKind.TrafficClones, Repository!);

	public static GitHubTrafficOptions Parse(JsonElement data)
	{
		return new GitHubTrafficOptions
		{
			Repository = GitHubUrls.NormalizeRepository(GitHubWidgetData.String(data, RepositoryKey)),
			Chart = GitHubWidgetData.Choice(data, ChartKey, Charts, ViewsChart),
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Accent),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public IReadOnlyList<GitHubDemand> Demands()
	{
		return Repository is null ? [] : [Views, Clones];
	}

	public IReadOnlyList<double> Points(GitHubTraffic? views, GitHubTraffic? clones)
	{
		var source = Chart is ClonesChart or UniqueClonesChart ? clones : views;
		if (source is null || source.Days.Count == 0)
		{
			return [];
		}

		var unique = Chart is UniqueViewsChart or UniqueClonesChart;
		var values = source.Days.OrderBy(day => day.Date).Select(day => unique ? day.Uniques : day.Count).ToList();
		var maximum = values.Max();
		return [.. values.Select(value => maximum == 0 ? 0d : (double)value / maximum)];
	}
}
