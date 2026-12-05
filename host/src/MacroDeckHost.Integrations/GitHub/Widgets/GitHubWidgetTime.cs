using MacroDeck.Localization;
using Strings = MacroDeckHost.Localization.AppStrings.Settings.RelativeTime;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubWidgetTime
{
	public static DateTimeOffset Now => TimeProvider.System.GetUtcNow();

	public static LocalizedText? Ago(DateTimeOffset? at)
	{
		return Ago(at, Now);
	}

	public static LocalizedText? Ago(DateTimeOffset? at, DateTimeOffset now)
	{
		if (at is not { } time)
		{
			return null;
		}

		var elapsed = now - time;
		if (elapsed < TimeSpan.FromMinutes(1))
		{
			return Strings.JustNow();
		}

		if (elapsed < TimeSpan.FromHours(1))
		{
			return Strings.MinutesAgo((int)elapsed.TotalMinutes);
		}

		return elapsed < TimeSpan.FromDays(1)
			? Strings.HoursAgo((int)elapsed.TotalHours)
			: Strings.DaysAgo((int)Math.Min(elapsed.TotalDays, int.MaxValue));
	}
}
