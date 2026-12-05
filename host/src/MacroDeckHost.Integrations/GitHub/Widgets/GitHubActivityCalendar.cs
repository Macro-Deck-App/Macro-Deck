using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubActivityStats(long Total, int Today, int CurrentStreak, int LongestStreak);

internal sealed class GitHubActivityCalendar
{
	public const string Empty = "#00000000";

	private const int DaysPerWeek = 7;

	private static readonly string[] _alphas = ["", "59", "8c", "bf", "ff"];

	private readonly Dictionary<DateOnly, GitHubContributionDay> _days;

	private GitHubActivityCalendar(GitHubContributions? contributions, DateOnly today)
	{
		Today = today;
		_days = [];
		foreach (var day in contributions?.Days ?? GitHubList<GitHubContributionDay>.Empty)
		{
			_days[day.Date] = day;
		}

		Stats = Compute(contributions, today);
	}

	public DateOnly Today { get; }

	public GitHubActivityStats Stats { get; }

	public static GitHubActivityCalendar From(GitHubContributions? contributions, DateOnly today)
	{
		return new GitHubActivityCalendar(contributions, today);
	}

	public static GitHubActivityStats Compute(GitHubContributions? contributions, DateOnly today)
	{
		var counts = new Dictionary<DateOnly, int>();
		foreach (var day in contributions?.Days ?? GitHubList<GitHubContributionDay>.Empty)
		{
			if (day.Date <= today)
			{
				counts[day.Date] = day.Count;
			}
		}

		var current = 0;
		var cursor = counts.GetValueOrDefault(today) > 0 ? today : today.AddDays(-1);
		while (counts.GetValueOrDefault(cursor) > 0)
		{
			current++;
			cursor = cursor.AddDays(-1);
		}

		var longest = 0;
		var run = 0;
		DateOnly? previous = null;
		foreach (var (date, count) in counts.OrderBy(pair => pair.Key))
		{
			if (count <= 0)
			{
				run = 0;
				previous = null;
				continue;
			}

			run = previous == date.AddDays(-1) ? run + 1 : 1;
			previous = date;
			longest = Math.Max(longest, run);
		}

		return new GitHubActivityStats(contributions?.Total ?? 0, counts.GetValueOrDefault(today), current, longest);
	}

	public static string LevelColor(string accent, int level)
	{
		var baseColor = accent.Length >= 7 ? accent[..7] : GitHubWidgetStyle.Open;
		return level <= 0 ? GitHubWidgetStyle.Neutral + "33" : baseColor + _alphas[Math.Min(level, 4)];
	}

	public string Cell(int index, int weeks, string accent)
	{
		var date = DateAt(index, weeks);
		if (date > Today)
		{
			return Empty;
		}

		return LevelColor(accent, _days.TryGetValue(date, out var day) ? Level(day) : 0);
	}

	public static int CellCount(int weeks)
	{
		return weeks * DaysPerWeek;
	}

	private DateOnly DateAt(int index, int weeks)
	{
		var row = index / weeks;
		var column = index % weeks;
		var lastWeekStart = Today.AddDays(-(int)Today.DayOfWeek);
		return lastWeekStart.AddDays((column - (weeks - 1)) * DaysPerWeek + row);
	}

	private static int Level(GitHubContributionDay day)
	{
		return day.Count <= 0 ? 0 : Math.Clamp(day.Level, 1, 4);
	}
}
