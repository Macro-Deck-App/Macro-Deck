using System.Globalization;
using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubCommitsOptions
{
	public const string RepositoryKey = "repository";

	public const string BranchKey = "branch";

	public const string RangeKey = "range";

	public const string WeekRange = "7d";

	public const string TwoWeeksRange = "14d";

	public const string EightWeeksRange = "8w";

	public const string QuarterRange = "12w";

	public const string HalfYearRange = "26w";

	public const int DailyLimit = 100;

	public const int ListLimit = 10;

	public static readonly IReadOnlyList<string> Ranges
		= [WeekRange, TwoWeeksRange, EightWeeksRange, QuarterRange, HalfYearRange];

	public string? Repository { get; init; }

	public string? Branch { get; init; }

	public string Range { get; init; } = QuarterRange;

	public string Accent { get; init; } = GitHubWidgetStyle.Accent;

	public string? Title { get; init; }

	public bool Daily => Range.EndsWith('d');

	public int Periods => int.Parse(Range[..^1], CultureInfo.InvariantCulture);

	public static GitHubCommitsOptions Parse(JsonElement data)
	{
		return new GitHubCommitsOptions
		{
			Repository = GitHubUrls.NormalizeRepository(GitHubWidgetData.String(data, RepositoryKey)),
			Branch = GitHubWidgetData.String(data, BranchKey),
			Range = GitHubWidgetData.Choice(data, RangeKey, Ranges, QuarterRange),
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Accent),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public IReadOnlyList<GitHubDemand> Demands(string repository)
	{
		var commits = new GitHubDemand(GitHubDemandKind.Commits,
			new GitHubDemandParams
			{
				Repository = repository,
				Ref = Branch,
				Limit = Daily ? DailyLimit : ListLimit
			});
		return Daily
			? [commits]
			: [commits, GitHubDemand.ForRepository(GitHubDemandKind.CommitActivity, repository)];
	}

	public Uri Page(GitHubEndpoints endpoints, string repository)
	{
		ArgumentNullException.ThrowIfNull(endpoints);

		var branch = Branch is null
			? string.Empty
			: "/" + string.Join('/', Branch.Split('/').Select(Uri.EscapeDataString));
		return endpoints.Path(repository + "/commits" + branch);
	}
}
