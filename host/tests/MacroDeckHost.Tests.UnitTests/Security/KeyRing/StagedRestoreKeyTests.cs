using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Security.KeyRing;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups.Restore;
using MacroDeckHost.Infrastructure.Persistence;
using MacroDeckHost.Infrastructure.Security.KeyRing;
using MacroDeckHost.Infrastructure.Security.KeyRing.Crypto;
using MacroDeckHost.Infrastructure.Security.KeyRing.Escrow;
using MacroDeckHost.Infrastructure.Security.KeyRing.KeyStore;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Security.KeyRing;

/// <summary>
/// Whatever happens to a staged restore, the stored key has to open the key ring that is on disk.
/// </summary>
[TestFixture]
public class StagedRestoreKeyTests
{
	private static readonly KekStoreIdentity _identity = new("Macro Deck Tests", "key-ring-kek");
	private static readonly byte[] _recoveryKey = RandomNumberGenerator.GetBytes(32);

	private TestPaths _paths = null!;
	private FakeKekStore _store = null!;
	private byte[] _localKek = null!;
	private byte[] _archiveKek = null!;

	[SetUp]
	public void SetUp()
	{
		_paths = new TestPaths();
		_paths.EnsureDirectoriesExist();
		_store = new FakeKekStore();
		_localKek = KeyRingKeyDerivation.CreateKek();
		_archiveKek = KeyRingKeyDerivation.CreateKek();
		WriteRing(_paths.KeysDirectory, _localKek);
		_store.Seed(_localKek);
	}

	[TearDown]
	public void TearDown()
	{
		_paths.Cleanup();
	}

	[Test]
	public async Task An_applied_restore_starts_unlocked_and_its_key_becomes_the_stored_one()
	{
		await StageRestore();
		var beforeRestart = _store.Stored;

		var plan = Start();

		Assert.Multiple(() =>
		{
			Assert.That(beforeRestart, Is.EqualTo(_localKek), "nothing was restored yet");
			AssertOpened(plan, _archiveKek);
			Assert.That(_store.Stored, Is.EqualTo(_archiveKek));
			Assert.That(_store.StagedRestore, Is.Null);
		});
	}

	[Test]
	public async Task A_start_cut_off_right_after_the_restore_was_applied_is_made_up_for_by_the_next_one()
	{
		await StageRestore();
		StagedRestoreApplier.ApplyPending(_paths);

		var plan = Start();

		Assert.Multiple(() =>
		{
			AssertOpened(plan, _archiveKek);
			Assert.That(_store.Stored, Is.EqualTo(_archiveKek));
			Assert.That(_store.StagedRestore, Is.Null);
		});
	}

	[Test]
	public async Task A_restore_that_is_not_applied_leaves_the_installation_unlocked_with_its_own_key()
	{
		var document = await StageRestore();
		File.WriteAllText(Directory.GetFiles(Path.Combine(document.ApplyDirectory, "keys")).First(), "damaged");

		var plan = Start();

		Assert.Multiple(() =>
		{
			AssertOpened(plan, _localKek);
			Assert.That(_store.Stored, Is.EqualTo(_localKek));
			Assert.That(_store.StagedRestore, Is.Null);
		});
	}

	[Test]
	public async Task A_keystore_that_was_silent_at_the_first_start_still_opens_the_restored_key_ring_later()
	{
		await StageRestore();
		_store.ReadOverride = KekStoreStatus.Unavailable;
		var silent = Start();
		_store.ReadOverride = null;
		using var keyRing = Service(silent);

		var retried = await keyRing.RetryKeystore();
		var plan = Start();

		Assert.Multiple(() =>
		{
			Assert.That(silent.LockReason, Is.EqualTo(KeyRingLockReason.KeystoreUnavailable));
			Assert.That(retried, Is.EqualTo(KeyRingKeystoreRetryOutcome.Recovered));
			AssertOpened(plan, _archiveKek);
			Assert.That(_store.Stored, Is.EqualTo(_archiveKek));
		});
	}

	[Test]
	public async Task A_restored_key_the_keystore_cannot_hand_out_now_is_asked_for_again_instead_of_called_wrong()
	{
		await StageRestore();
		_store.StagedUnavailable = true;
		var silent = Start();
		_store.StagedUnavailable = false;

		var plan = Start();

		Assert.Multiple(() =>
		{
			Assert.That(silent.LockReason, Is.EqualTo(KeyRingLockReason.KeystoreUnavailable));
			AssertOpened(plan, _archiveKek);
		});
	}

	[Test]
	public async Task A_restored_key_that_cannot_be_put_in_place_is_kept_for_the_next_start()
	{
		await StageRestore();
		_store.WriteFails = true;
		var first = Start();
		_store.WriteFails = false;

		var second = Start();

		Assert.Multiple(() =>
		{
			AssertOpened(first, _archiveKek);
			AssertOpened(second, _archiveKek);
			Assert.That(_store.Stored, Is.EqualTo(_archiveKek));
			Assert.That(_store.StagedRestore, Is.Null);
		});
	}

