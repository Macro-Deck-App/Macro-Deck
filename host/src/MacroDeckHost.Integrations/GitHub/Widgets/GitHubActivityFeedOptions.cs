using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubActivityFeedOptions
{
	public const string RepositoriesKey = "repositories";

	public const string TypesKey = "types";

	public const string IssuesType = "issues";

	public const string PullRequestsType = "pullRequests";

	public const string CommentsType = "comments";

	public const string PushesType = "pushes";

	public const string ReleasesType = "releases";

	public const string OtherType = "other";

	public const int Limit = 30;

	public static readonly IReadOnlyList<string> Types =
		[IssuesType, PullRequestsType, CommentsType, PushesType, ReleasesType, OtherType];

	public IReadOnlyList<string> Repositories { get; init; } = [];

	public IReadOnlyList<string> VisibleTypes { get; init; } = Types;

	public string Accent { get; init; } = GitHubWidgetStyle.Accent;

	public string? Title { get; init; }

	public static GitHubActivityFeedOptions Parse(JsonElement data)
	{
		var hasTypes = data.ValueKind == JsonValueKind.Object && data.TryGetProperty(TypesKey, out _);

		return new GitHubActivityFeedOptions
		{
			Repositories =
			[
				.. GitHubWidgetData.List(data, RepositoriesKey)
					.Select(GitHubUrls.NormalizeRepository)
					.OfType<string>()
					.Distinct(StringComparer.OrdinalIgnoreCase)
			],
			VisibleTypes = hasTypes
				?
				[
					.. GitHubWidgetData.List(data, TypesKey).Where(type => Types.Contains(type, StringComparer.Ordinal))
				]
				: Types,
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Accent),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public IReadOnlyList<GitHubDemand> Demands()
	{
		return
		[
			.. Repositories.Select(repository
				=> GitHubDemand.ForRepository(GitHubDemandKind.RepositoryEvents, repository, Limit))
		];
	}

	public bool Shows(string type)
	{
		return VisibleTypes.Contains(type, StringComparer.Ordinal);
	}

	public static string Category(string eventType)
	{
		return eventType switch
		{
			"IssuesEvent" => IssuesType,
			"PullRequestEvent" => PullRequestsType,
			"IssueCommentEvent"
				or "CommitCommentEvent"
				or "PullRequestReviewEvent"
				or "PullRequestReviewCommentEvent"
				or "DiscussionCommentEvent" => CommentsType,
			"PushEvent" => PushesType,
			"ReleaseEvent" => ReleasesType,
			_ => OtherType
		};
	}
}
