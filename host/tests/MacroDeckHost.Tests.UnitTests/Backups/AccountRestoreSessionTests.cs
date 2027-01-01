using System.Net;
using System.Text.Json;
using MacroDeckHost.Application.Auth;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups.Restore;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Backups;

[NonParallelizable]
public class AccountRestoreSessionTests : RestoreHostTestBase
{
	[Test]
	public async Task A_session_signed_out_after_the_backup_stays_signed_out_after_the_restore()
	{
		var session = await SignIn("Lost phone");
		var backupId = await CreateBackup();
		await Post("/api/auth/logout", cookie: session.RefreshCookie);

		await Restore(backupId, BackupComponentGroup.Accounts);

		await AssertSignedOut(session);
	}

	[Test]
	public async Task A_device_removed_after_the_backup_comes_back_without_access()
	{
		var session = await SignIn("Sold tablet");
		var backupId = await CreateBackup();
		var removed = await Host.SendAsync(HttpMethod.Delete, $"/api/devices/{session.DeviceId}", loopback: true);
		Assert.That(removed.IsSuccessStatusCode, Is.True, removed.StatusCode.ToString());

		await Restore(backupId, BackupComponentGroup.Accounts);

		await AssertSignedOut(session);
	}

	[Test]
	public async Task Restoring_accounts_ends_the_sessions_of_the_backup_and_those_started_since()
	{
		var fromBackup = await SignIn("In the backup");
		var admin = await SignIn(null, "admin");
		var backupId = await CreateBackup();
		var startedSince = await SignIn("Signed in later");

		await Restore(backupId, BackupComponentGroup.Accounts);

		await AssertSignedOut(fromBackup);
		await AssertSignedOut(admin);
		await AssertSignedOut(startedSince);
	}

