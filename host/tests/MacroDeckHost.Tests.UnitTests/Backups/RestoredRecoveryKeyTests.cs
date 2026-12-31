using System.Net;
using System.Text.Json;
using MacroDeckHost.Application.Notifications;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Tests.UnitTests.Backups;

[NonParallelizable]
public class RestoredRecoveryKeyTests : RestoreHostTestBase
{
	[Test]
	public async Task A_restore_that_brings_back_an_earlier_key_is_reported_until_the_user_keeps_it()
	{
		var original = await RestoreAnEarlierKey();

		var restored = await State();
		await RestartHost();
		var afterRestart = await State();
		var notified = await Notifications();
		var kept = await Post("keep");
		var afterKeep = await State();
		var openNotifications = OpenNotifications();
		await RestartHost();
		var notifiedAgain = await Notifications();

		Assert.Multiple(() =>
		{
			Assert.That(KeyId(restored), Is.EqualTo(original));
			Assert.That(Changed(restored), Is.True);
			Assert.That(Changed(afterRestart), Is.True);
			Assert.That(notified, Has.Count.EqualTo(1));
			Assert.That(kept.GetProperty("success").GetBoolean(), Is.True, kept.ToString());
			Assert.That(kept.TryGetProperty("key", out var key) && key.ValueKind == JsonValueKind.String, Is.False);
			Assert.That(KeyId(afterKeep), Is.EqualTo(original));
			Assert.That(Changed(afterKeep), Is.False);
			Assert.That(openNotifications, Is.Empty);
			Assert.That(notifiedAgain, Is.Empty);
		});
	}

	[Test]
	public async Task A_new_key_settles_the_change_a_restore_made()
	{
		var original = await RestoreAnEarlierKey();
		await Notifications();

		var regenerated = await Regenerate();
		var state = await State();

		Assert.Multiple(() =>
		{
			Assert.That(regenerated.GetProperty("key").GetString(), Is.Not.Empty);
			Assert.That(KeyId(state), Is.Not.EqualTo(original));
			Assert.That(Changed(state), Is.False);
			Assert.That(OpenNotifications(), Is.Empty);
		});
	}

	[Test]
	public async Task A_second_restore_does_not_count_as_accepting_the_key_of_the_first()
	{
		await RestoreAnEarlierKey();
		await Restore(await CreateBackup(), BackupComponentGroup.Integrations);

		Assert.That(Changed(await State()), Is.True);
	}

	[TestCase(true, BackupComponentGroup.Variables)]
	[TestCase(false, BackupComponentGroup.Integrations)]
	public async Task A_restore_that_leaves_the_key_as_it_was_reports_nothing(
		bool newKeySinceTheBackup,
		BackupComponentGroup component)
	{
		var key = (await Post(null)).GetProperty("key").GetString();
		var backupId = await CreateBackup();
		if (newKeySinceTheBackup)
		{
			await Regenerate();
		}

		var before = KeyId(await State());
		await Restore(backupId, component, recoveryKey: key);
		var state = await State();

		Assert.Multiple(() =>
		{
			Assert.That(KeyId(state), Is.EqualTo(before));
			Assert.That(Changed(state), Is.False);
		});
		Assert.That(await Notifications(), Is.Empty);
	}

	[Test]
	public async Task A_network_client_cannot_keep_the_restored_key()
	{
		await RestoreAnEarlierKey();
		var login = await Host.LoginAsync("admin");

		var refused = await Host.SendAsync(HttpMethod.Post,
			"/api/backups/recovery-key/keep",
			bearerToken: login.GetProperty("accessToken").GetString());

		Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
		Assert.That(Changed(await State()), Is.True);
	}

	private async Task<string?> RestoreAnEarlierKey()
	{
		var key = (await Post(null)).GetProperty("key").GetString();
		var original = KeyId(await State());
		var backupId = await CreateBackup();
		await Regenerate();

		await Restore(backupId, BackupComponentGroup.Integrations, recoveryKey: key);

		return original;
	}

	private async Task RestartHost()
	{
		await Host.DisposeAsync();
		await StartHost();
	}

	private async Task<IReadOnlyList<UserNotification>> Notifications()
	{
		using var scope = Host.Services.CreateScope();
		await scope.ServiceProvider.GetRequiredService<IRecoveryKeyChangeNotifier>().NotifyIfChanged();

		return OpenNotifications();
	}

	private IReadOnlyList<UserNotification> OpenNotifications()
	{
		return
		[
			.. Host.Services.GetRequiredService<IUserNotificationStore>()
				.Snapshot()
				.Where(notification => notification.Title == "Recovery key changed")
		];
	}

	private Task<JsonElement> Regenerate()
	{
		return Post("regenerate", new { confirm = true, acknowledgeExistingBackupsBecomeUnreadable = true });
	}

	private async Task<JsonElement> Post(string? action, object? body = null)
	{
		var path = action is null ? "/api/backups/recovery-key" : $"/api/backups/recovery-key/{action}";

		return await InProcessHost.ReadJsonAsync(await Host.SendAsync(HttpMethod.Post, path, body, loopback: true));
	}

	private async Task<JsonElement> State()
	{
		return await InProcessHost.ReadJsonAsync(await Host.SendAsync(HttpMethod.Get,
			"/api/backups/recovery-key",
			loopback: true));
	}

	private static string? KeyId(JsonElement state)
	{
		return state.GetProperty("keyId").GetString();
	}

	private static bool Changed(JsonElement state)
	{
		return state.GetProperty("changedByRestore").GetBoolean();
	}
}
