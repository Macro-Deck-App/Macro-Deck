using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using MacroDeckHost.Application.Auth;
using MacroDeckHost.Application.Logging;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Infrastructure.Persistence;
using MacroDeckHost.Ui;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Auth;

[NonParallelizable]
public class AuthPolicyMatrixTests
{
	private static readonly string[] _unsubscribeLabelArguments = ["widget-1", "default"];
	private IHost _host = null!;
	private HttpClient _client = null!;
	private string _dataDir = null!;
	private string? _previousDataDir;
	private string _clientToken = null!;
	private string _adminToken = null!;

	[OneTimeSetUp]
	public async Task OneTimeSetUp()
	{
		_dataDir = Path.Combine(Path.GetTempPath(), "macro-deck-tests", Guid.NewGuid().ToString("N"));
		_previousDataDir = Environment.GetEnvironmentVariable("MACRODECK_DATA_DIR");
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _dataDir);

		var paths = new MacroDeckPaths();
		DatabaseMigrationHelper.MigrateDatabase(paths);

		_host = await new HostBuilder()
			.ConfigureWebHost(builder =>
			{
				builder.UseTestServer();
				builder.UseStartup<Startup>();
				builder.ConfigureTestServices(services =>
				{
					services.RemoveAll<IHostedService>();
					services.AddSingleton(Log.Logger);
					services.AddSingleton<ILogLevelState>(new LogLevelState(LogEntryLevel.Information));
					services.AddSingleton<IStartupFilter, FakeConnectionStartupFilter>();
					services.RemoveAll<StartupReadiness>();
					services.AddSingleton(CompletedStartupReadiness());
				});
			})
			.StartAsync();

		_client = _host.GetTestClient();

		var setup = await SendJson(HttpMethod.Post,
			"/api/auth/setup",
			new { username = "admin", password = "password123" },
			loopback: true);
		Assert.That(setup.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

		_clientToken = await LoginAndGetToken("client");
		_adminToken = await LoginAndGetToken("admin");
	}

