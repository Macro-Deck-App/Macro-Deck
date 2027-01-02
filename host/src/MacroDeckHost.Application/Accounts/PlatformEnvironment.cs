using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Application.Store.Reviews;

namespace MacroDeckHost.Application.Accounts;

public sealed class PlatformEnvironment
{
	public const string BaseUrlVariable = "MACRO_DECK_PLATFORM_URL";
	public const string AccessTokenVariable = "MACRO_DECK_PLATFORM_ACCESS_TOKEN";
	public const string IssuerVariable = "MACRO_DECK_CONNECT_ISSUER";
	public const string ClientIdVariable = "MACRO_DECK_CONNECT_CLIENT_ID";

	private static readonly string[] _productionHosts =
	[
		StorePlatformOptions.DefaultBaseUrl.IdnHost, new Uri(AccountEndpoints.Production.Issuer).IdnHost
	];

	private PlatformEnvironment(
		StorePlatformOptions platform,
		AccountEndpoints account,
		string? accessToken,
		string? problem)
	{
		Platform = platform;
		Account = account;
		AccessToken = accessToken;
		Problem = problem;
	}

	public StorePlatformOptions Platform { get; }

	public AccountEndpoints Account { get; }

	public string? AccessToken { get; }

	public string? Problem { get; }

	public static PlatformEnvironment FromProcess(BuildChannel channel)
	{
		var environment = Resolve(channel, Environment.GetEnvironmentVariable);
		if (channel == BuildChannel.Development)
		{
			// Child processes inherit this environment, so the token must not stay in it.
			Environment.SetEnvironmentVariable(AccessTokenVariable, null);
		}

		return environment;
	}

	// The account session follows these addresses, so only a development build may redirect them, and only
	// all of them together: a production token must never reach another Platform.
	public static PlatformEnvironment Resolve(BuildChannel channel, Func<string, string?> read)
	{
		if (channel != BuildChannel.Development)
		{
			return Production(null);
		}

		var baseUrl = Read(read, BaseUrlVariable);
		var issuer = Read(read, IssuerVariable);
		var clientId = Read(read, ClientIdVariable);
		var accessToken = Read(read, AccessTokenVariable);

		if (baseUrl is null && issuer is null && clientId is null && accessToken is null)
		{
			return Production(null);
		}

		var platformUri = ParseAddress(baseUrl);
		var issuerUri = ParseAddress(issuer);

		var missing = Names((BaseUrlVariable, baseUrl is null),
			(IssuerVariable, issuer is null),
			(ClientIdVariable, clientId is null));
		var invalid = Names((BaseUrlVariable, baseUrl is not null && platformUri is null),
			(IssuerVariable, issuer is not null && issuerUri is null),
			(ClientIdVariable, clientId is not null && !IsPlainToken(clientId)),
			(AccessTokenVariable, accessToken is not null && !IsPlainToken(accessToken)));

		if (platformUri is null || issuerUri is null || clientId is null || missing.Length > 0 || invalid.Length > 0)
		{
			return Production(string.Join("; ",
				new[] { Describe("missing", missing), Describe("invalid", invalid) }.OfType<string>()));
		}

		return new PlatformEnvironment(StorePlatformOptions.Default with
			{
				BaseUrl = new Uri(platformUri.AbsoluteUri.TrimEnd('/') + "/")
			},
			new AccountEndpoints(issuerUri.AbsoluteUri.TrimEnd('/'), clientId),
			accessToken,
			null);
	}

	private static PlatformEnvironment Production(string? problem)
	{
		return new PlatformEnvironment(StorePlatformOptions.Default, AccountEndpoints.Production, null, problem);
	}

	private static string? Read(Func<string, string?> read, string variable)
	{
		return read(variable)?.Trim() is { Length: > 0 } value ? value : null;
	}

	private static Uri? ParseAddress(string? value)
	{
		return Uri.TryCreate(value, UriKind.Absolute, out var uri)
			&& (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)
			&& uri.UserInfo.Length == 0
			&& uri.Query.Length == 0
			&& uri.Fragment.Length == 0
			&& !_productionHosts.Contains(uri.IdnHost.TrimEnd('.'), StringComparer.OrdinalIgnoreCase)
				? uri
				: null;
	}

	private static bool IsPlainToken(string value)
	{
		return value.All(c => c is > ' ' and <= '~');
	}

	private static string[] Names(params (string Name, bool Applies)[] variables)
	{
		return variables.Where(variable => variable.Applies).Select(variable => variable.Name).ToArray();
	}

	private static string? Describe(string label, string[] names)
	{
		return names.Length == 0 ? null : $"{label}: {string.Join(", ", names)}";
	}
}
