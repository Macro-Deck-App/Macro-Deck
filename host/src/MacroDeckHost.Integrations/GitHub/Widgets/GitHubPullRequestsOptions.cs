using System.Text;
using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubPullRequestsOptions
{
	public const string ModeKey = "mode";

	public const string RepositoriesKey = "repositories";

	public const string AuthorKey = "author";

	public const string ReviewerKey = "reviewer";

	public const string ReviewRequestedKey = "reviewRequested";

	public const string LabelsKey = "labels";

	public const string DraftKey = "draft";

	public const string ChecksKey = "checks";

	public const string SortKey = "sort";

	public const string CounterMode = "counter";

	public const string ListMode = "list";

	public const string CombinedMode = "combined";

	public const string Any = "any";

	public const string OnlyDraft = "only";

	public const string ExcludeDraft = "exclude";

	public const string SuccessChecks = "success";

	public const string FailureChecks = "failure";

	public const string PendingChecks = "pending";

	public const string NewestSort = "newest";

	public const string OldestSort = "oldest";

	public const string UpdatedSort = "updated";

	public const string CommentsSort = "comments";

	public const string Me = "@me";

	public const int Limit = 20;

	public static readonly IReadOnlyList<string> Modes = [CounterMode, ListMode, CombinedMode];

	public static readonly IReadOnlyList<string> Drafts = [Any, OnlyDraft, ExcludeDraft];

	public static readonly IReadOnlyList<string> Checks = [Any, SuccessChecks, FailureChecks, PendingChecks];

	public static readonly IReadOnlyList<string> Sorts = [NewestSort, OldestSort, UpdatedSort, CommentsSort];

	public string Mode { get; init; } = CombinedMode;

	public IReadOnlyList<string> Repositories { get; init; } = [];

	public string? Author { get; init; }

	public string? Reviewer { get; init; }

	public bool ReviewRequested { get; init; }

	public IReadOnlyList<string> Labels { get; init; } = [];

	public string Draft { get; init; } = Any;

	public string ChecksState { get; init; } = Any;

	public string Sort { get; init; } = NewestSort;

	public string Accent { get; init; } = GitHubWidgetStyle.Merged;

	public string? Title { get; init; }

	public static GitHubPullRequestsOptions Parse(JsonElement data)
	{
		return new GitHubPullRequestsOptions
		{
			Mode = GitHubWidgetData.Choice(data, ModeKey, Modes, CombinedMode),
			Repositories =
			[
				.. GitHubWidgetData.List(data, RepositoriesKey)
					.Select(GitHubUrls.NormalizeRepository)
					.OfType<string>()
					.Distinct(StringComparer.OrdinalIgnoreCase)
			],
			Author = GitHubWidgetData.String(data, AuthorKey),
			Reviewer = GitHubWidgetData.String(data, ReviewerKey),
			ReviewRequested = GitHubWidgetData.Bool(data, ReviewRequestedKey, false),
			Labels = GitHubWidgetData.List(data, LabelsKey),
			Draft = GitHubWidgetData.Choice(data, DraftKey, Drafts, Any),
			ChecksState = GitHubWidgetData.Choice(data, ChecksKey, Checks, Any),
			Sort = GitHubWidgetData.Choice(data, SortKey, Sorts, NewestSort),
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Merged),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public GitHubDemand Demand(string? login)
	{
		return GitHubDemand.Search(Query(login), Limit);
	}

	public string Query(string? login)
	{
		var query = new StringBuilder("is:pr is:open archived:false");
		foreach (var repository in Repositories)
		{
			query.Append(" repo:").Append(repository);
		}

		var author = Author;
		if (Repositories.Count == 0 && Author is null && Reviewer is null && !ReviewRequested)
		{
			author = Me;
		}

		Append(query, "author", author, login);
		Append(query, "reviewed-by", Reviewer, login);
		if (ReviewRequested)
		{
			Append(query, "review-requested", Me, login);
		}

		foreach (var label in Labels)
		{
			Append(query, "label", label, login);
		}

		if (Draft != Any)
		{
			query.Append(Draft == OnlyDraft ? " draft:true" : " draft:false");
		}

		if (ChecksState != Any)
		{
			query.Append(" status:").Append(ChecksState);
		}

		query.Append(" sort:")
			.Append(Sort switch
			{
				OldestSort => "created-asc",
				UpdatedSort => "updated-desc",
				CommentsSort => "comments-desc",
				_ => "created-desc"
			});
		return query.ToString();
	}

	private static void Append(StringBuilder query, string qualifier, string? value, string? login)
	{
		if (value is null)
		{
			return;
		}

		var resolved = string.Equals(value, Me, StringComparison.OrdinalIgnoreCase)
			? login ?? Me
			: value.TrimStart('@');
		var cleaned = resolved.Replace("\"", string.Empty, StringComparison.Ordinal);
		query.Append(' ')
			.Append(qualifier)
			.Append(':')
			.Append(cleaned.Any(char.IsWhiteSpace) ? "\"" + cleaned + "\"" : cleaned);
	}
}
