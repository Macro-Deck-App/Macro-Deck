using MacroDeckHost.Application.Notifications;
using MacroDeckHost.Application.Security.KeyRing;
using MacroDeckHost.Infrastructure.BackgroundServices;
using MacroDeckHost.Infrastructure.Security.KeyRing;
using MacroDeckHost.Infrastructure.Security.KeyRing.KeyStore;
using MacroDeckHost.Tests.UnitTests.Security.KeyRing;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Tests.UnitTests.Api;

[TestFixture]
[NonParallelizable]
public class KeyRingReminderStartTests
{
	[TearDown]
	public void TearDown()
	{
		SetKeyRing(KeyRingUnprotectedReason.None, new NullKekStore("reset"));
	}

	[Test]
	public async Task A_host_started_without_a_saved_recovery_key_shows_the_reminder()
	{
		SetKeyRing(KeyRingUnprotectedReason.RecoveryKeyNotExported, new FakeKekStore());

		await using var host = await InProcessHost.StartAsync(hostedServices:
			[typeof(RestoreFailureBackgroundService)]);
		var notifications = host.Services.GetRequiredService<IUserNotificationStore>();

		Assert.That(() => notifications.Snapshot().Select(item => item.Action?.Kind),
			Has.Member(UserNotificationActionKind.OpenBackupSettings).After(10_000, 50));
	}

	private static void SetKeyRing(KeyRingUnprotectedReason reason, IKekStore store)
	{
		KeyRingStartupState.Set(new KeyRingProtectionPlan(KeyRingProtectionMode.Unprotected,
				KeyRingLockReason.None,
				reason,
				KeyRingBackend.None,
				false,
				null,
				null,
				null,
				false),
			new KeyRingKekHolder(),
			store,
			new KekStoreIdentity("Macro Deck Tests", "key-ring-kek"),
			false,
			null);
	}
}
