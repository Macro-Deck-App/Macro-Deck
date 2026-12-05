using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubNotificationsOptions
{
	public const string RepositoryKey = "repository";

	public const string ReasonsKey = "reasons";

	public const int Limit = GitHubPageSizes.Notifications;

	public static readonly IReadOnlyList<string> Reasons =
	[
		"assign",
		"author",
		"comment",
		"ci_activity",
		"mention",
		"review_requested",
		"security_alert",
		"state_change",
		"subscribed",
		"team_mention"
	];

	public string? Repository { get; init; }

	public IReadOnlyList<string> ReasonFilter { get; init; } = [];

	public string Accent { get; init; } = GitHubWidgetStyle.Accent;

	public string? Title { get; init; }

	public static GitHubNotificationsOptions Parse(JsonElement data)
	{
		return new GitHubNotificationsOptions
		{
			Repository = GitHubUrls.NormalizeRepository(GitHubWidgetData.String(data, RepositoryKey)),
			ReasonFilter =
			[
				.. GitHubWidgetData.List(data, ReasonsKey)
					.Where(reason => Reasons.Contains(reason, StringComparer.Ordinal))
			],
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Accent),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public GitHubDemand Demand()
	{
		return GitHubDemand.Of(GitHubDemandKind.Notifications,
			new GitHubDemandParams { Repository = Repository, Limit = Limit });
	}

	public IReadOnlyList<GitHubNotification> Shown(GitHubNotifications? notifications)
	{
		return notifications is null
			? []
			: [.. notifications.Items.Where(item => item.Unread && Matches(item.Reason))];
	}

	private bool Matches(string? reason)
	{
		return ReasonFilter.Count == 0 || ReasonFilter.Contains(reason ?? string.Empty, StringComparer.Ordinal);
	}
}
