using System.Text;
using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Infrastructure.Accounts;
using MacroDeckHost.Tests.UnitTests.Auth;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

public class AccountIdTokenVerifierTests
{
	private const string ClientId = "390578325090796895";
	private const string ProjectId = "390578110567413087";

	private ManualTimeProvider _time = null!;
	private FakeAccountIdentityClient _identity = null!;
	private AccountIdTokenVerifier _verifier = null!;

	[SetUp]
	public void SetUp()
	{
		_time = new ManualTimeProvider();
		_identity = new FakeAccountIdentityClient(_time);
		_verifier = AccountTestHarness.CreateVerifier(_identity, _time);
	}

	[Test]
	public async Task A_token_signed_by_the_issuer_for_this_client_is_accepted()
	{
		var idToken = AccountJwt.Create("user-1",
			"Ada Lovelace",
			preferredUsername: "ada",
			audiences: [ProjectId, ClientId],
			authorizedParty: ClientId);

		var claims = await Verify(idToken, "user-1");

		Assert.That(claims, Is.EqualTo(new AccountIdTokenClaims("user-1", "Ada Lovelace", null, "ada")));
	}

	[Test]
	public async Task A_changed_payload_is_refused()
	{
		await AssertRefused(AccountJwt.WithSubject(AccountJwt.Create("user-1"), "user-2"));
	}

	[Test]
	public async Task A_changed_signature_is_refused()
	{
		await AssertRefused(AccountJwt.WithTamperedSignature(AccountJwt.Create("user-1")));
	}

	[Test]
	public async Task A_token_signed_by_someone_else_under_the_issuers_key_id_is_refused()
	{
		await AssertRefused(AccountJwt.Create("user-1", key: AccountTestKey.Foreign));
	}

	[Test]
	public async Task An_unsigned_token_is_refused()
	{
		await AssertRefused(AccountJwt.Unsigned(AccountJwt.Create("user-1")));
	}

	[Test]
	public async Task A_token_signed_with_the_public_key_as_a_shared_secret_is_refused()
	{
		await AssertRefused(AccountJwt.SignedWithSharedSecret(AccountJwt.Create("user-1"),
			AccountTestKey.Issuer.PublicKeyPem));
	}

	[Test]
	public async Task A_shared_secret_in_the_key_set_is_never_used()
	{
		const string secret = "a-shared-secret-of-at-least-32-bytes";
		_identity.PublishedKeys =
			$$"""{"keys":[{"kty":"oct","use":"sig","kid":"{{AccountTestKey.Issuer.Id}}","k":"{{AccountJwt.Encode(Encoding.UTF8.GetBytes(secret))}}"}]}""";

		var idToken = AccountJwt.SignedWithSharedSecret(AccountJwt.Create("user-1"), secret);

		await Assert.ThrowsAsync<AccountAuthTransientException>(() => Verify(idToken));
	}

	[TestCase("https://accounts.macro-deck.app/")]
	[TestCase("https://auth.macro-deck.app.test")]
	[TestCase("")]
	public async Task A_token_from_another_issuer_is_refused(string issuer)
	{
		await AssertRefused(AccountJwt.Create("user-1", issuer: issuer));
	}

	[Test]
	public async Task A_token_for_another_audience_is_refused()
	{
		await AssertRefused(AccountJwt.Create("user-1", audiences: [ProjectId]));
	}

	[Test]
	public async Task A_token_issued_to_another_client_of_the_same_project_is_refused()
	{
		await AssertRefused(AccountJwt.Create("user-1",
			audiences: [ClientId, ProjectId, "other-client"],
			authorizedParty: "other-client"));
	}

	[Test]
	public async Task An_expired_token_is_refused_once_the_clock_tolerance_is_used_up()
	{
		var idToken = AccountJwt.Create("user-1", expires: _time.Now.AddHours(1));
		_time.Advance(TimeSpan.FromMinutes(61));
		await Assert.DoesNotThrowAsync(() => Verify(idToken));

		_time.Advance(TimeSpan.FromMinutes(2));

		await AssertRefused(idToken);
	}

	[Test]
	public async Task A_token_without_an_expiry_is_refused()
	{
		await AssertRefused(AccountJwt.Create("user-1", neverExpires: true));
	}

	[Test]
	public async Task A_token_that_is_not_valid_yet_is_refused()
	{
		await AssertRefused(AccountJwt.Create("user-1", notBefore: _time.Now.AddMinutes(10)));
	}

	[Test]
	public async Task A_token_of_another_account_is_refused_for_an_existing_session()
	{
		await Assert.ThrowsAsync<AccountIdTokenRefusedException>(() => Verify(AccountJwt.Create("user-2"), "user-1"));
	}

	[TestCase("")]
	[TestCase("not a token")]
	[TestCase("a.b.c")]
	public async Task An_unreadable_token_is_refused(string idToken)
	{
		await AssertRefused(idToken);
	}

	[Test]
	public async Task The_keys_are_read_once_for_many_tokens()
	{
		await Verify(AccountJwt.Create("user-1"));
		_time.Advance(TimeSpan.FromHours(12));
		await Verify(AccountJwt.Create("user-2"));

		Assert.That(_identity.KeyFetchCount, Is.EqualTo(1));
	}

