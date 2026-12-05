using System.Net;

namespace MacroDeckHost.Integrations.GitHub.Configuration;

internal enum GitHubEnterpriseUrlError
{
	None,
	Invalid,
	NotHttps
}

internal sealed record GitHubEndpoints(Uri Web, Uri Api, Uri GraphQl, bool IsEnterprise)
{
	public const string ExampleEnterpriseUrl = "https://github.example.com";

	public static readonly GitHubEndpoints GitHubCom = new(new Uri("https://github.com/"),
		new Uri("https://api.github.com/"),
		new Uri("https://api.github.com/graphql"),
		false);

	public static GitHubEndpoints ForEnterprise(Uri origin)
	{
		ArgumentNullException.ThrowIfNull(origin);

		var web = new Uri(origin.GetLeftPart(UriPartial.Authority) + "/");
		return new GitHubEndpoints(web, new Uri(web, "api/v3/"), new Uri(web, "api/graphql"), true);
	}

	public static GitHubEndpoints FromStored(string? enterpriseUrl)
	{
		return TryParseEnterprise(enterpriseUrl, out var origin) == GitHubEnterpriseUrlError.None && origin is not null
			? ForEnterprise(origin)
			: GitHubCom;
	}

	// An access token is sent to this host, so plain http is only accepted for a server on this machine.
	public static GitHubEnterpriseUrlError TryParseEnterprise(string? raw, out Uri? origin)
	{
		origin = null;
		var text = raw?.Trim();
		if (string.IsNullOrEmpty(text))
		{
			return GitHubEnterpriseUrlError.None;
		}

		if (!text.Contains("://", StringComparison.Ordinal))
		{
			text = "https://" + text;
		}

		if (!Uri.TryCreate(text, UriKind.Absolute, out var parsed)
			|| parsed.Scheme is not ("https" or "http")
			|| string.IsNullOrEmpty(parsed.Host)
			|| !string.IsNullOrEmpty(parsed.UserInfo))
		{
			return GitHubEnterpriseUrlError.Invalid;
		}

		if (parsed.Scheme == "http" && !IsLoopback(parsed))
		{
			return GitHubEnterpriseUrlError.NotHttps;
		}

		origin = new Uri(parsed.GetLeftPart(UriPartial.Authority) + "/");
		return GitHubEnterpriseUrlError.None;
	}

	public string? EnterpriseOrigin => IsEnterprise ? Web.GetLeftPart(UriPartial.Authority) : null;

	public Uri Repository(string repository)
	{
		return new Uri(Web, repository);
	}

	public Uri Path(string relative)
	{
		return new Uri(Web, relative);
	}

	private static bool IsLoopback(Uri uri)
	{
		return uri.IsLoopback
			|| string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)
			|| IPAddress.TryParse(uri.Host.Trim('[', ']'), out var address) && IPAddress.IsLoopback(address);
	}
}
