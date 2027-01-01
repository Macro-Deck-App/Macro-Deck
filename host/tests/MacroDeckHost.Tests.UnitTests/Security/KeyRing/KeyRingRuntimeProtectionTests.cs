using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Security.KeyRing;
using MacroDeckHost.Infrastructure.Backups.Crypto;
using MacroDeckHost.Infrastructure.Security.KeyRing;
using MacroDeckHost.Infrastructure.Security.KeyRing.Escrow;
using MacroDeckHost.Infrastructure.Security.KeyRing.KeyStore;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Security.KeyRing;

[TestFixture]
[NonParallelizable]
public class KeyRingRuntimeProtectionTests
{
	private const string Purpose = "MacroDeck.Secrets";

	private static readonly KekStoreIdentity _identity = new("Macro Deck Tests", "key-ring-kek");

	private readonly byte[] _recoveryKey = RandomNumberGenerator.GetBytes(BackupKeyDerivation.RecoveryKeyBytes);

	private string _dataDir = null!;
	private string? _previousDataDir;
	private MacroDeckPaths _paths = null!;
	private FakeKekStore _store = null!;
	private KeyRingKekHolder _holder = null!;
	private KeyRingProtectionService _keyRing = null!;

	[SetUp]
	public void SetUp()
	{
		_dataDir = Path.Combine(Path.GetTempPath(), "macro-deck-tests", Guid.NewGuid().ToString("N"));
		_previousDataDir = Environment.GetEnvironmentVariable("MACRODECK_DATA_DIR");
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _dataDir);

