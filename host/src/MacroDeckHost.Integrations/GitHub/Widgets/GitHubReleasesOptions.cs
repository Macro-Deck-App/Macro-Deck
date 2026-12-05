using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubReleasesOptions
{
	public const string RepositoriesKey = "repositories";

	public const string PrereleasesKey = "includePrereleases";

	public const int Limit = GitHubPageSizes.Releases;

	public IReadOnlyList<string> Repositories { get; init; } = [];

	public bool IncludePrereleases { get; init; }

	public string Accent { get; init; } = GitHubWidgetStyle.Accent;

	public string? Title { get; init; }

	public static GitHubReleasesOptions Parse(JsonElement data)
	{
		return new GitHubReleasesOptions
		{
			Repositories =
			[
				.. GitHubWidgetData.List(data, RepositoriesKey)
					.Select(GitHubUrls.NormalizeRepository)
					.OfType<string>()
					.Distinct(StringComparer.OrdinalIgnoreCase)
			],
			IncludePrereleases = GitHubWidgetData.Bool(data, PrereleasesKey, false),
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Accent),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public IReadOnlyList<GitHubDemand> Demands()
	{
		return [.. Repositories.Select(Demand)];
	}

	public GitHubDemand Demand(string repository)
	{
		// The latest-release endpoint skips drafts and pre-releases, so pre-releases need the release list.
		return IncludePrereleases
			? GitHubDemand.ForRepository(GitHubDemandKind.Releases, repository, Limit)
			: GitHubDemand.ForRepository(GitHubDemandKind.LatestRelease, repository);
	}

	public static GitHubRelease? Latest(object? data)
	{
		return data switch
		{
			GitHubLatestRelease latest => latest.Release,
			GitHubList<GitHubRelease> releases => releases.Where(release => !release.Draft)
				.OrderByDescending(release => release.PublishedAt ?? DateTimeOffset.MinValue)
				.FirstOrDefault(),
			_ => null
		};
	}
}