	[Test]
	public async Task A_device_of_the_backup_signs_in_again_as_itself_and_the_desktop_app_keeps_its_access()
	{
		var before = await SignIn("Kitchen tablet");
		var backupId = await CreateBackup();

		await Restore(backupId, BackupComponentGroup.Accounts);

		var desktop = await Host.SendAsync(HttpMethod.Get, "/api/folders", loopback: true);
		var again = await SignIn("Kitchen tablet", deviceId: before.DeviceId, deviceSecret: before.DeviceSecret);
		var read = await Host.SendAsync(HttpMethod.Get, "/api/folders", bearerToken: again.AccessToken);

		Assert.Multiple(() =>
		{
			Assert.That(desktop.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(again.DeviceId, Is.EqualTo(before.DeviceId));
			Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		});
	}

	[Test]
	public async Task A_device_of_an_old_backup_is_still_known_when_it_signs_in_again()
	{
		var before = await SignIn("Seasonal tablet");
		Execute(new MacroDeckPaths().DatabasePath, "UPDATE device SET d_last_seen_at = '2020-01-01 00:00:00';");
		var backupId = await CreateBackup();

		await Restore(backupId, BackupComponentGroup.Accounts);
		await SignIn("Another browser");
		var again = await SignIn("Seasonal tablet", deviceId: before.DeviceId, deviceSecret: before.DeviceSecret);

		Assert.That(again.DeviceId, Is.EqualTo(before.DeviceId));
	}

	[Test]
	public async Task A_restore_without_accounts_signs_nobody_out()
	{
		var session = await SignIn("Tablet");
		var backupId = await CreateBackup();

		await Restore(backupId, BackupComponentGroup.Variables);

		var read = await Host.SendAsync(HttpMethod.Get, "/api/folders", bearerToken: session.AccessToken);
		var refreshed = await Post("/api/auth/refresh", cookie: session.RefreshCookie);
		Assert.Multiple(() =>
		{
			Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(refreshed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		});
	}

	[Test]
	public async Task Sessions_stay_ended_when_the_start_after_an_interrupted_restore_puts_the_files_back()
	{
		var session = await SignIn("Tablet");
		var backupId = await CreateBackup();
		var signingKey = Path.Combine(DataDirectory, "keys", "auth-signing.key");
		var keyBefore = await File.ReadAllBytesAsync(signingKey);

		await Restore(backupId, BackupComponentGroup.Accounts, () => File.WriteAllBytes(signingKey, keyBefore));

		await AssertSignedOut(session);
	}

	[Test]
	public async Task An_archive_without_the_session_table_ends_the_sessions_too()
	{
		var session = await SignIn("Tablet");
		var backupId = await CreateBackup();

		await Restore(backupId,
			BackupComponentGroup.Accounts,
			beforeApply: () =>
				Execute(StagedDatabase(), "DROP TABLE refresh_token;"));

		await AssertSignedOut(session);
	}

	[Test]
	public async Task A_restore_that_fails_while_the_tables_are_swapped_keeps_the_sessions()
	{
		var session = await SignIn("Tablet");
		var backupId = await CreateBackup();

		await Restore(backupId,
			BackupComponentGroup.Accounts,
			beforeApply: () => Execute(new MacroDeckPaths().DatabasePath,
				"CREATE TRIGGER fail_swap BEFORE INSERT ON app_preference WHEN new.ap_key = 'auth.sessionsEndedAt' "
				+ "BEGIN SELECT RAISE(ABORT, 'disk error'); END;"),
			expected: StagedRestoreOutcome.Abandoned);

		var read = await Host.SendAsync(HttpMethod.Get, "/api/folders", bearerToken: session.AccessToken);
		var refreshed = await Post("/api/auth/refresh", cookie: session.RefreshCookie);
		Assert.Multiple(() =>
		{
			Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(refreshed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		});
	}

	private static string StagedDatabase()
	{
		var marker = Path.Combine(new MacroDeckPaths().RestoreStagingDirectory, PendingRestoreDocument.FileName);
		using var document = JsonDocument.Parse(File.ReadAllText(marker));

		return document.RootElement.EnumerateObject()
			.First(property => property.NameEquals("databasePath") || property.NameEquals("DatabasePath"))
			.Value.GetString()!;
	}

	private async Task AssertSignedOut(Session session)
	{
		var read = await Host.SendAsync(HttpMethod.Get, "/api/folders", bearerToken: session.AccessToken);
		var refreshed = await Post("/api/auth/refresh", cookie: session.RefreshCookie);

		Assert.Multiple(() =>
		{
			Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "access token");
			Assert.That(refreshed.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "refresh token");
		});
	}

	private async Task<Session> SignIn(
		string? deviceName,
		string scope = "client",
		string? deviceId = null,
		string? deviceSecret = null)
	{
		var response = await Post("/api/auth/login",
			new
			{
				username = InProcessHost.Username,
				password = InProcessHost.Password,
				scope,
				device = deviceName is null
					? null
					: new { deviceId, deviceSecret, clientType = "web-client", proposedName = deviceName }
			});
		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "sign-in");

		var body = await InProcessHost.ReadJsonAsync(response);
		var device = body.TryGetProperty("device", out var value) && value.ValueKind == JsonValueKind.Object
			? value
			: default;
		var cookie = response.Headers.GetValues("Set-Cookie")
			.First(header => header.StartsWith(AuthDefaults.RefreshCookie + "_", StringComparison.Ordinal))
			.Split(';')[0];

		return new Session(body.GetProperty("accessToken").GetString()!,
			cookie,
			Text(device, "deviceId"),
			Text(device, "deviceSecret"));
	}

	private static string? Text(JsonElement element, string name)
	{
		return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
			? value.GetString()
			: null;
	}

	private Task<HttpResponseMessage> Post(string path, object? body = null, string? cookie = null)
	{
		return Host.SendAsync(HttpMethod.Post, path, body, cookie: cookie);
	}

	private sealed record Session(string AccessToken, string RefreshCookie, string? DeviceId, string? DeviceSecret);
}
