using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Application.Configuration;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

[TestFixture]
[NonParallelizable]
public class PlatformEnvironmentTests
{
	private const string ProductionPlatform = "https://api.macro-deck.app/";
	private const string ProductionIssuer = "https://auth.macro-deck.app";
	private const string ProductionClientId = "390578325090796895";
	private const string Token = "token-value";

	[TestCase("https://platform.test", "https://auth.test", "https://platform.test/", "https://auth.test")]
	[TestCase("https://platform.test/base/", "https://auth.test/", "https://platform.test/base/", "https://auth.test")]
	[TestCase("http://127.0.0.1:5199", "http://localhost:8080", "http://127.0.0.1:5199/", "http://localhost:8080")]
	public void A_development_build_uses_complete_settings(
		string baseUrl,
		string issuer,
		string expectedBaseUrl,
		string expectedIssuer)
	{
		var environment = Resolve(BuildChannel.Development, baseUrl, issuer, " client-1 ", Token);

		Assert.Multiple(() =>
		{
			Assert.That(environment.Platform.BaseUrl.ToString(), Is.EqualTo(expectedBaseUrl));
			Assert.That(environment.Account.Issuer, Is.EqualTo(expectedIssuer));
			Assert.That(environment.Account.TokenEndpoint, Is.EqualTo(expectedIssuer + "/oauth/v2/token"));
			Assert.That(environment.Account.ClientId, Is.EqualTo("client-1"));
			Assert.That(environment.AccessToken, Is.EqualTo(Token));
			Assert.That(environment.Problem, Is.Null);
		});
	}

	[Test]
	public void The_access_token_is_optional()
	{
		var environment = Resolve(BuildChannel.Development,
			"https://platform.test",
			"https://auth.test",
			"client-1",
			null);

		Assert.Multiple(() =>
		{
			Assert.That(environment.Platform.BaseUrl.ToString(), Is.EqualTo("https://platform.test/"));
			Assert.That(environment.AccessToken, Is.Null);
			Assert.That(environment.Problem, Is.Null);
		});
	}

	[Test]
	public void A_production_build_ignores_the_settings()
	{
		var environment = Resolve(BuildChannel.Production,
			"https://platform.test",
			"https://auth.test",
			"client-1",
			Token);

		AssertProduction(environment);
		Assert.That(environment.Problem, Is.Null);
	}

	[TestCase(null)]
	[TestCase(" ")]
	public void Without_settings_production_is_used_silently(string? value)
	{
		var environment = Resolve(BuildChannel.Development, value, value, value, value);

		AssertProduction(environment);
		Assert.That(environment.Problem, Is.Null);
	}

	[TestCase("https://platform.test", null, null, null, "MACRO_DECK_CONNECT_ISSUER")]
	[TestCase(null, "https://auth.test", "client-1", Token, "MACRO_DECK_PLATFORM_URL")]
	[TestCase("https://platform.test", null, "client-1", Token, "MACRO_DECK_CONNECT_ISSUER")]
	[TestCase("https://platform.test", "https://auth.test", null, Token, "MACRO_DECK_CONNECT_CLIENT_ID")]
	[TestCase(null, null, null, Token, "MACRO_DECK_PLATFORM_URL")]
	[TestCase("http://platform.test", "https://auth.test", "client-1", Token, "MACRO_DECK_PLATFORM_URL")]
	[TestCase("https://platform.test", "http://auth.test", "client-1", Token, "MACRO_DECK_CONNECT_ISSUER")]
	[TestCase("https://platform.test", "https://user@auth.test", "client-1", Token, "MACRO_DECK_CONNECT_ISSUER")]
	[TestCase("https://platform.test", "https://auth.test?a=b", "client-1", Token, "MACRO_DECK_CONNECT_ISSUER")]
	[TestCase("https://platform.test", "auth.test", "client-1", Token, "MACRO_DECK_CONNECT_ISSUER")]
	[TestCase("https://platform.test", "https://auth.test", "client 1", Token, "MACRO_DECK_CONNECT_CLIENT_ID")]
	[TestCase("https://platform.test",
		"https://auth.test",
		"client-1",
		"token\nvalue",
		"MACRO_DECK_PLATFORM_ACCESS_TOKEN")]
	[TestCase(ProductionPlatform, "https://auth.test", "client-1", Token, "MACRO_DECK_PLATFORM_URL")]
	[TestCase("https://platform.test", ProductionIssuer, "client-1", Token, "MACRO_DECK_CONNECT_ISSUER")]
	public void Incomplete_or_invalid_settings_use_production_for_everything(
		string? baseUrl,
		string? issuer,
		string? clientId,
		string? accessToken,
		string namedVariable)
	{
		var environment = Resolve(BuildChannel.Development, baseUrl, issuer, clientId, accessToken);

		AssertProduction(environment);
		Assert.Multiple(() =>
		{
			Assert.That(environment.Problem, Does.Contain(namedVariable));
			Assert.That(environment.Problem, Does.Not.Contain("token"));
			Assert.That(environment.Problem, Does.Not.Contain(".test"));
		});
	}

	[Test]
	public void The_access_token_does_not_stay_in_the_process_environment()
	{
		var variables = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["MACRO_DECK_PLATFORM_URL"] = "https://platform.test",
			["MACRO_DECK_CONNECT_ISSUER"] = "https://auth.test",
			["MACRO_DECK_CONNECT_CLIENT_ID"] = "client-1",
			["MACRO_DECK_PLATFORM_ACCESS_TOKEN"] = Token
		};
		var previous = variables.Keys.ToDictionary(name => name, Environment.GetEnvironmentVariable);

		try
		{
			foreach (var (name, value) in variables)
			{
				Environment.SetEnvironmentVariable(name, value);
			}

			var environment = PlatformEnvironment.FromProcess(BuildChannel.Development);

			Assert.Multiple(() =>
			{
				Assert.That(environment.AccessToken, Is.EqualTo(Token));
				Assert.That(Environment.GetEnvironmentVariable("MACRO_DECK_PLATFORM_ACCESS_TOKEN"), Is.Null);
			});
		}
		finally
		{
			foreach (var (name, value) in previous)
			{
				Environment.SetEnvironmentVariable(name, value);
			}
		}
	}

	private static void AssertProduction(PlatformEnvironment environment)
	{
		Assert.Multiple(() =>
		{
			Assert.That(environment.Platform.BaseUrl.ToString(), Is.EqualTo(ProductionPlatform));
			Assert.That(environment.Account.Issuer, Is.EqualTo(ProductionIssuer));
			Assert.That(environment.Account.ClientId, Is.EqualTo(ProductionClientId));
			Assert.That(environment.AccessToken, Is.Null);
		});
	}

	private static PlatformEnvironment Resolve(
		BuildChannel channel,
		string? baseUrl,
		string? issuer,
		string? clientId,
		string? accessToken)
	{
		return PlatformEnvironment.Resolve(channel,
			name => name switch
			{
				"MACRO_DECK_PLATFORM_URL" => baseUrl,
				"MACRO_DECK_CONNECT_ISSUER" => issuer,
				"MACRO_DECK_CONNECT_CLIENT_ID" => clientId,
				"MACRO_DECK_PLATFORM_ACCESS_TOKEN" => accessToken,
				_ => null
			});
	}
}
