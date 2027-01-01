using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Lifecycle;
using MacroDeckHost.Application.Reset;
using MacroDeckHost.Application.Security.KeyRing;
using MacroDeckHost.Application.Ui.Handlers;
using MacroDeckHost.Application.Ui.Transport.Messages.Security;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Reset;
using MacroDeckHost.Infrastructure.Security.KeyRing;
using MacroDeckHost.Infrastructure.Security.KeyRing.Crypto;
using MacroDeckHost.Infrastructure.Security.KeyRing.KeyStore;
using MacroDeckHost.Tests.UnitTests.Security.KeyRing;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Reset;

[TestFixture]
public class InstallationResetServiceTests
{
	private readonly KekStoreIdentity _identity = new("Macro Deck Tests", "key-ring-kek");
	private TestPaths _paths = null!;
	private FakeKekStore _store = null!;
	private ServiceProvider _services = null!;
	private KeyRingProtectionService _keyRing = null!;

	[SetUp]
	public void SetUp()
	{
		_paths = new TestPaths();
		_paths.EnsureDirectoriesExist();
		_store = new FakeKekStore();
		_services = new ServiceCollection().BuildServiceProvider();
		_keyRing = KeyRing(KeyRingProtectionMode.Locked);
	}

	[TearDown]
	public void TearDown()
	{
		_keyRing.Dispose();
		_services.Dispose();
		_paths.Cleanup();
	}

	[Test]
	public async Task A_requested_reset_wipes_the_installation_on_the_next_start_only()
	{
		File.WriteAllText(_paths.DatabasePath, "old");
		using var service = Service(_keyRing);

		var result = await service.Request();
		var beforeRestart = File.Exists(_paths.DatabasePath);
		var outcome = await NextStart();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(beforeRestart, Is.True);
			Assert.That(outcome, Is.EqualTo(PendingResetOutcome.Applied));
			Assert.That(File.Exists(_paths.DatabasePath), Is.False);
			Assert.That(_store.Deleted, Is.EquivalentTo(new[] { _identity, _identity.ForStagedRestore() }));
		});
	}

	[Test]
	public async Task An_installation_that_is_not_locked_cannot_be_reset()
	{
		using var keyRing = KeyRing(KeyRingProtectionMode.Protected);
		using var service = Service(keyRing);

		var result = await service.Request();

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(InstallationResetError.NotLocked));
			Assert.That(service.Pending, Is.False);
		});
	}

	[Test]
	public async Task An_unlock_after_the_request_keeps_the_data_on_the_next_start()
	{
		File.WriteAllText(_paths.DatabasePath, "old");
		using var service = Service(_keyRing);
		await service.Request();

		await Unlock(service);
		var outcome = await NextStart();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(PendingResetOutcome.NothingPending));
			Assert.That(File.ReadAllText(_paths.DatabasePath), Is.EqualTo("old"));
		});
	}

	[Test]
	public async Task A_reset_that_cannot_be_withdrawn_blocks_the_unlock()
	{
		var response = await Unlock(new FakeInstallationResetService { Pending = true, WithdrawFails = true });

		Assert.Multiple(() =>
		{
			Assert.That(response.Success, Is.False);
			Assert.That(response.Error!.Code, Is.EqualTo("ResetPending"));
			Assert.That(_store.Writes, Is.Zero);
		});
	}

	private async Task<UnlockKeyRingResponse> Unlock(IInstallationResetService reset)
	{
		var key = new byte[32];
		var checksum = new byte[BackupRecoveryKeyFormat.ChecksumBytes];
		BackupRecoveryKeyFormat.DeriveChecksum(key, checksum);
		var handler = new UnlockKeyRingRequestMessageHandler(_keyRing, new NoRestart(), reset);

		return await handler.Handle(new UnlockKeyRingRequest
				{ RecoveryKey = BackupRecoveryKeyFormat.Format(key, checksum) },
			CancellationToken.None);
	}

	private Task<PendingResetOutcome> NextStart()
	{
		return PendingResetApplier.ApplyPending(_paths, () => _store, _ => Task.CompletedTask);
	}

	private InstallationResetService Service(KeyRingProtectionService keyRing)
	{
		return new InstallationResetService(_paths,
			keyRing,
			_identity,
			_services.GetRequiredService<IServiceScopeFactory>(),
			Log.Logger);
	}

	private KeyRingProtectionService KeyRing(KeyRingProtectionMode mode)
	{
		return new KeyRingProtectionService(_paths,
			_store,
			_identity,
			new KeyRingKekHolder(),
			new KeyRingProtectionPlan(mode,
				mode == KeyRingProtectionMode.Locked ? KeyRingLockReason.KeystoreEntryMissing : KeyRingLockReason.None,
				KeyRingUnprotectedReason.None,
				_store.Backend,
				true,
				null,
				null,
				KeyRingKeyDerivation.DeriveKekId(KeyRingKeyDerivation.CreateKek()),
				false),
			false,
			TimeProvider.System,
			Log.Logger);
	}

	private sealed class NoRestart : IApplicationRestartService
	{
		public RestartAvailability Availability => new(false, "no shell");

		public bool RestartRequested => false;

		public Result<RestartError> Request(string reason)
		{
			return Result.Fail(RestartError.NotSupported);
		}
	}
}