		_paths = new MacroDeckPaths();
		_paths.EnsureDirectoriesExist();
		_store = new FakeKekStore();
		_holder = new KeyRingKekHolder();
		_keyRing = new KeyRingProtectionService(_paths,
			_store,
			_identity,
			_holder,
			ResolvePlan(),
			false,
			TimeProvider.System,
			Log.Logger);
	}

	[TearDown]
	public void TearDown()
	{
		_keyRing.Dispose();
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _previousDataDir);
		if (Directory.Exists(_dataDir))
		{
			Directory.Delete(_dataDir, true);
		}
	}

	[Test]
	public async Task A_running_key_manager_wraps_the_keys_it_creates_after_the_ring_was_protected()
	{
		await using var services = BuildServices();
		var before = Protect(services.GetRequiredService<IDataProtectionProvider>(), "before");

		var result = await _keyRing.EnsureProtected(_recoveryKey);
		Assert.That(result.Success, Is.True);
		var after = await ProtectWithNewKey(services, before, "after");

		Assert.Multiple(() =>
		{
			Assert.That(KeyFiles(), Has.Count.EqualTo(2), "the test did not actually rotate");
			Assert.That(KeyFiles(), Is.All.EqualTo(KeyRingFileProtection.KeyEncryptionKey));
			AssertReadableAfterRestart((before, "before"), (after, "after"));
		});
	}

	[Test]
	public async Task The_provider_built_before_the_container_wraps_the_keys_it_creates_too()
	{
		var provider = DataProtectionProvider.Create(new DirectoryInfo(_paths.KeysDirectory),
			builder =>
			{
				builder.SetApplicationName("MacroDeck");
				KeyRingDataProtection.Configure(builder, _holder, KeyRingProtectionMode.Unprotected);
			});

		var result = await _keyRing.EnsureProtected(_recoveryKey);
		Assert.That(result.Success, Is.True);
		var payload = Protect(provider, "first");

		Assert.Multiple(() =>
		{
			Assert.That(KeyFiles(), Is.EqualTo(new[] { KeyRingFileProtection.KeyEncryptionKey }));
			AssertReadableAfterRestart((payload, "first"));
		});
	}

	[Test]
	public async Task A_key_being_written_while_the_ring_is_protected_does_not_stay_readable()
	{
		using var repository = new PausingRepository(_paths.KeysDirectory);
		await using var services = BuildServices(repository);
		var keyManager = services.GetRequiredService<IKeyManager>();

		var creating = Task.Run(()
			=> keyManager.CreateNewKey(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(90)));
		Assert.That(repository.Entered.Wait(TimeSpan.FromSeconds(10)), Is.True);

		var protecting = Task.Run(() => _keyRing.EnsureProtected(_recoveryKey));
		await Task.WhenAny(protecting, Task.Delay(TimeSpan.FromMilliseconds(500)));
		repository.Release.Set();
		await creating.WaitAsync(TimeSpan.FromSeconds(10));
		var result = await protecting.WaitAsync(TimeSpan.FromSeconds(10));

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(KeyFiles(), Is.EqualTo(new[] { KeyRingFileProtection.KeyEncryptionKey }));
		});
	}

	[Test]
	public async Task A_key_encryption_key_that_could_not_be_stored_wraps_nothing()
	{
		await using var services = BuildServices();
		var before = Protect(services.GetRequiredService<IDataProtectionProvider>(), "before");
		_store.WriteFails = true;

		var result = await _keyRing.EnsureProtected(_recoveryKey);
		var after = await ProtectWithNewKey(services, before, "after");

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(KeyRingProtectionError.KeystoreUnavailable));
			Assert.That(KeyFiles(), Has.Count.EqualTo(2));
			Assert.That(KeyFiles(), Is.All.EqualTo(KeyRingFileProtection.Plaintext));
			Assert.That(KekEscrowStore.Exists(_paths.KeysDirectory), Is.False);
			AssertReadableAfterRestart((before, "before"), (after, "after"));
		});
	}

	[Test]
	public async Task A_migration_that_failed_halfway_still_wraps_new_keys_and_loses_none()
	{
		await using var services = BuildServices();
		var before = Protect(services.GetRequiredService<IDataProtectionProvider>(), "before");
		var blocker = Directory.GetFiles(_paths.KeysDirectory, KeyRingFileInspector.KeyFilePattern).Single() + ".tmp";
		Directory.CreateDirectory(blocker);

		var result = await _keyRing.EnsureProtected(_recoveryKey);
		var after = await ProtectWithNewKey(services, before, "after");

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(KeyRingProtectionError.MigrationFailed));
			Assert.That(KeyFiles(),
				Is.EquivalentTo(new[] { KeyRingFileProtection.Plaintext, KeyRingFileProtection.KeyEncryptionKey }));
			AssertReadableAfterRestart((before, "before"), (after, "after"));
		});

		Directory.Delete(blocker);
		var retried = await _keyRing.EnsureProtected(_recoveryKey);

		Assert.Multiple(() =>
		{
			Assert.That(retried.Success, Is.True);
			Assert.That(KeyFiles(), Is.All.EqualTo(KeyRingFileProtection.KeyEncryptionKey));
			AssertReadableAfterRestart((before, "before"), (after, "after"));
		});
	}

	[Test]
	public async Task A_keystore_that_stops_answering_does_not_cost_a_protected_ring_its_escrow()
	{
		await using var services = BuildServices();
		Protect(services.GetRequiredService<IDataProtectionProvider>(), "before");
		await _keyRing.EnsureProtected(_recoveryKey);
		var kek = _store.Stored!;
		_store.WriteFails = true;

		var result = await _keyRing.EnsureProtected(_recoveryKey);

		// Read before the status is, which would bring a deleted escrow back from its backup copy.
		var escrowed = new KekEscrowStore(Log.Logger, TimeProvider.System)
			.TryOpen(_paths.KeysDirectory, _recoveryKey)
			.Kek;

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(KeyRingProtectionError.KeystoreUnavailable));
			Assert.That(escrowed, Is.EqualTo(kek));
			Assert.That(_keyRing.Status.State, Is.EqualTo(KeyRingProtectionState.Protected));
		});
	}

	private ServiceProvider BuildServices(IXmlRepository? repository = null)
	{
		var services = new ServiceCollection();
		var builder = services.AddDataProtection()
			.PersistKeysToFileSystem(new DirectoryInfo(_paths.KeysDirectory))
			.SetApplicationName("MacroDeck");
		if (repository is not null)
		{
			services.Configure<KeyManagementOptions>(options => options.XmlRepository = repository);
		}

		KeyRingDataProtection.Configure(builder, _holder, KeyRingProtectionMode.Unprotected);

		return services.BuildServiceProvider();
	}

	// Data Protection keeps answering with its cached ring while it picks up the new key in the background.
	private static async Task<byte[]> ProtectWithNewKey(ServiceProvider services, byte[] previousPayload, string value)
	{
		var keyManager = services.GetRequiredService<IKeyManager>();
		keyManager.RevokeKey(KeyIdOf(previousPayload));
		var created = keyManager.CreateNewKey(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(90));

		for (var attempt = 0; attempt < 500; attempt++)
		{
			var payload = Protect(services.GetRequiredService<IDataProtectionProvider>(), value);
			if (KeyIdOf(payload) == created.KeyId)
			{
				return payload;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(20));
		}

		throw new AssertionException("The key manager never used the new key.");
	}

	private static byte[] Protect(IDataProtectionProvider provider, string value)
	{
		return provider.CreateProtector(Purpose).Protect(Encoding.UTF8.GetBytes(value));
	}

	private static Guid KeyIdOf(byte[] payload)
	{
		return new Guid(payload.AsSpan(4, 16));
	}

	private void AssertReadableAfterRestart(params (byte[] Payload, string Value)[] secrets)
	{
		var plan = ResolvePlan();
		Assert.That(plan.Mode, Is.Not.EqualTo(KeyRingProtectionMode.Locked));

		var holder = new KeyRingKekHolder();
		if (plan.Kek is not null)
		{
			holder.Set(plan.Kek);
		}

		var services = new ServiceCollection();
		var builder = services.AddDataProtection()
			.PersistKeysToFileSystem(new DirectoryInfo(_paths.KeysDirectory))
			.SetApplicationName("MacroDeck")
			.DisableAutomaticKeyGeneration();
		KeyRingDataProtection.Configure(builder, holder, plan.Mode);
		using var provider = services.BuildServiceProvider();
		var protector = (IPersistedDataProtector)provider.GetRequiredService<IDataProtectionProvider>()
			.CreateProtector(Purpose);

		foreach (var (payload, value) in secrets)
		{
			var opened = protector.DangerousUnprotect(payload, true, out _, out _);

			Assert.That(Encoding.UTF8.GetString(opened), Is.EqualTo(value));
		}
	}

	private KeyRingProtectionPlan ResolvePlan()
	{
		return KeyRingProtectionPlanner.Resolve(_paths.KeysDirectory,
			_store,
			_identity,
			false,
			false,
			TimeSpan.FromSeconds(10),
			out _);
	}

	private List<KeyRingFileProtection> KeyFiles()
	{
		return [.. KeyRingFileInspector.InspectDirectory(_paths.KeysDirectory).Select(state => state.Protection)];
	}

	private sealed class PausingRepository : FileSystemXmlRepository, IDisposable
	{
		public PausingRepository(string directory)
			: base(new DirectoryInfo(directory), NullLoggerFactory.Instance)
		{
		}

		public ManualResetEventSlim Entered { get; } = new();

		public ManualResetEventSlim Release { get; } = new();

		public override void StoreElement(XElement element, string friendlyName)
		{
			Entered.Set();
			if (!Release.Wait(TimeSpan.FromSeconds(10)))
			{
				throw new TimeoutException("The key write was never released.");
			}

			base.StoreElement(element, friendlyName);
		}

		public void Dispose()
		{
			Entered.Dispose();
			Release.Dispose();
		}
	}
}
