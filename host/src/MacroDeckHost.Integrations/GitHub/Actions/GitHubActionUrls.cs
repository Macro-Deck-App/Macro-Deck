using System.Globalization;
using System.Text;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Protocol;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed record GitHubListFilter
{
	public string? Repository { get; init; }

	public string? Organization { get; init; }

	public IReadOnlyList<(string Qualifier, string Value)> Qualifiers { get; init; } = [];
}

internal static class GitHubActionUrls
{
	public const string ReviewQueueQuery = "is:open is:pr review-requested:@me archived:false";

	public static Uri IssueList(GitHubEndpoints endpoints, GitHubListFilter filter)
	{
		return List(endpoints, filter, "is:issue", "issues");
	}

	public static Uri PullRequestList(GitHubEndpoints endpoints, GitHubListFilter filter)
	{
		return List(endpoints, filter, "is:pr", "pulls");
	}

	public static Uri ReviewQueue(GitHubEndpoints endpoints)
	{
		return endpoints.Path("pulls?q=" + Uri.EscapeDataString(ReviewQueueQuery));
	}

	public static Uri Notifications(GitHubEndpoints endpoints, string? repository)
	{
		return repository is null
			? GitHubUrls.Notifications(endpoints)
			: GitHubUrls.NotificationTarget(endpoints, repository, string.Empty, null);
	}

	public static Uri LatestRelease(GitHubEndpoints endpoints, string repository)
	{
		return endpoints.Path(repository + "/releases/latest");
	}

	public static Uri Releases(GitHubEndpoints endpoints, string repository)
	{
		return endpoints.Path(repository + "/releases");
	}

	public static Uri Project(GitHubEndpoints endpoints, bool organization, string owner, long number)
	{
		return endpoints.Path(string.Create(CultureInfo.InvariantCulture,
			$"{(organization ? "orgs" : "users")}/{owner}/projects/{number}"));
	}

	public static string Quote(string value)
	{
		var cleaned = value.Replace("\"", string.Empty, StringComparison.Ordinal);
		return cleaned.Any(char.IsWhiteSpace) ? "\"" + cleaned + "\"" : cleaned;
	}

	private static Uri List(GitHubEndpoints endpoints, GitHubListFilter filter, string kind, string page)
	{
		var query = new StringBuilder(kind);
		if (filter.Repository is null && filter.Organization is not null)
		{
			query.Append(" org:").Append(filter.Organization);
		}

		foreach (var (qualifier, value) in filter.Qualifiers)
		{
			query.Append(' ').Append(qualifier).Append(':').Append(Quote(value));
		}

		var search = "?q=" + Uri.EscapeDataString(query.ToString());
		return filter.Repository is { } repository
			? endpoints.Path(repository + "/" + page + search)
			: endpoints.Path(page + search);
	}
}
