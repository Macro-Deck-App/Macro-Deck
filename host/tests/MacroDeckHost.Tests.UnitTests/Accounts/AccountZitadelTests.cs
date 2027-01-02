using System.Net;
using System.Net.Http.Headers;
using System.Text;
using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Infrastructure.Accounts;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

public class AccountZitadelTests
{
	private static readonly AccountEndpoints _otherIssuer = new("https://auth.test", "client-1");

	private const string ProjectId = "390578110567413087";
	private const string Picture = "https://auth.macro-deck.app/assets/v1/org-1/users/user-1/avatar";

	[TestCase("Errors.User.RefreshToken.Invalid")]
	[TestCase("Errors.OIDCSession.RefreshTokenInvalid")]
	[TestCase("Errors.User.NotActive")]
	public async Task A_dead_credential_ends_the_session(string key)
	{
		using var client = Client(new StubHandler(HttpStatusCode.BadRequest, Error("invalid_request", key)));

		await Assert.ThrowsAsync<AccountAuthRejectedException>(()
			=> client.Refresh("refresh-1", CancellationToken.None));
	}

	[TestCase(HttpStatusCode.BadRequest, "invalid_request", "Errors.Internal")]
	[TestCase(HttpStatusCode.BadRequest, "invalid_client", "client_id does not correspond")]
	[TestCase(HttpStatusCode.ServiceUnavailable, "server_error", "Errors.Internal")]
	public async Task An_outage_on_the_issuer_keeps_the_credential(HttpStatusCode status, string error, string key)
	{
		using var client = Client(new StubHandler(status, Error(error, key)));

		await Assert.ThrowsAsync<AccountAuthTransientException>(()
			=> client.Refresh("refresh-1", CancellationToken.None));
	}