	[Test]
	public async Task A_key_the_issuer_rolled_over_to_is_picked_up()
	{
		await Verify(AccountJwt.Create("user-1"));
		_time.Advance(TimeSpan.FromHours(1));
		_identity.PublishedKeys = AccountTestKey.Jwks(AccountTestKey.Issuer, AccountTestKey.NextIssuer);

		await Verify(AccountJwt.Create("user-1", key: AccountTestKey.NextIssuer));
		await Verify(AccountJwt.Create("user-1"));

		Assert.That(_identity.KeyFetchCount, Is.EqualTo(2));
	}

	[Test]
	public async Task Tokens_with_invented_key_ids_do_not_make_the_host_hammer_the_issuer()
	{
		await Verify(AccountJwt.Create("user-1"));
		_time.Advance(TimeSpan.FromHours(1));

		for (var i = 0; i < 50; i++)
		{
			await AssertRefused(AccountJwt.Create("user-1", keyId: $"invented-{i}"));
			_time.Advance(TimeSpan.FromSeconds(1));
		}

		Assert.That(_identity.KeyFetchCount, Is.EqualTo(2));
	}

	[Test]
	public async Task A_rollover_during_an_outage_is_picked_up_as_soon_as_the_keys_can_be_read()
	{
		await Verify(AccountJwt.Create("user-1"));
		_time.Advance(TimeSpan.FromHours(1));
		_identity.KeysFailure = new AccountAuthTransientException("unreachable");
		var idToken = AccountJwt.Create("user-1", key: AccountTestKey.NextIssuer);
		await Assert.ThrowsAsync<AccountAuthTransientException>(() => Verify(idToken));

		_identity.KeysFailure = null;
		_identity.PublishedKeys = AccountTestKey.Jwks(AccountTestKey.NextIssuer);

		await Assert.DoesNotThrowAsync(() => Verify(idToken));
	}

	[Test]
	public async Task A_key_the_issuer_withdrew_stops_being_accepted()
	{
		await Verify(AccountJwt.Create("user-1"));
		_identity.PublishedKeys = AccountTestKey.Jwks(AccountTestKey.NextIssuer);
		_time.Advance(TimeSpan.FromHours(25));

		await AssertRefused(AccountJwt.Create("user-1"));
	}

	[TestCase(null)]
	[TestCase("<html></html>")]
	[TestCase("""{"keys":[]}""")]
	public async Task Known_keys_survive_an_answer_without_usable_keys(string? answer)
	{
		await Verify(AccountJwt.Create("user-1"));
		_time.Advance(TimeSpan.FromHours(25));
		Publish(answer);

		await Assert.DoesNotThrowAsync(() => Verify(AccountJwt.Create("user-1")));
	}

	[TestCase(null)]
	[TestCase("<html></html>")]
	[TestCase("""{"keys":[]}""")]
	public async Task Without_known_keys_an_unusable_answer_is_an_outage(string? answer)
	{
		Publish(answer);

		await Assert.ThrowsAsync<AccountAuthTransientException>(() => _verifier.EnsureKeys(CancellationToken.None));
	}

	[Test]
	public async Task A_key_published_for_encryption_does_not_verify_a_signature()
	{
		_identity.PublishedKeys = AccountTestKey.EncryptionJwks(AccountTestKey.Issuer);

		await Assert.ThrowsAsync<AccountAuthTransientException>(() => Verify(AccountJwt.Create("user-1")));
	}

	[TestCase("https://auth.test", "https://auth.test", true)]
	[TestCase("https://auth.test", "https://auth.test/", true)]
	[TestCase("https://auth.test", "https://auth.macro-deck.app", false)]
	public async Task A_configured_issuer_is_the_only_one_accepted(string configured, string issuer, bool accepted)
	{
		var verifier = new AccountIdTokenVerifier(new AccountSigningKeys(_identity, _time, Log.Logger),
			new AccountEndpoints(configured, "client-1"),
			_time);
		var idToken = AccountJwt.Create("user-1", issuer: issuer, audiences: ["client-1"]);

		if (accepted)
		{
			await Assert.DoesNotThrowAsync(() => verifier.Verify(idToken, null, CancellationToken.None));
		}
		else
		{
			await Assert.ThrowsAsync<AccountIdTokenRefusedException>(() =>
				verifier.Verify(idToken, null, CancellationToken.None));
		}
	}

	private void Publish(string? answer)
	{
		if (answer is null)
		{
			_identity.KeysFailure = new AccountAuthTransientException("unreachable");
		}
		else
		{
			_identity.PublishedKeys = answer;
		}
	}

	private Task<AccountIdTokenClaims> Verify(string idToken, string? expectedSubject = null)
	{
		return _verifier.Verify(idToken, expectedSubject, CancellationToken.None);
	}

	private async Task AssertRefused(string idToken)
	{
		await Assert.ThrowsAsync<AccountIdTokenRefusedException>(() => Verify(idToken));
	}
}