	[TestCase(true)]
	[TestCase(false)]
	public async Task A_second_restore_that_is_cancelled_keeps_the_key_the_first_one_left_behind(bool keystoreRecovered)
	{
		await StageRestore();
		_store.WriteFails = true;
		var first = Start();
		_store.WriteFails = !keystoreRecovered;
		using (var keyRing = Service(first))
		{
			await keyRing.StageRestoredKek(KeyRingKeyDerivation.CreateKek());
			await keyRing.DiscardRestoredKek();
		}

		_store.WriteFails = false;

		var next = Start();

		AssertOpened(next, _archiveKek);
	}

	[Test]
	public async Task While_a_rollback_is_unfinished_the_key_of_the_previous_key_ring_is_never_replaced()
	{
		var document = await StageRestore();
		File.WriteAllText(Path.Combine(document.StagingDirectory, "journal.json"), "{}");
		Directory.Delete(_paths.KeysDirectory, true);
		WriteRing(_paths.KeysDirectory, _archiveKek);
		new KekEscrowStore(Log.Logger, TimeProvider.System).AddWrap(_paths.KeysDirectory, _archiveKek, _recoveryKey);

		var plan = Resolve(StagedRestoreOutcome.RollbackIncomplete);
		var kept = _store.StagedRestore;
		_store.Delete(_identity.ForStagedRestore());
		using var keyRing = Service(Resolve(StagedRestoreOutcome.RollbackIncomplete));
		var unlocked = await keyRing.Unlock(_recoveryKey);

		Assert.Multiple(() =>
		{
			AssertOpened(plan, _archiveKek);
			Assert.That(kept, Is.EqualTo(_archiveKek));
			Assert.That(unlocked.Success, Is.True);
			Assert.That(_store.StagedRestore, Is.EqualTo(_archiveKek));
			Assert.That(_store.Stored, Is.EqualTo(_localKek));
		});
	}

	[Test]
	public void A_start_without_a_restore_does_not_ask_the_keystore_for_one()
	{
		var plan = Start();

		Assert.Multiple(() =>
		{
			AssertOpened(plan, _localKek);
			Assert.That(_store.StagedCalls, Is.Zero);
		});
	}

	private KeyRingProtectionPlan Start()
	{
		return Resolve(StagedRestoreApplier.ApplyPending(_paths));
	}

	private KeyRingProtectionPlan Resolve(StagedRestoreOutcome outcome)
	{
		var plan = KeyRingProtectionPlanner.Resolve(_paths.KeysDirectory,
			_store,
			_identity,
			true,
			false,
			TimeSpan.FromSeconds(10),
			out _);
		StagedKek.Settle(_paths, _store, _identity, plan, outcome, TimeSpan.FromSeconds(10));

		return plan;
	}

	private KeyRingProtectionService Service(KeyRingProtectionPlan plan)
	{
		return new KeyRingProtectionService(_paths,
			_store,
			_identity,
			new KeyRingKekHolder(),
			plan,
			false,
			TimeProvider.System,
			Log.Logger);
	}

	private async Task<PendingRestoreDocument> StageRestore()
	{
		var staging = Path.Combine(_paths.RestoreStagingDirectory, Guid.NewGuid().ToString("N"));
		var apply = Path.Combine(staging, "apply");
		var keys = Path.Combine(apply, "keys");
		WriteRing(keys, _archiveKek);

		var document = new PendingRestoreDocument
		{
			RestoreId = Guid.NewGuid(),
			BackupId = Guid.NewGuid(),
			Components = [BackupComponentGroup.Integrations],
			StagingDirectory = staging,
			ApplyDirectory = apply,
			Files =
			[
				.. Directory.GetFiles(keys)
					.Select(path => new PendingRestoreFile
					{
						RelativePath = "keys/" + Path.GetFileName(path),
						Sha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))),
						Component = BackupComponentGroup.Integrations
					})
			]
		};

		using (var keyRing = Service(Resolve(StagedRestoreOutcome.NothingPending)))
		{
			await keyRing.StageRestoredKek(_archiveKek);
		}

		File.WriteAllBytes(Path.Combine(_paths.RestoreStagingDirectory, PendingRestoreDocument.FileName),
			JsonSerializer.SerializeToUtf8Bytes(document, PersistenceJsonOptions.Default));

		return document;
	}

	private static void AssertOpened(KeyRingProtectionPlan plan, byte[] kek)
	{
		Assert.That(plan.Mode, Is.EqualTo(KeyRingProtectionMode.Protected), plan.LockReason.ToString());
		Assert.That(plan.Kek, Is.EqualTo(kek));
	}

	private static void WriteRing(string keysDirectory, byte[] kek)
	{
		Directory.CreateDirectory(keysDirectory);
		var services = new ServiceCollection();
		var builder = services.AddDataProtection()
			.PersistKeysToFileSystem(new DirectoryInfo(keysDirectory))
			.SetApplicationName("MacroDeck");
		var holder = new KeyRingKekHolder();
		KeyRingDataProtection.Configure(builder, holder, KeyRingProtectionMode.Unprotected);

		using (var provider = services.BuildServiceProvider())
		{
			provider.GetRequiredService<IDataProtectionProvider>()
				.CreateProtector("MacroDeck.Secrets")
				.Protect(Encoding.UTF8.GetBytes("seed"));
		}

		holder.Set(kek);
		new KeyRingMigrator(Log.Logger).Migrate(keysDirectory,
			new KeyRingXmlEncryptor(holder),
			new KeyRingXmlDecryptor(holder));
	}
}