	[OneTimeTearDown]
	public async Task OneTimeTearDown()
	{
		_client.Dispose();
		await _host.StopAsync();
		_host.Dispose();
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _previousDataDir);
		if (Directory.Exists(_dataDir))
		{
			Directory.Delete(_dataDir, true);
		}
	}

	[Test]
	public async Task Anonymous_requests_are_rejected_on_protected_routes()
	{
		var folders = await Send(HttpMethod.Get, "/api/folders");
		var filesystem = await SendJson(HttpMethod.Post, "/api/filesystem/list", new { path = "" });
		var iconImage = await Send(HttpMethod.Get, $"/api/icons/{Guid.NewGuid()}/image");
		var devices = await Send(HttpMethod.Get, "/api/devices");
		var focusRules = await Send(HttpMethod.Get, "/api/folders/focus-rules");
		var applicationFocus = await Send(HttpMethod.Get, "/api/system/application-focus");
		var runningApplications = await Send(HttpMethod.Get, "/api/system/running-applications");
		var setStartupProfile = await SendJson(HttpMethod.Patch,
			$"/api/devices/{Guid.NewGuid()}/startup-profile",
			new { profileId = (string?)null });
		var openProfileOnDevice = await SendJson(HttpMethod.Post,
			$"/api/devices/{Guid.NewGuid()}/open-profile",
			new { profileId = "p1" });
		var logging = await Send(HttpMethod.Get, "/api/settings/logging");
		var pluginTokens = await Send(HttpMethod.Get, "/api/plugin-tokens");
		var pluginSessions = await Send(HttpMethod.Get, "/api/plugin-sessions");
		var localization = await Send(HttpMethod.Get, "/api/localization");
		var thirdPartyNotices = await Send(HttpMethod.Get, "/api/system/third-party-notices");

		Assert.Multiple(() =>
		{
			Assert.That(folders.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(filesystem.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(iconImage.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(devices.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(focusRules.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(applicationFocus.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(runningApplications.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(setStartupProfile.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(openProfileOnDevice.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(logging.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(pluginTokens.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(pluginSessions.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(localization.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(thirdPartyNotices.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
		});
	}

	[Test]
	public async Task The_video_stream_relay_is_anonymous_and_only_serves_a_token_the_host_issued()
	{
		var unknown = await Send(HttpMethod.Get,
			"/api/video-streams/relay/" + new string('A', 43) + "/live/index.m3u8");
		var malformed = await Send(HttpMethod.Get, "/api/video-streams/relay/not-a-token/live/index.m3u8");
		var asAdmin = await Send(HttpMethod.Get,
			"/api/video-streams/relay/" + new string('A', 43) + "/live/index.m3u8",
			_adminToken);

		Assert.Multiple(() =>
		{
			Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
			Assert.That(malformed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
			Assert.That(asAdmin.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
		});
	}

	[Test]
	public async Task Third_party_notices_text_is_public_and_the_structured_view_is_admin_only()
	{
		var anonymousText = await Send(HttpMethod.Get, "/api/system/third-party-notices.txt");
		var clientDocument = await Send(HttpMethod.Get, "/api/system/third-party-notices", _clientToken);
		var adminDocument = await Send(HttpMethod.Get, "/api/system/third-party-notices", _adminToken);
		var body = JsonElement.Parse(await adminDocument.Content.ReadAsStringAsync());
		var text = await anonymousText.Content.ReadAsStringAsync();

		Assert.Multiple(() =>
		{
			Assert.That(anonymousText.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(anonymousText.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/plain"));
			Assert.That(anonymousText.Headers.CacheControl?.Public, Is.True);
			Assert.That(text, Does.StartWith("THIRD-PARTY SOFTWARE NOTICES AND INFORMATION"));
			Assert.That(clientDocument.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(adminDocument.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(body.GetProperty("components").GetArrayLength(), Is.GreaterThan(0));
			Assert.That(body.GetProperty("texts").GetArrayLength(), Is.GreaterThan(0));
		});
	}

	[Test]
	public async Task Status_is_anonymous_and_reports_loopback_as_authenticated_admin()
	{
		var publicStatus = await ReadJson(await Send(HttpMethod.Get, "/api/auth/status"));
		var loopbackStatus = await ReadJson(await Send(HttpMethod.Get, "/api/auth/status", loopback: true));

		Assert.Multiple(() =>
		{
			Assert.That(publicStatus.GetProperty("setupComplete").GetBoolean(), Is.True);
			Assert.That(publicStatus.GetProperty("authenticated").GetBoolean(), Is.False);
			Assert.That(publicStatus.GetProperty("version").GetString(), Is.EqualTo(HostVersion.Current));
			Assert.That(publicStatus.GetProperty("minimumCompanionVersion").GetString(),
				Is.EqualTo(CompanionCompatibility.MinimumCompanionVersion));
			Assert.That(loopbackStatus.GetProperty("authenticated").GetBoolean(), Is.True);
			Assert.That(loopbackStatus.GetProperty("trusted").GetBoolean(), Is.True);
			Assert.That(loopbackStatus.GetProperty("scope").GetString(), Is.EqualTo("admin"));
		});
	}

	[Test]
	public async Task The_identity_challenge_is_anonymous()
	{
		var challenge = await SendJson(HttpMethod.Post,
			"/api/auth/identity",
			new { nonce = Convert.ToBase64String(new byte[32]) });

		Assert.That(challenge.StatusCode,
			Is.Not.EqualTo(HttpStatusCode.Unauthorized).And.Not.EqualTo(HttpStatusCode.Forbidden));
	}

	[Test]
	public async Task Setup_is_forbidden_on_the_public_port_and_conflicts_once_complete()
	{
		var publicSetup = await SendJson(HttpMethod.Post,
			"/api/auth/setup",
			new { username = "attacker", password = "password123" });
		var secondSetup = await SendJson(HttpMethod.Post,
			"/api/auth/setup",
			new { username = "second", password = "password123" },
			loopback: true);

		Assert.Multiple(() =>
		{
			Assert.That(publicSetup.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(secondSetup.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
		});
	}

	[Test]
	public async Task Password_reset_is_refused_off_the_loopback_listener_even_with_an_admin_token()
	{
		var anonymous = await SendJson(HttpMethod.Post, "/api/auth/reset-password", new { newPassword = "short" });
		var remote = await SendJson(HttpMethod.Post,
			"/api/auth/reset-password",
			new { newPassword = "short" },
			_adminToken);
		var loopback = await SendJson(HttpMethod.Post,
			"/api/auth/reset-password",
			new { newPassword = "short" },
			loopback: true);

		Assert.Multiple(() =>
		{
			Assert.That(anonymous.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(remote.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(loopback.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
		});
	}

	[Test]
	public async Task A_foreign_page_cannot_drive_a_password_reset_across_origins()
	{
		using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/auth/reset-password");
		preflight.Headers.Add(FakeConnectionStartupFilter.ShapeHeader, nameof(FakeConnectionShape.Loopback));
		preflight.Headers.Add("Origin", "https://attacker.example");
		preflight.Headers.Add("Access-Control-Request-Method", "POST");
		preflight.Headers.Add("Access-Control-Request-Headers", "content-type");
		var preflightResponse = await _client.SendAsync(preflight);

		using var simple = new HttpRequestMessage(HttpMethod.Post, "/api/auth/reset-password")
		{
			Content = new StringContent("{\"newPassword\":\"newpassword1\"}",
				global::System.Text.Encoding.UTF8,
				"text/plain")
		};
		simple.Headers.Add(FakeConnectionStartupFilter.ShapeHeader, nameof(FakeConnectionShape.Loopback));
		simple.Headers.Add("Origin", "https://attacker.example");
		var simpleResponse = await _client.SendAsync(simple);

		var login = await SendJson(HttpMethod.Post,
			"/api/auth/login",
			new { username = "admin", password = "password123", scope = "client" });

		Assert.Multiple(() =>
		{
			Assert.That(preflightResponse.Headers.Contains("Access-Control-Allow-Origin"), Is.False);
			Assert.That(simpleResponse.StatusCode, Is.Not.EqualTo(HttpStatusCode.NoContent));
			Assert.That(simpleResponse.Headers.Contains("Access-Control-Allow-Origin"), Is.False);
			Assert.That(login.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		});
	}

	[Test]
	public async Task A_page_open_in_the_users_browser_gets_no_loopback_trust()
	{
		var crossSite = await SendFromBrowser(HttpMethod.Get,
			"/api/auth/pairing-code",
			"https://attacker.example",
			"cross-site");
		var sameSite = await SendFromBrowser(HttpMethod.Post,
			"/api/auth/device-enrollment",
			"http://localhost:3000",
			"same-site");
		var foreignOriginOnly = await SendFromBrowser(HttpMethod.Get, "/api/folders", "https://attacker.example", null);
		var foreignSetup
			= await SendFromBrowser(HttpMethod.Post, "/api/auth/setup", "https://attacker.example", "cross-site");
		var desktopUi
			= await SendFromBrowser(HttpMethod.Get, "/api/auth/pairing-code", "http://localhost", "same-origin");
		var devProxy = await SendFromBrowser(HttpMethod.Get,
			"/api/auth/pairing-code",
			"http://localhost:4200",
			"same-origin");

		Assert.Multiple(() =>
		{
			Assert.That(crossSite.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(sameSite.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(foreignOriginOnly.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(foreignSetup.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(desktopUi.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(devProxy.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		});
	}

	[Test]
	public async Task The_loopback_listener_grants_no_cross_origin_access()
	{
		using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/folders");
		preflight.Headers.Add(FakeConnectionStartupFilter.ShapeHeader, nameof(FakeConnectionShape.Loopback));
		preflight.Headers.Add("Origin", "https://attacker.example");
		preflight.Headers.Add("Access-Control-Request-Method", "GET");
		var preflightResponse = await _client.SendAsync(preflight);
		var read = await SendFromBrowser(HttpMethod.Get, "/api/folders", "https://attacker.example", "cross-site");

		Assert.Multiple(() =>
		{
			Assert.That(preflightResponse.Headers.Contains("Access-Control-Allow-Origin"), Is.False);
			Assert.That(read.Headers.Contains("Access-Control-Allow-Origin"), Is.False);
		});
	}

	private async Task<HttpResponseMessage> SendFromBrowser(
		HttpMethod method,
		string path,
		string origin,
		string? secFetchSite)
	{
		using var request = new HttpRequestMessage(method, path);
		if (method == HttpMethod.Post)
		{
			request.Content = JsonContent.Create(new { username = "attacker", password = "password123" });
		}

		request.Headers.Add(FakeConnectionStartupFilter.ShapeHeader, nameof(FakeConnectionShape.Loopback));
		request.Headers.Add("Origin", origin);
		if (secFetchSite is not null)
		{
			request.Headers.Add("Sec-Fetch-Site", secFetchSite);
		}

		return await _client.SendAsync(request);
	}

	[Test]
	public async Task Device_provisioning_is_refused_off_the_loopback_listener_even_with_an_admin_token()
	{
		// Issue #727. These actions drive a device physically attached to this machine and write to its
		// filesystem, so the gate is the transport, not the scope: an admin token issued to a remote
		// client is still refused. Same reasoning as first-run setup (ADR 0003).
		var list = await Send(HttpMethod.Get, "/api/client-targets", _adminToken);
		var start = await SendJson(HttpMethod.Post,
			"/api/client-targets/carthing/provisioning/start",
			new { },
			_adminToken);
		var advance = await SendJson(HttpMethod.Post,
			"/api/client-targets/carthing/provisioning/advance",
			new { stepId = "detect", input = new Dictionary<string, string>() },
			_adminToken);
		var loopbackList = await Send(HttpMethod.Get, "/api/client-targets", loopback: true);

		Assert.Multiple(() =>
		{
			Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(start.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(advance.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(loopbackList.StatusCode,
				Is.EqualTo(HttpStatusCode.OK),
				"the desktop app is the one caller that may do this");
		});
	}

	[Test]
	public async Task Minting_a_device_enrollment_is_refused_off_the_loopback_listener()
	{
		// Whoever asks for one is handing a device a session. That has to be someone sitting at this
		// machine, not a caller on the network - so an admin token is not enough either.
		var remote = await SendJson(HttpMethod.Post, "/api/auth/device-enrollment", new { }, _adminToken);
		var loopback = await SendJson(HttpMethod.Post, "/api/auth/device-enrollment", new { }, loopback: true);

		Assert.Multiple(() =>
		{
			Assert.That(remote.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(loopback.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		});
	}

	[Test]
	public async Task An_enrollment_credential_is_spent_by_its_first_use()
	{
		var minted = await SendJson(HttpMethod.Post, "/api/auth/device-enrollment", new { }, loopback: true);
		var token = (await ReadJson(minted)).GetProperty("token").GetString();

		var first = await SendJson(HttpMethod.Post, "/api/auth/device-enrollment/redeem", new { token });
		var replay = await SendJson(HttpMethod.Post, "/api/auth/device-enrollment/redeem", new { token });

		Assert.Multiple(() =>
		{
			Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(replay.StatusCode,
				Is.Not.EqualTo(HttpStatusCode.OK),
				"a credential that survived its first use could be replayed out of the file it sits in");
		});
	}

	[Test]
	public async Task Pairing_codes_are_only_handed_out_on_the_loopback_listener()
	{
		var remoteRead = await Send(HttpMethod.Get, "/api/auth/pairing-code", _adminToken);
		var remoteRotate = await SendJson(HttpMethod.Post, "/api/auth/pairing-code", new { }, _adminToken);
		var loopback = await SendJson(HttpMethod.Post, "/api/auth/pairing-code", new { }, loopback: true);

		Assert.Multiple(() =>
		{
			Assert.That(remoteRead.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(remoteRotate.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(loopback.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		});
	}

	[Test]
	public async Task A_pairing_code_redeems_like_an_enrollment_once_and_is_then_refused()
	{
		var minted = await SendJson(HttpMethod.Post, "/api/auth/pairing-code", new { }, loopback: true);
		var token = (await ReadJson(minted)).GetProperty("code").GetString();

		var first = await SendJson(HttpMethod.Post, "/api/auth/device-enrollment/redeem", new { token });
		var replay = await SendJson(HttpMethod.Post, "/api/auth/device-enrollment/redeem", new { token });
		var scope = (await ReadJson(first)).GetProperty("scope").GetString();

		Assert.Multiple(() =>
		{
			Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(scope, Is.EqualTo("client"));
			Assert.That(first.Headers.TryGetValues("Set-Cookie", out var cookies)
				&& cookies.Any(cookie => cookie.StartsWith(AuthDefaults.RefreshCookie, StringComparison.Ordinal)),
				Is.True);
			Assert.That(replay.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
		});
	}

	[Test]
	public async Task An_enrolled_device_gets_client_scope_and_never_admin()
	{
		var minted = await SendJson(HttpMethod.Post, "/api/auth/device-enrollment", new { }, loopback: true);
		var token = (await ReadJson(minted)).GetProperty("token").GetString();

		var redeemed = await SendJson(HttpMethod.Post, "/api/auth/device-enrollment/redeem", new { token });
		var session = await ReadJson(redeemed);
		var accessToken = session.GetProperty("accessToken").GetString();

		var deckRead = await Send(HttpMethod.Get, "/api/folders", accessToken);
		var adminRead = await SendJson(HttpMethod.Post, "/api/filesystem/list", new { path = "" }, accessToken);

		Assert.Multiple(() =>
		{
			Assert.That(session.GetProperty("scope").GetString(), Is.EqualTo("client"));
			Assert.That(deckRead.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(adminRead.StatusCode,
				Is.EqualTo(HttpStatusCode.Forbidden),
				"enrollment exists to run a deck, never to hand a device the admin surface");
		});
	}

	[Test]
	public async Task Client_scope_can_read_the_lock_screen_setting_but_not_change_it()
	{
		var get = await Send(HttpMethod.Get, "/api/settings/lock-screen", _clientToken);
		var put = await SendJson(HttpMethod.Put, "/api/settings/lock-screen", new { enabled = true }, _clientToken);

		Assert.Multiple(() =>
		{
			Assert.That(get.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(put.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
		});
	}

	[Test]
	public async Task Admin_scope_can_update_the_lock_screen_setting_and_a_later_read_reflects_it()
	{
		var put = await SendJson(HttpMethod.Put, "/api/settings/lock-screen", new { enabled = true }, _adminToken);
		var get = await ReadJson(await Send(HttpMethod.Get, "/api/settings/lock-screen", _adminToken));

		Assert.Multiple(() =>
		{
			Assert.That(put.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(get.GetProperty("enabled").GetBoolean(), Is.True);
		});

		// Leave the setting as found for other tests in this fixture.
		await SendJson(HttpMethod.Put, "/api/settings/lock-screen", new { enabled = false }, _adminToken);
	}

	[Test]
	public async Task The_companion_license_status_is_admin_only_and_no_route_issues_a_test_license()
	{
		var clientStatus = await Send(HttpMethod.Get, "/api/settings/license", _clientToken);
		var adminStatus = await Send(HttpMethod.Get, "/api/settings/license", _adminToken);
		var adminIssue = await SendJson(HttpMethod.Post, "/api/settings/license/test", new { }, _adminToken);
		var afterIssue = await Send(HttpMethod.Get, "/api/settings/license", _adminToken);
		using var status = JsonDocument.Parse(await afterIssue.Content.ReadAsStringAsync());

		Assert.Multiple(() =>
		{
			Assert.That(clientStatus.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(adminStatus.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(adminIssue.Content.Headers.ContentType?.MediaType, Is.Not.EqualTo("application/json"));
			Assert.That(status.RootElement.GetProperty("licensed").GetBoolean(), Is.False);
		});
	}

	[Test]
	public async Task Redeeming_a_promo_code_is_admin_only_and_answers_with_a_status()
	{
		var client = await SendJson(HttpMethod.Post,
			"/api/settings/license/promo-code",
			new { code = "ABCD" },
			_clientToken);
		var blank = await SendJson(HttpMethod.Post,
			"/api/settings/license/promo-code",
			new { code = " " },
			_adminToken);
		var signedOut = await SendJson(HttpMethod.Post,
			"/api/settings/license/promo-code",
			new { code = "ABCD" },
			_adminToken);
		using var blankBody = JsonDocument.Parse(await blank.Content.ReadAsStringAsync());
		using var signedOutBody = JsonDocument.Parse(await signedOut.Content.ReadAsStringAsync());

		Assert.Multiple(() =>
		{
			Assert.That(client.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(blank.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(blankBody.RootElement.GetProperty("status").GetString(), Is.EqualTo("invalid"));
			Assert.That(signedOutBody.RootElement.GetProperty("status").GetString(), Is.EqualTo("signedOut"));
			Assert.That(signedOutBody.RootElement.GetProperty("retryAfterSeconds").ValueKind,
				Is.EqualTo(JsonValueKind.Null));
		});
	}

	[Test]
	public async Task The_companion_app_routes_are_admin_only()
	{
		var clientResponses = new[]
		{
			await Send(HttpMethod.Get, "/api/settings/companion-app", _clientToken),
			await Send(HttpMethod.Get, "/api/settings/companion-app/apk", _clientToken),
			await SendJson(HttpMethod.Put, "/api/settings/companion-app", new { autoUpdate = true }, _clientToken),
			await SendJson(HttpMethod.Post, "/api/settings/companion-app/check", new { }, _clientToken),
			await SendJson(HttpMethod.Post,
				"/api/settings/companion-app/install",
				new { serial = "R58M12ABCDE" },
				_clientToken)
		};
		var adminStatus = await Send(HttpMethod.Get, "/api/settings/companion-app", _adminToken);

		Assert.Multiple(() =>
		{
			Assert.That(clientResponses.Select(response => response.StatusCode),
				Is.All.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(adminStatus.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		});
	}

	[Test]
	public async Task Store_ratings_the_signed_in_accounts_review_and_reports_are_admin_only()
	{
		const string review = "/api/store/catalog/Plugin/com.acme.hue/reviews/me";
		var responses = new[]
		{
			await Send(HttpMethod.Get, "/api/store/ratings?ids=com.acme.hue", _clientToken),
			await Send(HttpMethod.Get, "/api/store/installs?ids=com.acme.hue", _clientToken),
			await Send(HttpMethod.Get, "/api/store/quality-scores?ids=com.acme.hue", _clientToken),
			await Send(HttpMethod.Get, "/api/store/catalog/Plugin/com.acme.hue/reviews", _clientToken),
			await Send(HttpMethod.Get, "/api/store/catalog/Plugin/com.acme.hue/issues", _clientToken),
			await Send(HttpMethod.Get, review, _clientToken),
			await SendJson(HttpMethod.Put, review, new { rating = 5 }, _clientToken),
			await Send(HttpMethod.Delete, review, _clientToken),
			await SendJson(HttpMethod.Post,
				"/api/store/catalog/Plugin/com.acme.hue/report",
				new { category = "Spam" },
				_clientToken),
			await SendJson(HttpMethod.Post,
				$"/api/store/catalog/Plugin/com.acme.hue/reviews/{Guid.NewGuid():D}/report",
				new { category = "Spam" },
				_clientToken),
			await Send(HttpMethod.Get, "/api/store/review-avatars?src=x", _clientToken),
			await Send(HttpMethod.Get, "/api/store/creator-guidelines", _clientToken),
			await Send(HttpMethod.Get, "/api/store/rating-prompt", _clientToken),
			await SendJson(HttpMethod.Post,
				"/api/store/rating-prompt/shown",
				new { kind = "Plugin", id = "com.acme.hue" },
				_clientToken)
		};

		Assert.That(responses.Select(response => response.StatusCode), Is.All.EqualTo(HttpStatusCode.Forbidden));
	}

	[Test]
	public async Task The_github_star_prompt_is_admin_only()
	{
		var responses = new[]
		{
			await Send(HttpMethod.Get, "/api/github-star-prompt", _clientToken),
			await Send(HttpMethod.Post, "/api/github-star-prompt/shown", _clientToken)
		};

		Assert.That(responses.Select(response => response.StatusCode), Is.All.EqualTo(HttpStatusCode.Forbidden));
	}

	[Test]
	public async Task Store_tests_and_installing_a_test_build_are_admin_only()
	{
		var responses = new[]
		{
			await Send(HttpMethod.Get, "/api/store/tests", _clientToken),
			await SendJson(HttpMethod.Post,
				"/api/store/tests/install",
				new { packageId = "com.acme.hue", buildId = Guid.NewGuid(), consent = true },
				_clientToken)
		};

		Assert.That(responses.Select(response => response.StatusCode), Is.All.EqualTo(HttpStatusCode.Forbidden));
	}

	[Test]
	public async Task Variable_sharing_routes_are_admin_only()
	{
		var variableId = Guid.NewGuid();
		var refused = new[]
		{
			await Send(HttpMethod.Get, "/api/shared-variables", _clientToken),
			await SendJson(HttpMethod.Put, "/api/shared-variables/deaths/value", new { value = "1" }, _clientToken),
			await SendJson(HttpMethod.Patch, $"/api/variables/{variableId}/shared", new { shared = true }, _clientToken)
		};
		var anonymous = new[]
		{
			await Send(HttpMethod.Get, "/api/shared-variables", null),
			await SendJson(HttpMethod.Put, "/api/shared-variables/deaths/value", new { value = "1" }, null),
			await SendJson(HttpMethod.Patch, $"/api/variables/{variableId}/shared", new { shared = true }, null)
		};
		var adminList = await Send(HttpMethod.Get, "/api/shared-variables", _adminToken);

		Assert.Multiple(() =>
		{
			Assert.That(refused.Select(response => response.StatusCode), Is.All.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(anonymous.Select(response => response.StatusCode),
				Is.All.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(adminList.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(adminList.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/json"));
		});
	}

	[Test]
	public async Task Variable_references_are_admin_only_and_report_an_unknown_variable()
	{
		var path = $"/api/variables/{Guid.NewGuid()}/references";
		var client = await Send(HttpMethod.Get, path, _clientToken);
		var anonymous = await Send(HttpMethod.Get, path, null);
		var admin = await Send(HttpMethod.Get, path, _adminToken);
		var body = JsonElement.Parse(await admin.Content.ReadAsStringAsync());

		Assert.Multiple(() =>
		{
			Assert.That(client.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(anonymous.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(admin.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(body.GetProperty("success").GetBoolean(), Is.False);
			Assert.That(body.GetProperty("error").GetProperty("code").GetString(), Is.EqualTo("NotFound"));
		});
	}

	[Test]
	public async Task Variable_usage_counts_are_admin_only()
	{
		const string path = "/api/variables/reference-counts";
		var client = await Send(HttpMethod.Get, path, _clientToken);
		var anonymous = await Send(HttpMethod.Get, path, null);
		var admin = await Send(HttpMethod.Get, path, _adminToken);
		var body = JsonElement.Parse(await admin.Content.ReadAsStringAsync());

		Assert.Multiple(() =>
		{
			Assert.That(client.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(anonymous.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(admin.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(body.GetProperty("success").GetBoolean(), Is.True);
			Assert.That(body.GetProperty("counts").ValueKind, Is.EqualTo(JsonValueKind.Object));
		});
	}

	[Test]
	public async Task The_colour_palette_is_admin_only()
	{
		var get = await Send(HttpMethod.Get, "/api/settings/color-palette", _clientToken);
		var set = await SendJson(HttpMethod.Put,
			"/api/settings/color-palette",
			new { color = "#3ff4ee", present = true },
			_clientToken);
		var restore = await SendJson(HttpMethod.Post,
			"/api/settings/color-palette/restore-defaults",
			new { },
			_clientToken);
		var adminGet = await Send(HttpMethod.Get, "/api/settings/color-palette", _adminToken);

		Assert.Multiple(() =>
		{
			Assert.That(get.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(set.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(restore.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(adminGet.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		});
	}

	[Test]
	public async Task Themes_are_managed_by_admins_only()
	{
		var list = await Send(HttpMethod.Get, "/api/themes", _clientToken);
		var import = await SendJson(HttpMethod.Post, "/api/themes/import", new { }, _clientToken);
		var delete = await Send(HttpMethod.Delete, "/api/themes/mine", _clientToken);
		var tokens = await Send(HttpMethod.Get, "/api/theme-tokens", _clientToken);
		var read = await Send(HttpMethod.Get, "/api/themes/macro-deck-2", _clientToken);
		var preview = await SendJson(HttpMethod.Post, "/api/themes/preview", new { }, _clientToken);
		var save = await SendJson(HttpMethod.Put, "/api/themes/mine", new { }, _clientToken);
		var export = await Send(HttpMethod.Get, "/api/themes/mine/export", _clientToken);
		var importPath = await SendJson(HttpMethod.Post, "/api/themes/import-from-path", new { }, _clientToken);
		var upload = await SendJson(HttpMethod.Post, "/api/theme-assets?kind=icon", new { }, _clientToken);
		var picture = await Send(HttpMethod.Get, "/api/theme-assets/none.png", _clientToken);
		var anonymousPicture = await Send(HttpMethod.Get, "/api/theme-assets/none.png", null);
		var adminRead = await Send(HttpMethod.Get, "/api/themes/macro-deck-2", _adminToken);
		var adminTokens = await Send(HttpMethod.Get, "/api/theme-tokens", _adminToken);
		var adminList = await Send(HttpMethod.Get, "/api/themes", _adminToken);

		Assert.Multiple(() =>
		{
			Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(import.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			foreach (var refused in new[] { tokens, read, preview, save, export, importPath, upload })
			{
				Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			}

			Assert.That(adminList.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(adminRead.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(adminTokens.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(picture.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
			Assert.That(anonymousPicture.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
		});
	}

	[Test]
	public async Task The_onboarding_state_is_admin_only()
	{
		var get = await Send(HttpMethod.Get, "/api/settings/onboarding", _clientToken);
		var complete = await SendJson(HttpMethod.Post, "/api/settings/onboarding/complete", new { }, _clientToken);

		Assert.Multiple(() =>
		{
			Assert.That(get.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(complete.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
		});
	}

	[Test]
	public async Task Client_scope_reaches_viewer_routes_only()
	{
		var folders = await Send(HttpMethod.Get, "/api/folders", _clientToken);
		var variables = await Send(HttpMethod.Get, "/api/variables", _clientToken);
		var createVariable = await SendJson(HttpMethod.Post,
			"/api/variables",
			new { name = "test", scope = "global", type = "text" },
			_clientToken);
		var version = await Send(HttpMethod.Get, "/api/system/version", _clientToken);
		var serverTime = await Send(HttpMethod.Get, "/api/system/time", _clientToken);
		var integrationIcon = await Send(HttpMethod.Get, "/api/integrations/unknown/icon", _clientToken);
		var filesystem = await SendJson(HttpMethod.Post, "/api/filesystem/list", new { path = "" }, _clientToken);
		var reveal = await SendJson(HttpMethod.Post, $"/api/secrets/{Guid.NewGuid()}/reveal", new { }, _clientToken);
		var connectionInfo = await Send(HttpMethod.Get, "/api/system/connection-info", _clientToken);
		var updateAppearance = await SendJson(HttpMethod.Put,
			"/api/settings/appearance",
			new { themeMode = "dark" },
			_clientToken);
		var shutdown = await SendJson(HttpMethod.Post, "/api/host/shutdown", new { }, _clientToken);
		var shellNotifications = await Send(HttpMethod.Get, "/api/host/shell-notifications", _clientToken);
		var reportShellNotification = await SendJson(HttpMethod.Post,
			"/api/host/shell-notifications/1/result",
			new { shown = true },
			_clientToken);
		var devices = await Send(HttpMethod.Get, "/api/devices", _clientToken);
		var focusRules = await Send(HttpMethod.Get, "/api/folders/focus-rules", _clientToken);
		var applicationFocus = await Send(HttpMethod.Get, "/api/system/application-focus", _clientToken);
		var runningApplications = await Send(HttpMethod.Get, "/api/system/running-applications", _clientToken);
		var setFocusRule = await SendJson(HttpMethod.Put,
			$"/api/folders/{Guid.NewGuid()}/focus-rules",
			new
			{
				applicationIdentity = "notepad.exe", identityKind = "ExecutablePath",
				deviceId = Guid.NewGuid().ToString()
			},
			_clientToken);
		var deleteFocusRule = await Send(HttpMethod.Delete,
			$"/api/folders/{Guid.NewGuid()}/focus-rules/{Guid.NewGuid()}",
			_clientToken);
		var setStartupProfile = await SendJson(HttpMethod.Patch,
			$"/api/devices/{Guid.NewGuid()}/startup-profile",
			new { profileId = (string?)null },
			_clientToken);
		var openProfileOnDevice = await SendJson(HttpMethod.Post,
			$"/api/devices/{Guid.NewGuid()}/open-profile",
			new { profileId = "p1" },
			_clientToken);
		var setSettingsButton = await SendJson(HttpMethod.Patch,
			$"/api/devices/{Guid.NewGuid()}/settings-button",
			new { hidden = true },
			_clientToken);
		var setPinned = await SendJson(HttpMethod.Patch,
			$"/api/devices/{Guid.NewGuid()}/pin",
			new { pinned = true },
			_clientToken);
		var duplicateProfile = await SendJson(HttpMethod.Post,
			$"/api/profiles/{Guid.NewGuid()}/duplicate",
			new { },
			_clientToken);
		var moveProfile = await SendJson(HttpMethod.Post,
			$"/api/profiles/{Guid.NewGuid()}/move",
			new { targetId = Guid.NewGuid().ToString(), position = "before" },
			_clientToken);
		var logging = await Send(HttpMethod.Get, "/api/settings/logging", _clientToken);
		var pluginTokens = await Send(HttpMethod.Get, "/api/plugin-tokens", _clientToken);
		var pluginSessions = await Send(HttpMethod.Get, "/api/plugin-sessions", _clientToken);
		var localization = await Send(HttpMethod.Get, "/api/localization", _clientToken);
		var localizationSettings = await Send(HttpMethod.Get, "/api/settings/localization", _clientToken);
		var updateLocalizationSettings = await SendJson(HttpMethod.Put,
			"/api/settings/localization",
			new { culture = "de-DE" },
			_clientToken);

		Assert.Multiple(() =>
		{
			Assert.That(folders.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(variables.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(createVariable.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(version.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(serverTime.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(integrationIcon.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
			Assert.That(filesystem.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(reveal.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(connectionInfo.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(updateAppearance.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(shutdown.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			// The queue carries pairing prompts, and a forged result would suppress the host's fallback.
			Assert.That(shellNotifications.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(reportShellNotification.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(devices.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			// Focus rules carry device ids and must not leak to viewer scope either.
			Assert.That(focusRules.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(applicationFocus.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(runningApplications.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(setFocusRule.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(duplicateProfile.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(moveProfile.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(deleteFocusRule.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(setStartupProfile.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(openProfileOnDevice.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(setSettingsButton.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(setPinned.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(logging.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(pluginTokens.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(pluginSessions.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(localization.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(localizationSettings.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(updateLocalizationSettings.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
		});
	}

	[Test]
	public async Task Admin_scope_reaches_admin_routes_remotely()
	{
		var filesystem = await SendJson(HttpMethod.Post, "/api/filesystem/list", new { path = "" }, _adminToken);
		var appearance = await Send(HttpMethod.Get, "/api/settings/appearance", _adminToken);
		var devices = await Send(HttpMethod.Get, "/api/devices", _adminToken);
		var focusRules = await Send(HttpMethod.Get, "/api/folders/focus-rules", _adminToken);
		var applicationFocus = await Send(HttpMethod.Get, "/api/system/application-focus", _adminToken);
		var runningApplications = await Send(HttpMethod.Get, "/api/system/running-applications", _adminToken);
		var pluginTokens = await Send(HttpMethod.Get, "/api/plugin-tokens", _adminToken);
		var pluginSessions = await Send(HttpMethod.Get, "/api/plugin-sessions", _adminToken);
		var setFocusRule = await SendJson(HttpMethod.Put,
			$"/api/folders/{Guid.NewGuid()}/focus-rules",
			new
			{
				applicationIdentity = "notepad.exe", identityKind = "ExecutablePath",
				deviceId = Guid.NewGuid().ToString()
			},
			_adminToken);
		var deleteFocusRule = await Send(HttpMethod.Delete,
			$"/api/folders/{Guid.NewGuid()}/focus-rules/{Guid.NewGuid()}",
			_adminToken);
		var setStartupProfile = await SendJson(HttpMethod.Patch,
			$"/api/devices/{Guid.NewGuid()}/startup-profile",
			new { profileId = (string?)null },
			_adminToken);
		var openProfileOnDevice = await SendJson(HttpMethod.Post,
			$"/api/devices/{Guid.NewGuid()}/open-profile",
			new { profileId = "p1" },
			_adminToken);
		var logging = await Send(HttpMethod.Get, "/api/settings/logging", _adminToken);
		var localization = await Send(HttpMethod.Get, "/api/localization", _adminToken);
		var updateLocalizationSettings = await SendJson(HttpMethod.Put,
			"/api/settings/localization",
			new { culture = "de-DE" },
			_adminToken);

		Assert.Multiple(() =>
		{
			Assert.That(filesystem.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(appearance.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(devices.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(focusRules.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(applicationFocus.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(runningApplications.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(pluginTokens.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(pluginSessions.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(setFocusRule.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(deleteFocusRule.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(setStartupProfile.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(openProfileOnDevice.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(logging.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(localization.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(updateLocalizationSettings.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		});
	}

	[Test]
	public async Task Device_removal_requires_admin_scope_and_returns_result_errors_for_admin()
	{
		var id = Guid.NewGuid();
		var anonymous = await Send(HttpMethod.Delete, $"/api/devices/{id}");
		var client = await Send(HttpMethod.Delete, $"/api/devices/{id}", _clientToken);
		var admin = await Send(HttpMethod.Delete, $"/api/devices/{id}", _adminToken);
		var adminBody = await ReadJson(admin);

		Assert.Multiple(() =>
		{
			Assert.That(anonymous.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(client.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(admin.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(adminBody.GetProperty("success").GetBoolean(), Is.False);
			Assert.That(adminBody.GetProperty("error").GetProperty("code").GetString(), Is.EqualTo("NotFound"));
		});
	}

	[Test]
	public async Task Admin_can_remove_a_seeded_device_through_http_without_affecting_another_device()
	{
		var targetLogin = await LoginWithDevice("Target device");
		var unrelatedLogin = await LoginWithDevice("Unrelated device");
		var target = targetLogin.Body.GetProperty("device").GetProperty("deviceId").GetString()!;
		var unrelated = unrelatedLogin.Body.GetProperty("device").GetProperty("deviceId").GetString()!;
		var targetRefresh = ExtractCookie(targetLogin.Response, "md_refresh");

		var removal = await Send(HttpMethod.Delete, $"/api/devices/{target}", _adminToken);
		var removalBody = await ReadJson(removal);
		var remaining = await ReadJson(await Send(HttpMethod.Get, "/api/devices", _adminToken));
		var remainingIds = remaining.GetProperty("devices")
			.EnumerateArray()
			.Select(device => device.GetProperty("id").GetString())
			.ToArray();
		var refreshAfterRemoval = await Send(HttpMethod.Post, "/api/auth/refresh", cookie: targetRefresh);

		Assert.Multiple(() =>
		{
			Assert.That(removal.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(removalBody.GetProperty("success").GetBoolean(), Is.True);
			Assert.That(remainingIds, Does.Not.Contain(target));
			Assert.That(remainingIds, Does.Contain(unrelated));
			Assert.That(refreshAfterRemoval.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
		});
	}

	[Test]
	public async Task Loopback_requests_are_implicitly_trusted_without_any_token()
	{
		var folders = await Send(HttpMethod.Get, "/api/folders", loopback: true);
		var filesystem = await SendJson(HttpMethod.Post, "/api/filesystem/list", new { path = "" }, loopback: true);

		Assert.Multiple(() =>
		{
			Assert.That(folders.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(filesystem.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		});
	}

	[Test]
	public async Task Ui_websocket_ticket_requires_client_auth_and_protocol_header_but_does_not_filter_origin()
	{
		var anonymous = await SendJson(HttpMethod.Post, "/api/ui-websocket/tickets", new { });
		var wrongProtocol = await SendJson(HttpMethod.Post, "/api/ui-websocket/tickets", new { }, _clientToken);

		using var request = new HttpRequestMessage(HttpMethod.Post, "/api/ui-websocket/tickets")
		{
			Content = JsonContent.Create(new { })
		};
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _clientToken);
		request.Headers.Add("X-MacroDeck-Ui-Protocol", "1");
		request.Headers.Add("Origin", "https://reverse-proxy.example");
		var accepted = await _client.SendAsync(request);
		var json = await ReadJson(accepted);
		using var trailingSlashPreflight = new HttpRequestMessage(HttpMethod.Options, "/api/ui-websocket/tickets/");
		trailingSlashPreflight.Headers.Add("Origin", "https://attacker.example");
		trailingSlashPreflight.Headers.Add("Access-Control-Request-Method", "POST");
		trailingSlashPreflight.Headers.Add("Access-Control-Request-Headers",
			"authorization,content-type,x-macrodeck-ui-protocol");
		var preflight = await _client.SendAsync(trailingSlashPreflight);

		Assert.Multiple(() =>
		{
			Assert.That(anonymous.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(wrongProtocol.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
			Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(json.GetProperty("value").GetString(), Has.Length.EqualTo(43));
			Assert.That(accepted.Headers.CacheControl?.NoStore, Is.True);
			Assert.That(accepted.Headers.Contains("Access-Control-Allow-Origin"), Is.False);
			Assert.That(preflight.Headers.Contains("Access-Control-Allow-Origin"), Is.False);
		});
	}

	[Test]
	public async Task Ui_websocket_negotiates_on_the_existing_listener_and_keeps_unknown_requests_recoverable()
	{
		using var ticketRequest = new HttpRequestMessage(HttpMethod.Post, "/api/ui-websocket/tickets")
		{
			Content = JsonContent.Create(new { })
		};
		ticketRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _clientToken);
		ticketRequest.Headers.Add("X-MacroDeck-Ui-Protocol", "1");
		var ticketResponse = await _client.SendAsync(ticketRequest);
		var ticket = (await ReadJson(ticketResponse)).GetProperty("value").GetString()!;

		var webSocketClient = _host.GetTestServer().CreateWebSocketClient();
		webSocketClient.SubProtocols.Add(UiWebSocketProtocol.SubProtocol);
		webSocketClient.ConfigureRequest = request =>
		{
			request.Headers[FakeConnectionStartupFilter.ShapeHeader] = nameof(FakeConnectionShape.PublicLan);
			request.Headers.Origin = "https://reverse-proxy.example";
		};
		using var socket = await webSocketClient.ConnectAsync(
			new Uri($"ws://localhost{UiWebSocketProtocol.Path}?ticket={Uri.EscapeDataString(ticket)}"),
			CancellationToken.None);

		await SendUiEnvelope(socket, new UiWebSocketEnvelope(1, "hello", null, "hello-1", null, null, null));
		var welcome = await ReceiveUiEnvelope(socket);
		await SendUiEnvelope(socket,
			new UiWebSocketEnvelope(1,
				"request",
				"NotAnOperation",
				"request-1",
				null,
				JsonSerializer.SerializeToElement(Array.Empty<object>()),
				null));
		var error = await ReceiveUiEnvelope(socket);
		await SendUiEnvelope(socket,
			new UiWebSocketEnvelope(1,
				"request",
				"RenderLabelPreview",
				"request-2",
				null,
				JsonSerializer.SerializeToElement(new object[] { new { } }),
				null));
		var forbidden = await ReceiveUiEnvelope(socket);
		await SendUiEnvelope(socket,
			new UiWebSocketEnvelope(1,
				"message",
				"UnsubscribeLabel",
				null,
				null,
				JsonSerializer.SerializeToElement(_unsubscribeLabelArguments),
				null));
		await SendUiEnvelope(socket, new UiWebSocketEnvelope(1, "ping", null, "ping-1", null, null, null));
		var pong = await ReceiveUiEnvelope(socket);

		Assert.Multiple(() =>
		{
			Assert.That(socket.SubProtocol, Is.EqualTo(UiWebSocketProtocol.SubProtocol));
			Assert.That(welcome.Kind, Is.EqualTo("welcome"));
			Assert.That(welcome.CorrelationId, Is.EqualTo("hello-1"));
			Assert.That(error.Kind, Is.EqualTo("error"));
			Assert.That(error.CorrelationId, Is.EqualTo("request-1"));
			Assert.That(error.Error?.Code, Is.EqualTo("unknown_type"));
			Assert.That(forbidden.Kind, Is.EqualTo("error"));
			Assert.That(forbidden.CorrelationId, Is.EqualTo("request-2"));
			Assert.That(forbidden.Error?.Code, Is.EqualTo("forbidden"));
			Assert.That(pong.Kind, Is.EqualTo("pong"));
			Assert.That(pong.Id, Is.Null);
			Assert.That(pong.CorrelationId, Is.EqualTo("ping-1"));
		});
		socket.Abort();
	}

	[Test]
	public async Task Ui_websocket_ticket_is_consumed_even_when_subprotocol_negotiation_fails()
	{
		var ticket = await MintUiTicket();
		var withoutProtocol = _host.GetTestServer().CreateWebSocketClient();
		withoutProtocol.ConfigureRequest = ConfigurePublicUiWebSocketRequest;
		var first = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
			await withoutProtocol.ConnectAsync(new Uri($"ws://localhost{UiWebSocketProtocol.Path}?ticket={ticket}"),
				CancellationToken.None));

		var withProtocol = _host.GetTestServer().CreateWebSocketClient();
		withProtocol.SubProtocols.Add(UiWebSocketProtocol.SubProtocol);
		withProtocol.ConfigureRequest = ConfigurePublicUiWebSocketRequest;
		var replay = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
			await withProtocol.ConnectAsync(new Uri($"ws://localhost{UiWebSocketProtocol.Path}?ticket={ticket}"),
				CancellationToken.None));

		Assert.Multiple(() =>
		{
			Assert.That(first!.Message, Does.Contain("400"));
			Assert.That(replay!.Message, Does.Contain("400"));
		});
	}

	[TestCase(true)]
	[TestCase(false)]
	public async Task Ui_websocket_rejects_oversized_hello_identifiers(bool useId)
	{
		var ticket = await MintUiTicket();
		var webSocketClient = _host.GetTestServer().CreateWebSocketClient();
		webSocketClient.SubProtocols.Add(UiWebSocketProtocol.SubProtocol);
		webSocketClient.ConfigureRequest = ConfigurePublicUiWebSocketRequest;
		using var socket = await webSocketClient.ConnectAsync(
			new Uri($"ws://localhost{UiWebSocketProtocol.Path}?ticket={ticket}"),
			CancellationToken.None);
		var oversized = new string('x', 129);
		await SendUiEnvelope(socket,
			new UiWebSocketEnvelope(1,
				"hello",
				null,
				useId ? oversized : null,
				useId ? null : oversized,
				null,
				null));

		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
		var result = await socket.ReceiveAsync(new byte[256], timeout.Token);

		Assert.That(result.MessageType, Is.EqualTo(WebSocketMessageType.Close));
		Assert.That(result.CloseStatus, Is.EqualTo(WebSocketCloseStatus.PolicyViolation));
	}

	[Test]
	public async Task Spa_shells_are_anonymous_at_root_and_admin()
	{
		var webClient = await Send(HttpMethod.Get, "/");
		var webClientDeepLink = await Send(HttpMethod.Get, "/some/client/route");
		var adminRoot = await Send(HttpMethod.Get, "/admin");
		var adminDeepLink = await Send(HttpMethod.Get, "/admin/settings/security");

		Assert.Multiple(() =>
		{
			Assert.That(webClient.StatusCode,
				Is.Not.EqualTo(HttpStatusCode.Unauthorized).And.Not.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(webClientDeepLink.StatusCode,
				Is.Not.EqualTo(HttpStatusCode.Unauthorized).And.Not.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(adminRoot.StatusCode,
				Is.Not.EqualTo(HttpStatusCode.Unauthorized).And.Not.EqualTo(HttpStatusCode.Forbidden));
			Assert.That(adminDeepLink.StatusCode,
				Is.Not.EqualTo(HttpStatusCode.Unauthorized).And.Not.EqualTo(HttpStatusCode.Forbidden));
		});
	}

	[Test]
	public async Task OAuth_callback_stays_anonymous()
	{
		var response = await Send(HttpMethod.Get, "/api/integrations/oauth/callback?state=unknown&code=x");

		Assert.That(response.StatusCode,
			Is.Not.EqualTo(HttpStatusCode.Unauthorized).And.Not.EqualTo(HttpStatusCode.Forbidden));
	}

	[Test]
	public async Task Wrong_password_is_rejected()
	{
		var response = await SendJson(HttpMethod.Post,
			"/api/auth/login",
			new { username = "admin", password = "wrong-password", scope = "client" });

		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
	}

	[Test]
	public async Task Login_always_issues_a_refresh_cookie_that_outlives_the_browser_session()
	{
		var login = await SendJson(HttpMethod.Post,
			"/api/auth/login",
			new { username = "admin", password = "password123", scope = "client" });

		var expires = RefreshCookieExpiry(login);

		Assert.That(expires,
			Is.Not.Null,
			"a session cookie ends when the browser closes, which is exactly what issue #839 removes");
		Assert.That(expires!.Value - DateTimeOffset.UtcNow,
			Is.EqualTo(AuthDefaults.RefreshTokenLifetime).Within(TimeSpan.FromHours(1)));
	}

	[Test]
	public async Task A_client_that_still_asks_not_to_stay_logged_in_stays_logged_in_anyway()
	{
		// A client compiled before issue #839 keeps sending the flag. The host ignores it rather than
		// honouring a choice that no longer exists.
		var login = await SendJson(HttpMethod.Post,
			"/api/auth/login",
			new { username = "admin", password = "password123", scope = "client", stayLoggedIn = false });

		var expires = RefreshCookieExpiry(login);

		Assert.That(login.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		Assert.That(expires, Is.Not.Null);
		Assert.That(expires!.Value - DateTimeOffset.UtcNow,
			Is.EqualTo(AuthDefaults.RefreshTokenLifetime).Within(TimeSpan.FromHours(1)));
	}

	[Test]
	public async Task Refresh_accepts_one_retry_of_a_lost_rotation_and_treats_a_second_as_reuse()
	{
		var refreshCookie = await LoginRefreshCookie();
		var otherSession = await LoginRefreshCookie();

		var refresh = await Send(HttpMethod.Post, "/api/auth/refresh", cookie: refreshCookie);
		var retry = await Send(HttpMethod.Post, "/api/auth/refresh", cookie: refreshCookie);
		var reuse = await Send(HttpMethod.Post, "/api/auth/refresh", cookie: refreshCookie);
		var other = await Send(HttpMethod.Post, "/api/auth/refresh", cookie: otherSession);

		Assert.Multiple(() =>
		{
			Assert.That(refreshCookie, Is.Not.Null);
			Assert.That(refresh.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(reuse.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(other.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		});
	}

	[Test]
	public async Task Refresh_treats_the_token_a_retry_rotated_away_as_reuse()
	{
		var refreshCookie = await LoginRefreshCookie();

		var refresh = await Send(HttpMethod.Post, "/api/auth/refresh", cookie: refreshCookie);
		var retry = await Send(HttpMethod.Post, "/api/auth/refresh", cookie: refreshCookie);
		var rotatedAway = await Send(HttpMethod.Post,
			"/api/auth/refresh",
			cookie: ExtractCookie(refresh, "md_refresh"));
		var retried = await Send(HttpMethod.Post, "/api/auth/refresh", cookie: ExtractCookie(retry, "md_refresh"));

		Assert.Multiple(() =>
		{
			Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(rotatedAway.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(retried.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
		});
	}

	private async Task<string?> LoginRefreshCookie()
	{
		return ExtractCookie(await SendJson(HttpMethod.Post,
				"/api/auth/login",
				new { username = "admin", password = "password123", scope = "client" }),
			"md_refresh");
	}

	[Test]
	public async Task Access_cookie_authenticates_media_gets_but_never_mutations()
	{
		var login = await SendJson(HttpMethod.Post,
			"/api/auth/login",
			new { username = "admin", password = "password123", scope = "client" });
		var accessCookie = ExtractCookie(login, "md_access");

		var mediaGet = await Send(HttpMethod.Get, $"/api/icons/{Guid.NewGuid()}/image", cookie: accessCookie);
		var mutation = await SendJson(HttpMethod.Post, "/api/actions/execute", new { }, cookie: accessCookie);
		var status = await ReadJson(await Send(HttpMethod.Get, "/api/auth/status", cookie: accessCookie));

		Assert.Multiple(() =>
		{
			Assert.That(accessCookie, Is.Not.Null);
			Assert.That(mediaGet.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
			Assert.That(mutation.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			// Cookie authentication must never read as transport-level trust.
			Assert.That(status.GetProperty("authenticated").GetBoolean(), Is.True);
			Assert.That(status.GetProperty("trusted").GetBoolean(), Is.False);
		});
	}

	[Test]
	public async Task Signing_a_device_out_refuses_its_access_token_on_the_next_request()
	{
		var (body, _) = await LoginWithDevice("Wall tablet");
		var token = body.GetProperty("accessToken").GetString()!;
		var deviceId = body.GetProperty("device").GetProperty("deviceId").GetString()!;
		// A guarded route, not the anonymous status endpoint: NotFound here means the request was
		// authorized and only the icon is missing.
		var before = await Send(HttpMethod.Get, $"/api/icons/{Guid.NewGuid()}/image", token);

		await Send(HttpMethod.Post, $"/api/devices/{deviceId}/logout", loopback: true);

		var after = await Send(HttpMethod.Get, $"/api/icons/{Guid.NewGuid()}/image", token);
		var status = await ReadJson(await Send(HttpMethod.Get, "/api/auth/status", token));

		Assert.Multiple(() =>
		{
			Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
			Assert.That(after.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
			Assert.That(status.GetProperty("authenticated").GetBoolean(), Is.False);
		});
	}

	[Test]
	public async Task A_signed_out_device_that_signs_in_again_is_accepted_at_once()
	{
		var (body, _) = await LoginWithDevice("Wall tablet");
		var deviceId = body.GetProperty("device").GetProperty("deviceId").GetString()!;
		var secret = body.GetProperty("device").GetProperty("deviceSecret").GetString()!;
		await Send(HttpMethod.Post, $"/api/devices/{deviceId}/logout", loopback: true);

		var again = await SendJson(HttpMethod.Post,
			"/api/auth/login",
			new
			{
				username = "admin",
				password = "password123",
				scope = "client",
				device = new
				{
					deviceId,
					deviceSecret = secret,
					clientType = "web-client",
					proposedName = "Wall tablet",
					platform = "Windows",
					browser = "Chrome",
					formFactor = "desktop",
					appVersion = "test"
				}
			});
		var token = (await ReadJson(again)).GetProperty("accessToken").GetString()!;
		var guarded = await Send(HttpMethod.Get, $"/api/icons/{Guid.NewGuid()}/image", token);

		Assert.Multiple(() =>
		{
			Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(guarded.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
		});
	}

	private static StartupReadiness CompletedStartupReadiness()
	{
		var readiness = new StartupReadiness();
		readiness.MarkCachesReady();
		readiness.MarkVariablesReady();
		return readiness;
	}

	private async Task<string> LoginAndGetToken(string scope)
	{
		var response = await SendJson(HttpMethod.Post,
			"/api/auth/login",
			new { username = "admin", password = "password123", scope });
		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"login with scope {scope}");
		var json = await ReadJson(response);

		return json.GetProperty("accessToken").GetString()!;
	}

	private async Task<(JsonElement Body, HttpResponseMessage Response)> LoginWithDevice(string proposedName)
	{
		var response = await SendJson(HttpMethod.Post,
			"/api/auth/login",
			new
			{
				username = "admin",
				password = "password123",
				scope = "client",
				device = new
				{
					clientType = "web-client",
					proposedName,
					platform = "Windows",
					browser = "Chrome",
					formFactor = "desktop",
					appVersion = "test"
				}
			});
		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

		return (await ReadJson(response), response);
	}

	private Task<HttpResponseMessage> Send(
		HttpMethod method,
		string path,
		string? bearerToken = null,
		bool loopback = false,
		string? cookie = null)
	{
		return SendCore(method, path, null, bearerToken, loopback, cookie);
	}

	private Task<HttpResponseMessage> SendJson(
		HttpMethod method,
		string path,
		object body,
		string? bearerToken = null,
		bool loopback = false,
		string? cookie = null)
	{
		return SendCore(method, path, body, bearerToken, loopback, cookie);
	}

	private async Task<HttpResponseMessage> SendCore(
		HttpMethod method,
		string path,
		object? body,
		string? bearerToken,
		bool loopback,
		string? cookie)
	{
		using var request = new HttpRequestMessage(method, path);
		if (body is not null)
		{
			request.Content = JsonContent.Create(body);
		}

		if (bearerToken is not null)
		{
			request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
		}

		if (loopback)
		{
			request.Headers.Add(FakeConnectionStartupFilter.ShapeHeader, nameof(FakeConnectionShape.Loopback));
		}

		if (cookie is not null)
		{
			request.Headers.Add("Cookie", cookie);
		}

		return await _client.SendAsync(request);
	}

	private static async Task<JsonElement> ReadJson(HttpResponseMessage response)
	{
		return JsonElement.Parse(await response.Content.ReadAsStringAsync());
	}

	/// <summary>The refresh cookie's absolute expiry, or null when it is a session cookie.</summary>
	private static DateTimeOffset? RefreshCookieExpiry(HttpResponseMessage response)
	{
		var setCookie = response.Headers.TryGetValues("Set-Cookie", out var cookies)
			? cookies.FirstOrDefault(c => c.StartsWith("md_refresh_", StringComparison.Ordinal))
			: null;
		var expires = setCookie?.Split(';')
			.Select(part => part.Trim())
			.FirstOrDefault(part => part.StartsWith("expires=", StringComparison.OrdinalIgnoreCase));

		return expires is null
			? null
			: DateTimeOffset.Parse(expires["expires=".Length..], CultureInfo.InvariantCulture);
	}

	private static string? ExtractCookie(HttpResponseMessage response, string name)
	{
		if (!response.Headers.TryGetValues("Set-Cookie", out var cookies))
		{
			return null;
		}

		// The cookies are named per listener (md_access_<port>), so the caller names the family rather than
		// the exact cookie.
		var match = cookies.FirstOrDefault(c
			=> c.StartsWith(name + "=", StringComparison.Ordinal)
			|| c.StartsWith(name + "_", StringComparison.Ordinal));

		return match?.Split(';')[0];
	}

	private async Task<string> MintUiTicket()
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, "/api/ui-websocket/tickets")
		{
			Content = JsonContent.Create(new { })
		};
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _clientToken);
		request.Headers.Add("X-MacroDeck-Ui-Protocol", "1");
		var response = await _client.SendAsync(request);
		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		return (await ReadJson(response)).GetProperty("value").GetString()!;
	}

	private static void ConfigurePublicUiWebSocketRequest(Microsoft.AspNetCore.Http.HttpRequest request)
	{
		request.Headers[FakeConnectionStartupFilter.ShapeHeader] = nameof(FakeConnectionShape.PublicLan);
		request.Headers.Origin = "https://reverse-proxy.example";
	}

	private static async Task SendUiEnvelope(WebSocket socket, UiWebSocketEnvelope envelope)
	{
		var bytes = JsonSerializer.SerializeToUtf8Bytes(envelope, UiWebSocketProtocol.Json);
		await socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
	}

	private static async Task<UiWebSocketEnvelope> ReceiveUiEnvelope(WebSocket socket)
	{
		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
		var bytes = new byte[UiWebSocketProtocol.MaxMessageBytes];
		var received = await socket.ReceiveAsync(bytes, timeout.Token);
		Assert.That(received.EndOfMessage, Is.True);
		return JsonSerializer.Deserialize<UiWebSocketEnvelope>(bytes.AsSpan(0, received.Count),
			UiWebSocketProtocol.Json)!;
	}
}
