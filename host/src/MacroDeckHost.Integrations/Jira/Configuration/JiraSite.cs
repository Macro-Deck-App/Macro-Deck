using System.Text.RegularExpressions;

namespace MacroDeckHost.Integrations.Jira.Configuration;

internal static partial class JiraSite
{
	public const string ExampleUrl = "https://your-team.atlassian.net";

	private const string CloudDomain = ".atlassian.net";

	public static Uri? TryBuild(string? site)
	{
		var value = (site ?? string.Empty).Trim();

		var cut = value.IndexOfAny(['?', '#']);
		if (cut >= 0)
		{
			value = value[..cut].Trim();
		}

		if (value.Length == 0)
		{
			return null;
		}

		if (!value.Contains("://", StringComparison.Ordinal))
		{
			value = BareSiteName().IsMatch(value)
				? "https://" + value.ToLowerInvariant() + CloudDomain
				: "https://" + value;
		}

		if (!Uri.TryCreate(value, UriKind.Absolute, out var parsed)
			|| string.IsNullOrEmpty(parsed.Host)
			|| !string.IsNullOrEmpty(parsed.UserInfo)
			|| !parsed.Host.Contains('.', StringComparison.Ordinal) && !IsLoopback(parsed))
		{
			return null;
		}

		// Basic auth carries the API token, so plain http is allowed only where it never leaves the computer.
		var allowed = parsed.Scheme == Uri.UriSchemeHttps || parsed.Scheme == Uri.UriSchemeHttp && IsLoopback(parsed);
		return allowed ? new Uri(parsed.GetLeftPart(UriPartial.Authority) + "/") : null;
	}

	public static string Origin(Uri site)
	{
		ArgumentNullException.ThrowIfNull(site);
		return site.GetLeftPart(UriPartial.Authority);
	}

	private static bool IsLoopback(Uri uri)
	{
		return uri.Host is "localhost" or "127.0.0.1" or "[::1]" or "::1";
	}

	[GeneratedRegex("^[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?$")]
	private static partial Regex BareSiteName();
}
