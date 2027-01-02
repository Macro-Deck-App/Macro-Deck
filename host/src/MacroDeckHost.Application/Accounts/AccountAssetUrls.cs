namespace MacroDeckHost.Application.Accounts;

public static class AccountAssetUrls
{
	// The host fetches with its own network position, so only the issuer's public asset route is allowed.
	public static bool IsTrusted(AccountEndpoints endpoints, string? url)
	{
		var issuer = new Uri(endpoints.Issuer);

		return Uri.TryCreate(url, UriKind.Absolute, out var uri)
			&& uri.Scheme == issuer.Scheme
			&& string.Equals(uri.Host, issuer.Host, StringComparison.OrdinalIgnoreCase)
			&& uri.Port == issuer.Port
			&& uri.UserInfo.Length == 0
			&& uri.AbsolutePath.StartsWith("/assets/", StringComparison.Ordinal);
	}
}
