using System.Net;
using System.Security.Cryptography;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using MacroDeckHost.Application.Auth;
using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Infrastructure.Auth;
using Microsoft.AspNetCore.DataProtection;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Security.KeyRing;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Infrastructure.Persistence;
using MacroDeckHost.Infrastructure.Reset;
using MacroDeckHost.Infrastructure.Security.KeyRing;
using MacroDeckHost.Infrastructure.Security.KeyRing.KeyStore;
using MacroDeckHost.Tests.UnitTests.Security.KeyRing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Api;

/// <summary>
/// A host whose key ring is wrapped but unopenable must run without touching anything it cannot read.
/// The failure this guards is silent: Data Protection answers an unreadable ring by minting a
/// replacement, so a locked host that carried on normally would orphan every stored secret and look
/// healthy doing it.
/// </summary>
[NonParallelizable]
public class LockedHostGateTests
{
	private IHost _host = null!;
	private HttpClient _client = null!;
	private string _dataDir = null!;
	private string? _previousDataDir;
	private MacroDeckPaths _paths = null!;

	[OneTimeSetUp]
	public async Task OneTimeSetUp()
	{
		_dataDir = Path.Combine(Path.GetTempPath(), "macro-deck-tests", Guid.NewGuid().ToString("N"));
		_previousDataDir = Environment.GetEnvironmentVariable("MACRODECK_DATA_DIR");
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _dataDir);

		_paths = new MacroDeckPaths();
		_paths.EnsureDirectoriesExist();
		DatabaseMigrationHelper.MigrateDatabase(_paths);

		await File.WriteAllTextAsync(Path.Combine(_paths.KeysDirectory, "auth-signing.key"), "original");

		KeyRingStartupState.Set(LockedPlan(),
			new KeyRingKekHolder(),
			new FakeKekStore(),
			new KekStoreIdentity("Macro Deck Tests", "key-ring-kek"),
			false,
			Path.Combine(_dataDir, "scratch-keys"));
		Directory.CreateDirectory(KeyRingStartupState.ScratchKeysDirectory!);

		_host = await new HostBuilder()
			.ConfigureWebHost(builder =>
			{
				builder.UseTestServer();
				builder.UseStartup<Startup>();
				builder.ConfigureTestServices(services =>
				{
					services.RemoveAll<IHostedService>();
					services.AddSingleton(Log.Logger);
				});
			})
			.StartAsync();

