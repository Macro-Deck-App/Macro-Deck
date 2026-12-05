using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubActivityOptions
{
	public const string UserKey = "user";

	public const string RangeKey = "range";

	public const string MonthRange = "1m";

	public const string QuarterRange = "3m";

	public const string HalfYearRange = "6m";

	public const string YearRange = "1y";

	public const int RecentWeeks = 12;

	public static readonly IReadOnlyList<string> Ranges = [MonthRange, QuarterRange, HalfYearRange, YearRange];

	public string? User { get; init; }

	public string Range { get; init; } = YearRange;

	public string Accent { get; init; } = GitHubWidgetStyle.Open;

	public string? Title { get; init; }

	public int Weeks
		=> Range switch
		{
			MonthRange => 5,
			QuarterRange => 13,
			HalfYearRange => 26,
			_ => 53
		};

	public int Days => Math.Min(Weeks * 7, 365);

	public static GitHubActivityOptions Parse(JsonElement data)
	{
		var user = GitHubWidgetData.String(data, UserKey)?.TrimStart('@');

		return new GitHubActivityOptions
		{
			User = user is { Length: > 0 } && !string.Equals(user, "me", StringComparison.OrdinalIgnoreCase)
				? user
				: null,
			Range = GitHubWidgetData.Choice(data, RangeKey, Ranges, YearRange),
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Open),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public GitHubDemand Demand()
	{
		return GitHubDemand.Of(GitHubDemandKind.Contributions,
			new GitHubDemandParams { Login = User, Days = Days });
	}

	public string? Login(GitHubAccountSnapshot? account)
	{
		return User ?? account?.Login;
	}
}
