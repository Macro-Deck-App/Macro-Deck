using MacroDeckHost.Application.Notifications;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Security.KeyRing;
using MacroDeckHost.Infrastructure.Notifications;
using MacroDeckHost.Infrastructure.Security.KeyRing;
using MacroDeckHost.Infrastructure.Security.KeyRing.Crypto;
using MacroDeckHost.Infrastructure.Security.KeyRing.KeyStore;
using MacroDeckHost.Tests.UnitTests.Security.KeyRing;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Notifications;

[TestFixture]
[NonParallelizable]
public class KeyRingReminderNotifierTests
{
	private static readonly KekStoreIdentity _identity = new("Macro Deck Tests", "key-ring-kek");

	private string _dataDir = null!;
	private string? _previousDataDir;
	private MacroDeckPaths _paths = null!;
	private FakeKekStore _store = null!;
	private UserNotificationStore _notifications = null!;

	[SetUp]
	public void SetUp()
	{
		_dataDir = Path.Combine(Path.GetTempPath(), "macro-deck-tests", Guid.NewGuid().ToString("N"));
		_previousDataDir = Environment.GetEnvironmentVariable("MACRODECK_DATA_DIR");
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _dataDir);

		_paths = new MacroDeckPaths();
		_paths.EnsureDirectoriesExist();
		_store = new FakeKekStore();
		_notifications = new UserNotificationStore();
	}

	[TearDown]
	public void TearDown()
	{
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _previousDataDir);
		if (Directory.Exists(_dataDir))
		{
			Directory.Delete(_dataDir, true);
		}
	}

	[Test]
	public async Task An_unsaved_recovery_key_raises_a_reminder_that_opens_the_backup_settings()
	{
		using var keyRing = KeyRing(false);

		await Notifier(keyRing).RemindIfUnprotected();

		var reminder = _notifications.Snapshot().Single();
		Assert.Multiple(() =>
		{
			Assert.That(reminder.Severity, Is.EqualTo(UserNotificationSeverity.Warning));
			Assert.That(reminder.Kind, Is.EqualTo(UserNotificationKind.Security));
			Assert.That(reminder.Title, Is.EqualTo("Save your recovery key"));
			Assert.That(reminder.Message, Does.Contain("copy of the data folder"));
			Assert.That(reminder.Action?.Kind, Is.EqualTo(UserNotificationActionKind.OpenBackupSettings));
		});
	}

	[Test]
	public async Task A_portable_installation_is_not_reminded()
	{
		using var keyRing = KeyRing(true);

		await Notifier(keyRing).RemindIfUnprotected();

		Assert.That(_notifications.Snapshot(), Is.Empty);
	}

	[Test]
	public async Task An_installation_without_a_keystore_is_not_reminded()
	{
		_store.Availability = new KekStoreAvailability(false, "libsecret is not installed");
		using var keyRing = KeyRing(false);

		await Notifier(keyRing).RemindIfUnprotected();

		Assert.That(_notifications.Snapshot(), Is.Empty);
	}

	[Test]
	public async Task A_protected_key_ring_is_not_reminded()
	{
		using var keyRing = KeyRing(false);
		var protection = await keyRing.EnsureProtected(KeyRingKeyDerivation.CreateKek());
		Assert.That(protection.Success, Is.True);
		Assert.That(keyRing.Status.State, Is.EqualTo(KeyRingProtectionState.Protected));

		await Notifier(keyRing).RemindIfUnprotected();

		Assert.That(_notifications.Snapshot(), Is.Empty);
	}

	private KeyRingProtectionService KeyRing(bool portable)
	{
		var plan = KeyRingProtectionPlanner.Resolve(_paths.KeysDirectory,
			_store,
			_identity,
			false,
			portable,
			TimeSpan.FromSeconds(10),
			out _);

		return new KeyRingProtectionService(_paths,
			_store,
			_identity,
			new KeyRingKekHolder(),
			plan,
			portable,
			TimeProvider.System,
			Log.Logger);
	}

	private KeyRingReminderNotifier Notifier(IKeyRingProtectionService keyRing)
	{
		return new KeyRingReminderNotifier(keyRing,
			_notifications,
			TestLocalization.Preferences,
			TestLocalization.Resolver);
	}
}
