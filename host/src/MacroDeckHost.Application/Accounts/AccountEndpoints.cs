namespace MacroDeckHost.Application.Accounts;

public sealed record AccountEndpoints(string Issuer, string ClientId)
{
	public const string Scope = "openid profile offline_access";

	public const string DeviceCodeGrantType = "urn:ietf:params:oauth:grant-type:device_code";

	// Stored credentials are bound to this exact issuer string: changing it signs every user out.
	public static readonly AccountEndpoints Production = new("https://auth.macro-deck.app", "390578325090796895");

	public string TokenEndpoint => Issuer + "/oauth/v2/token";

	public string DeviceAuthorizationEndpoint => Issuer + "/oauth/v2/device_authorization";

	public string RevokeEndpoint => Issuer + "/oauth/v2/revoke";

	public string KeysEndpoint => Issuer + "/oauth/v2/keys";

	public string AccountManagementUrl => Issuer + "/ui/console/users/me";
}