		_client = _host.GetTestClient();
	}

	[OneTimeTearDown]
	public async Task OneTimeTearDown()
	{
		_client.Dispose();
		await _host.StopAsync();
		_host.Dispose();
		KeyRingStartupState.Set(UnlockedPlan(),
			new KeyRingKekHolder(),
			new NullKekStore("reset"),
			new KekStoreIdentity("Macro Deck", "key-ring-kek"),
			false,
			null);

		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _previousDataDir);
		if (Directory.Exists(_dataDir))
		{
			Directory.Delete(_dataDir, true);
		}
	}

	[Test]
	public async Task An_ordinary_api_call_is_refused_while_the_key_ring_is_locked()
	{
		var response = await _client.GetAsync(new Uri("/api/folders", UriKind.Relative));

		Assert.Multiple(() =>
		{
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
			Assert.That(response.Headers.Contains("X-MacroDeck-Locked"), Is.True);
		});
	}

	// The gate itself has to render, and it is reached without a session because the token signing key
	// is part of what is unreadable.
	[TestCase("/api/key-ring/status")]
	[TestCase("/api/auth/status")]
	public async Task The_endpoints_the_gate_needs_answer_without_a_session(string path)
	{
		var response = await _client.GetAsync(new Uri(path, UriKind.Relative));

		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), path);
	}

	[Test]
	public async Task The_keystore_retry_is_hidden_from_a_caller_that_is_not_the_desktop_app()
	{
		var response = await _client.PostAsync(new Uri("/api/key-ring/retry-keystore", UriKind.Relative), null);

		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
	}

	[TestCase("POST")]
	[TestCase("DELETE")]
	public async Task The_reset_is_hidden_from_a_caller_that_is_not_the_desktop_app(string method)
	{
		using var request = new HttpRequestMessage(new HttpMethod(method),
			new Uri("/api/key-ring/reset", UriKind.Relative));

		var response = await _client.SendAsync(request);

		Assert.Multiple(() =>
		{
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
			Assert.That(File.Exists(PendingResetApplier.MarkerPath(_paths)), Is.False);
		});
	}

	[Test]
	public async Task The_desktop_app_can_request_a_reset_and_cancel_it_without_losing_anything()
	{
		var requested = await SendFromDesktopApp("POST");
		var pending = await _client.GetFromJsonAsync<LockedStatus>(new Uri("/api/key-ring/status", UriKind.Relative));
		var withdrawn = await SendFromDesktopApp("DELETE");
		var after = await _client.GetFromJsonAsync<LockedStatus>(new Uri("/api/key-ring/status", UriKind.Relative));

		Assert.Multiple(() =>
		{
			Assert.That(requested, Is.EqualTo(StatusCodes.Status200OK));
			Assert.That(pending!.ResetPending, Is.True);
			Assert.That(withdrawn, Is.EqualTo(StatusCodes.Status200OK));
			Assert.That(after!.ResetPending, Is.False);
			Assert.That(File.Exists(_paths.DatabasePath), Is.True);
			Assert.That(File.ReadAllText(Path.Combine(_paths.KeysDirectory, "auth-signing.key")),
				Is.EqualTo("original"));
		});
	}

	// The bootstrapper waits on these and gives up with a blocking error dialog if the host never
	// answers. Whether they then require a session is the usual authorization question and is not the
	// gate's business - what matters is that locking does not silence them.
	[TestCase("/api/system/version")]
	[TestCase("/api/host/shutdown")]
	[TestCase("/api/localization")]
	public async Task The_bootstrappers_probes_are_not_silenced_by_the_lock(string path)
	{
		var response = await _client.GetAsync(new Uri(path, UriKind.Relative));

		Assert.That(response.StatusCode, Is.Not.EqualTo(HttpStatusCode.ServiceUnavailable), path);
	}

	[Test]
	public async Task The_identity_challenge_answers_with_the_lock_marker_and_never_creates_a_key()
	{
		var response = await _client.PostAsJsonAsync(new Uri("/api/auth/identity", UriKind.Relative),
			new { nonce = Convert.ToBase64String(new byte[32]) });

		Assert.Multiple(() =>
		{
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
			Assert.That(response.Headers.GetValues("X-MacroDeck-Locked"), Is.EqualTo(new[] { "true" }));
			Assert.That(File.Exists(Path.Combine(_paths.KeysDirectory, "host-identity.key")), Is.False);
		});
	}

	[Test]
	public async Task The_auth_status_still_tells_a_legacy_app_that_this_is_a_macro_deck_3_host()
	{
		var response = await _client.GetAsync(new Uri("/api/auth/status", UriKind.Relative));
		var body = JsonElement.Parse(await response.Content.ReadAsStringAsync());

		Assert.Multiple(() =>
		{
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(body.GetProperty("setupComplete").ValueKind, Is.AnyOf(JsonValueKind.True, JsonValueKind.False));
		});
	}

	[Test]
	public async Task The_auth_status_names_the_versions_the_companion_app_compares_while_locked()
	{
		var response = await _client.GetAsync(new Uri("/api/auth/status", UriKind.Relative));
		var body = JsonElement.Parse(await response.Content.ReadAsStringAsync());

		Assert.Multiple(() =>
		{
			Assert.That(body.GetProperty("version").GetString(), Is.EqualTo(HostVersion.Current));
			Assert.That(body.GetProperty("minimumCompanionVersion").GetString(),
				Is.EqualTo(CompanionCompatibility.MinimumCompanionVersion));
		});
	}

	[TestCase("/api/auth/identity", """{ "nonce": "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=" }""")]
	[TestCase("/api/legacy/md2-app/license-transfer",
		"""{ "platform": "app-store-legacy", "legacyKind": "appTransaction", "signedPayload": "a.b.c" }""")]
	public async Task Anonymous_app_endpoints_answer_a_locked_host_with_the_key_ring_marker(string path, string json)
	{
		var response = await _client.PostAsync(new Uri(path, UriKind.Relative),
			new StringContent(json, Encoding.UTF8, "application/json"));
		var body = JsonElement.Parse(await response.Content.ReadAsStringAsync());

		Assert.Multiple(() =>
		{
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
			Assert.That(body.GetProperty("error").GetString(), Is.EqualTo("KeyRingLocked"));
		});
	}

	[Test]
	public async Task The_status_endpoint_reports_the_lock_without_needing_a_token()
	{
		var status = await _client.GetFromJsonAsync<LockedStatus>(new Uri("/api/key-ring/status", UriKind.Relative));

		Assert.Multiple(() =>
		{
			Assert.That(status!.Locked, Is.True);
			Assert.That(status.LockReason, Is.EqualTo(nameof(KeyRingLockReason.KeystoreEntryMissing)));
		});
	}

	// The whole point of the scratch directory and DisableAutomaticKeyGeneration. Data Protection
	// answers a ring it cannot read by quietly minting a replacement, so this drives it the way the
	// running host would - asking for a protector - rather than asserting an absence nothing would have
	// disturbed. Remove either defence and the real keys directory gains a file here.
	[Test]
	public void Asking_a_locked_host_to_protect_something_never_touches_the_real_key_ring()
	{
		var provider = _host.Services.GetRequiredService<IDataProtectionProvider>();

		// CryptographicException specifically: that is the failure every existing Data Protection
		// consumer in the host already handles, so a locked host degrades the way they expect.
		Assert.Throws<CryptographicException>(() =>
			provider.CreateProtector("MacroDeck.Secrets").Protect([1, 2, 3]));

		Assert.Multiple(() =>
		{
			Assert.That(Directory.GetFiles(_paths.KeysDirectory, KeyRingFileInspector.KeyFilePattern),
				Is.Empty,
				"a locked host created a key ring file");
			Assert.That(File.ReadAllText(Path.Combine(_paths.KeysDirectory, "auth-signing.key")),
				Is.EqualTo("original"),
				"a locked host overwrote the auth signing key");
		});
	}

	// The signing key provider regenerates over its own file whenever it cannot unprotect it, which
	// during a lock would destroy the real key. A locked host must not be resolving that one at all.
	[Test]
	public void A_locked_host_uses_a_signing_key_that_never_reaches_disk()
	{
		var provider = _host.Services.GetRequiredService<ISigningKeyProvider>();

		Assert.Multiple(() =>
		{
			Assert.That(provider, Is.InstanceOf<EphemeralSigningKeyProvider>());
			Assert.That(provider.GetKey(), Has.Length.EqualTo(64));
			Assert.That(File.ReadAllText(Path.Combine(_paths.KeysDirectory, "auth-signing.key")),
				Is.EqualTo("original"));
		});
	}

	private async Task<int> SendFromDesktopApp(string method)
	{
		var context = await _host.GetTestServer()
			.SendAsync(request =>
			{
				request.Request.Method = method;
				request.Request.Path = "/api/key-ring/reset";
				request.Request.Scheme = "http";
				request.Request.Host = new HostString("localhost", TestListenerPorts.Loopback);
				request.Request.Headers[LoopbackSecret.HeaderName] = TestListenerPorts.LoopbackSecret;
				request.Connection.RemoteIpAddress = IPAddress.Loopback;
				request.Connection.LocalPort = TestListenerPorts.Loopback;
			});

		return context.Response.StatusCode;
	}

	private static KeyRingProtectionPlan LockedPlan()
	{
		return new KeyRingProtectionPlan(KeyRingProtectionMode.Locked,
			KeyRingLockReason.KeystoreEntryMissing,
			KeyRingUnprotectedReason.None,
			KeyRingBackend.MacOsKeychain,
			true,
			null,
			null,
			"deadbeef",
			false);
	}

	private static KeyRingProtectionPlan UnlockedPlan()
	{
		return new KeyRingProtectionPlan(KeyRingProtectionMode.Unprotected,
			KeyRingLockReason.None,
			KeyRingUnprotectedReason.None,
			KeyRingBackend.None,
			false,
			null,
			null,
			null,
			false);
	}

	private sealed record LockedStatus(bool Locked, string LockReason, bool ResetPending);
}
