using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubRepositoryOptions
{
	public const string RepositoryKey = "repository";

	public const string MetricsKey = "metrics";

	public const string StarsMetric = "stars";

	public const string ForksMetric = "forks";

	public const string WatchersMetric = "watchers";

	public const string IssuesMetric = "issues";

	public const string PullRequestsMetric = "pullRequests";

	public const string ReleaseMetric = "release";

	public const string DownloadsMetric = "downloads";

	public static readonly IReadOnlyList<string> Metrics =
	[
		StarsMetric,
		ForksMetric,
		WatchersMetric,
		IssuesMetric,
		PullRequestsMetric,
		ReleaseMetric,
		DownloadsMetric
	];

	public string? Repository { get; init; }

	public IReadOnlyList<string> VisibleMetrics { get; init; } = Metrics;

	public string Accent { get; init; } = GitHubWidgetStyle.Pending;

	public string? Title { get; init; }

	public bool NeedsRelease => VisibleMetrics.Any(metric => metric is ReleaseMetric or DownloadsMetric);

	public static GitHubRepositoryOptions Parse(JsonElement data)
	{
		var chosen = GitHubWidgetData.List(data, MetricsKey);
		IReadOnlyList<string> metrics = [.. Metrics.Where(metric => chosen.Contains(metric, StringComparer.Ordinal))];

		return new GitHubRepositoryOptions
		{
			Repository = GitHubUrls.NormalizeRepository(GitHubWidgetData.String(data, RepositoryKey)),
			VisibleMetrics = metrics.Count > 0 ? metrics : Metrics,
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Pending),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public IReadOnlyList<GitHubDemand> Demands()
	{
		if (Repository is not { } repository)
		{
			return [];
		}

		var details = GitHubDemand.ForRepository(GitHubDemandKind.Repository, repository);
		return NeedsRelease
			? [details, GitHubDemand.ForRepository(GitHubDemandKind.LatestRelease, repository)]
			: [details];
	}
}