	[Test]
	public async Task A_refresh_rotates_the_token_and_carries_the_profile()
	{
		var idToken = AccountJwt.Create("user-1",
			"Ada Lovelace",
			Picture,
			"ada",
			audiences: [AccountEndpoints.Production.ClientId, ProjectId],
			authorizedParty: AccountEndpoints.Production.ClientId);
		var handler = new StubHandler(HttpStatusCode.OK,
			$$"""{"access_token":"access-2","token_type":"Bearer","refresh_token":"refresh-2","expires_in":43199,"id_token":"{{idToken}}"}""");
		using var client = Client(handler);

		var tokens = await client.Refresh("refresh-1", CancellationToken.None);
		var claims = await AccountTestHarness
			.CreateVerifier(new FakeAccountIdentityClient(TimeProvider.System), TimeProvider.System)
			.Verify(tokens.IdToken, "user-1", CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(tokens.RefreshToken, Is.EqualTo("refresh-2"));
			Assert.That(claims.DisplayName, Is.EqualTo("Ada Lovelace"));
			Assert.That(claims.PictureUrl, Is.EqualTo(Picture));
			Assert.That(claims.CreatorUsername, Is.EqualTo("ada"));
			Assert.That(handler.Uris, Is.EqualTo(new[] { "https://auth.macro-deck.app/oauth/v2/token" }));
			Assert.That(handler.Bodies[0], Does.Contain("client_id=390578325090796895"));
			Assert.That(handler.Bodies[0], Does.Contain("grant_type=refresh_token"));
		});
	}

	[Test]
	public async Task A_device_authorization_is_requested_for_this_client()
	{
		var handler = new StubHandler(HttpStatusCode.OK,
			"""{"device_code":"7IpUdn4J5VPlJK9zO6xx9Q","user_code":"DKDK-LSVH","verification_uri":"https://auth.macro-deck.app/device","verification_uri_complete":"https://auth.macro-deck.app/device?user_code=DKDK-LSVH","expires_in":300,"interval":5}""");
		using var client = Client(handler);

		var authorization = await client.RequestDeviceAuthorization(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(authorization.UserCode, Is.EqualTo("DKDK-LSVH"));
			Assert.That(authorization.VerificationUriComplete,
				Is.EqualTo(new Uri("https://auth.macro-deck.app/device?user_code=DKDK-LSVH")));
			Assert.That(authorization.ExpiresIn, Is.EqualTo(TimeSpan.FromSeconds(300)));
			Assert.That(authorization.Interval, Is.EqualTo(TimeSpan.FromSeconds(5)));
			Assert.That(handler.Uris,
				Is.EqualTo(new[] { "https://auth.macro-deck.app/oauth/v2/device_authorization" }));
			Assert.That(handler.Bodies[0], Does.Contain("client_id=390578325090796895"));
			Assert.That(handler.Bodies[0], Does.Contain("scope=openid+profile+offline_access"));
		});
	}

	[Test]
	public async Task Every_sign_in_request_goes_to_the_configured_issuer_and_client()
	{
		var handler = new StubHandler(HttpStatusCode.OK,
			$$"""{"device_code":"device-1","user_code":"DKDK-LSVH","verification_uri":"https://auth.test/device","access_token":"access-2","refresh_token":"refresh-2","id_token":"{{AccountJwt.Create("user-1")}}"}""");
		using var client = Client(handler, _otherIssuer);

		await client.RequestDeviceAuthorization(CancellationToken.None);
		await client.PollDeviceToken("device-1", CancellationToken.None);
		await client.Refresh("refresh-1", CancellationToken.None);
		await client.Revoke("refresh-1", CancellationToken.None);
		await client.FetchSigningKeys(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(handler.Uris,
				Is.EqualTo(new[]
				{
					"https://auth.test/oauth/v2/device_authorization", "https://auth.test/oauth/v2/token",
					"https://auth.test/oauth/v2/token", "https://auth.test/oauth/v2/revoke",
					"https://auth.test/oauth/v2/keys"
				}));
			Assert.That(handler.Bodies.SkipLast(1), Has.All.Contains("client_id=client-1"));
		});
	}

	[TestCase(HttpStatusCode.BadRequest, "invalid_grant")]
	[TestCase(HttpStatusCode.Forbidden, "access_denied")]
	[TestCase(HttpStatusCode.ServiceUnavailable, "server_error")]
	public async Task A_failed_request_for_the_signing_keys_says_nothing_about_the_credential(
		HttpStatusCode status,
		string error)
	{
		using var client = Client(new StubHandler(status, Error(error, "Errors.User.NotActive")));

		await Assert.ThrowsAsync<AccountAuthTransientException>(() =>
			client.FetchSigningKeys(CancellationToken.None));
	}

	[Test]
	public async Task A_rate_limit_on_the_signing_keys_says_when_to_come_back()
	{
		using var client = Client(new StubHandler(HttpStatusCode.TooManyRequests, "", TimeSpan.FromMinutes(5)));

		var limit = await Assert.ThrowsAsync<AccountAuthTransientException>(() =>
			client.FetchSigningKeys(CancellationToken.None));

		Assert.Multiple(() =>
		{
			Assert.That(limit!.IsRateLimit, Is.True);
			Assert.That(limit.RetryAfter, Is.EqualTo(TimeSpan.FromMinutes(5)));
		});
	}

	[TestCase("http://localhost:8080", "http://localhost:8080/device", true)]
	[TestCase("https://auth.test", "http://localhost:8080/device", false)]
	[TestCase("http://localhost:8080", "http://auth.test/device", false)]
	public async Task An_unencrypted_verification_link_is_only_taken_from_an_issuer_on_this_machine(
		string issuer,
		string verificationUri,
		bool accepted)
	{
		var handler = new StubHandler(HttpStatusCode.OK,
			$$"""{"device_code":"device-1","user_code":"DKDK-LSVH","verification_uri":"{{verificationUri}}"}""");
		using var client = Client(handler, new AccountEndpoints(issuer, "client-1"));

		if (accepted)
		{
			var authorization = await client.RequestDeviceAuthorization(CancellationToken.None);
			Assert.That(authorization.VerificationUri, Is.EqualTo(new Uri(verificationUri)));
		}
		else
		{
			await Assert.ThrowsAsync<AccountAuthTransientException>(() =>
				client.RequestDeviceAuthorization(CancellationToken.None));
		}
	}

	private static AccountIdentityClient Client(StubHandler handler, AccountEndpoints? endpoints = null)
	{
		return new AccountIdentityClient(handler, endpoints ?? AccountEndpoints.Production);
	}

	private static string Error(string error, string description)
	{
		return $$"""{"error":"{{error}}","error_description":"{{description}}"}""";
	}

	private sealed class StubHandler : HttpMessageHandler
	{
		private readonly HttpStatusCode _status;
		private readonly string _body;
		private readonly TimeSpan? _retryAfter;

		public StubHandler(HttpStatusCode status, string body, TimeSpan? retryAfter = null)
		{
			_retryAfter = retryAfter;
			_status = status;
			_body = body;
		}

		public List<string> Uris { get; } = [];

		public List<string> Bodies { get; } = [];

		protected override async Task<HttpResponseMessage> SendAsync(
			HttpRequestMessage request,
			CancellationToken cancellationToken)
		{
			Uris.Add(request.RequestUri!.ToString());
			Bodies.Add(request.Content is null
				? string.Empty
				: await request.Content.ReadAsStringAsync(cancellationToken));

			var response = new HttpResponseMessage(_status)
				{ Content = new StringContent(_body, Encoding.UTF8, "application/json") };
			if (_retryAfter is { } retryAfter)
			{
				response.Headers.RetryAfter = new RetryConditionHeaderValue(retryAfter);
			}

			return response;
		}
	}
}
