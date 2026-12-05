using System.Text.RegularExpressions;
using MacroDeckHost.Integrations.GitHub.Configuration;

namespace MacroDeckHost.Integrations.GitHub.Protocol;

internal static partial class GitHubUrls
{
	[GeneratedRegex(@"/repos/(?<owner>[^/]+)/(?<name>[^/]+)/(?<kind>issues|pulls)/(?<number>\d+)$")]
	private static partial Regex SubjectPattern();

	[GeneratedRegex(@"\A[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})/[A-Za-z0-9._-]{1,100}\z")]
	private static partial Regex RepositoryPattern();

	public static bool IsRepository(string? value)
	{
		return value is not null
			&& RepositoryPattern().IsMatch(value)
			&& !value.EndsWith("/.", StringComparison.Ordinal)
			&& !value.EndsWith("/..", StringComparison.Ordinal);
	}

	public static string? NormalizeRepository(string? value)
	{
		var text = value?.Trim().Trim('/');
		if (string.IsNullOrEmpty(text))
		{
			return null;
		}

		foreach (var prefix in new[] { "https://github.com/", "http://github.com/", "github.com/" })
		{
			if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				text = text[prefix.Length..];
				break;
			}
		}

		if (text.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
		{
			text = text[..^4];
		}

		return IsRepository(text) ? text : null;
	}

	public static Uri Repository(GitHubEndpoints endpoints, string repository)
	{
		return endpoints.Path(repository);
	}

	public static Uri Search(GitHubEndpoints endpoints, string query)
	{
		return endpoints.Path("issues?q=" + Uri.EscapeDataString(query));
	}

	public static Uri Notifications(GitHubEndpoints endpoints)
	{
		return endpoints.Path("notifications");
	}

	public static Uri NotificationTarget(GitHubEndpoints endpoints, string repository, string type, string? apiUrl)
	{
		if (apiUrl is not null && SubjectPattern().Match(apiUrl) is { Success: true } match)
		{
			var kind = match.Groups["kind"].Value == "pulls" ? "pull" : "issues";
			return endpoints.Path(
				$"{match.Groups["owner"].Value}/{match.Groups["name"].Value}/{kind}/{match.Groups["number"].Value}");
		}

		if (repository.Length == 0)
		{
			return Notifications(endpoints);
		}

		return type switch
		{
			"Release" => endpoints.Path(repository + "/releases"),
			"CheckSuite" or "WorkflowRun" => endpoints.Path(repository + "/actions"),
			"Discussion" => endpoints.Path(repository + "/discussions"),
			_ => endpoints.Path("notifications?query=" + Uri.EscapeDataString("repo:" + repository))
		};
	}
}
