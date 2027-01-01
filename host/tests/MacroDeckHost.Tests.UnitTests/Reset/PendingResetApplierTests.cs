using System.Text.Json;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.CompanionApp;
using MacroDeckHost.Infrastructure.Backups.Restore;
using MacroDeckHost.Infrastructure.Reset;
using MacroDeckHost.Infrastructure.Security.KeyRing;
using MacroDeckHost.Infrastructure.Security.KeyRing.KeyStore;
using MacroDeckHost.Tests.UnitTests.Security.KeyRing;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Reset;

[TestFixture]
public class PendingResetApplierTests
{
	private static readonly string[] _userFiles =
	[
		"database.db",
		"database.db-wal",
		"config/settings.json",
		"data/profiles/living-room.json",
		"keys/key-ring.xml",
		"plugins/example/plugin.dll",
		"resources/images/tile.png",
		"store/registry/index.json",
		"connect/avatar.png",
		"platform-tools/adb",
		"companion-app/companion.apk",
		"backups/restore-staging/staged.bin"
	];

	private static readonly string[] _keptFiles =
	[
		"backups/2026-01-01.mdbackup",
		"backups/store/objects/ab",
		"logs/host.log",
		"notes.txt",
		"bootstrapper/state.json"
	];

	private readonly Guid _resetId = Guid.NewGuid();
	private TestPaths _paths = null!;
	private FakeKekStore _store = null!;
	private List<Guid> _removedTokens = null!;

	[SetUp]
	public void SetUp()
	{
		_paths = new TestPaths();
		_paths.EnsureDirectoriesExist();
		_store = new FakeKekStore();
		_store.Seed([1, 2, 3]);
		_removedTokens = [];
		foreach (var file in _userFiles.Concat(_keptFiles))
		{
			Write(file, file);
		}
	}

	[TearDown]
	public void TearDown()
	{
		_paths.Cleanup();
	}

	[Test]
	public async Task Without_a_pending_reset_nothing_changes()
	{
		var outcome = await Apply();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(PendingResetOutcome.NothingPending));
			AssertInstallationIntact();
		});
	}

	[Test]
	public async Task A_reset_deletes_the_installation_and_its_keystore_entries()
	{
		var token = Guid.NewGuid();
		Request(token);

		var outcome = await Apply();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(PendingResetOutcome.Applied));
			Assert.That(_userFiles.Where(Exists), Is.Empty);
			Assert.That(_keptFiles.Where(Exists), Is.EqualTo(_keptFiles));
			Assert.That(_store.Deleted,
				Is.EquivalentTo(new[]
				{
					new KekStoreIdentity("Macro Deck", "old"),
					new KekStoreIdentity("Macro Deck", "old").ForStagedRestore()
				}));
			Assert.That(_removedTokens, Is.EqualTo(new[] { token }));
			Assert.That(Directory.Exists(_paths.ProfilesDirectory), Is.True);
			AssertNoResetLeftovers();
		});
	}

	[Test]
	public async Task The_new_installation_is_not_reset_again()
	{
		Request();
		await Apply();
		Write("database.db", "new");

		var outcome = await Apply();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(PendingResetOutcome.NothingPending));
			Assert.That(Read("database.db"), Is.EqualTo("new"));
		});
	}

	[Test]
	public async Task A_restore_staged_for_the_old_installation_is_dropped()
	{
		Write("backups/restore-staging/" + PendingRestoreDocument.FileName, "{}");
		Request();

		await Apply();

		Assert.That(StagedRestoreApplier.ApplyPending(_paths), Is.EqualTo(StagedRestoreOutcome.NothingPending));
	}

	[Test]
	public async Task A_keystore_that_cannot_delete_does_not_stop_the_reset()
	{
		_store.DeleteFails = true;
		Request(Guid.NewGuid());

		var outcome = await PendingResetApplier.ApplyPending(_paths,
			() => _store,
			_ => throw new InvalidOperationException("no shell"));

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(PendingResetOutcome.Applied));
			Assert.That(_userFiles.Where(Exists), Is.Empty);
		});
	}

	[Test]
	public async Task An_interrupted_reset_is_finished_over_folders_the_start_recreated()
	{
		Request();
		MoveAside("database.db");
		MoveAside("keys");
		_paths.EnsureDirectoriesExist();

		var outcome = await Apply();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(PendingResetOutcome.Applied));
			Assert.That(_userFiles.Where(Exists), Is.Empty);
			AssertNoResetLeftovers();
		});
	}

	[Test]
	[Platform(Exclude = "Win", Reason = "Windows has its own test with a held-open file")]
	public async Task A_reset_that_cannot_move_everything_puts_the_installation_back()
	{
		Request();
		MoveAside("keys");
		_paths.EnsureDirectoriesExist();
		using var blocked = new Blocked(_paths.PluginsDirectory);

		var outcome = await Apply();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(PendingResetOutcome.Failed));
			AssertInstallationIntact();
			AssertNoResetLeftovers();
		});
	}

	[Test]
	public async Task An_unreadable_request_changes_nothing()
	{
		Write(PendingResetDocument.FileName, "{ not json");

		var outcome = await Apply();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(PendingResetOutcome.Failed));
			AssertInstallationIntact();
			AssertNoResetLeftovers();
		});
	}

	[Test]
	public async Task An_unreadable_request_still_finishes_a_reset_that_had_begun()
	{
		MoveAside("database.db");
		Write(PendingResetDocument.FileName, "{ not json");

		var outcome = await Apply();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(PendingResetOutcome.Applied));
			Assert.That(_userFiles.Where(Exists), Is.Empty);
			AssertNoResetLeftovers();
		});
	}

	[Test]
	public async Task A_locked_data_directory_is_left_alone()
	{
		Request();
		await using var held = HoldLock();

		var outcome = await Apply();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(PendingResetOutcome.Locked));
			AssertInstallationIntact();
			Assert.That(File.Exists(PendingResetApplier.MarkerPath(_paths)), Is.True);
		});
	}

	[Test]
	public async Task A_locked_data_directory_stops_the_start_when_a_reset_had_begun()
	{
		Request();
		MoveAside("database.db");
		await using var held = HoldLock();

		await Assert.ThrowsAsync<IOException>(Apply);
	}

	[Test]
	public async Task Leftovers_of_a_finished_reset_are_removed_on_a_later_start()
	{
		MoveAside("plugins");
		var leftover = Directory.GetFiles(_paths.DataRootDirectory, "plugin.dll", SearchOption.AllDirectories).Single();
		File.SetAttributes(leftover, FileAttributes.ReadOnly);

		var outcome = await Apply();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(PendingResetOutcome.NothingPending));
			AssertNoResetLeftovers();
		});
	}

	[TestCase(KeyRingProtectionMode.Protected, true)]
	[TestCase(KeyRingProtectionMode.Unprotected, true)]
	[TestCase(KeyRingProtectionMode.Locked, false)]
	public void Only_a_locked_installation_keeps_its_pending_reset(KeyRingProtectionMode mode, bool discarded)
	{
		Request();

		Assert.Multiple(() =>
		{
			Assert.That(PendingResetApplier.DiscardUnlessLocked(_paths, mode), Is.EqualTo(discarded));
			Assert.That(File.Exists(PendingResetApplier.MarkerPath(_paths)), Is.Not.EqualTo(discarded));
		});
	}

	[Test]
	public void Every_place_the_host_stores_data_in_is_reset_or_deliberately_kept()
	{
		string[] kept = [_paths.DataRootDirectory, _paths.LogsDirectory, _paths.BackupsDirectory];
		var reset = PendingResetApplier.OwnedEntries
			.Concat(PendingResetApplier.OptionalEntries)
			.Select(entry => Path.Combine(_paths.DataRootDirectory, entry))
			.ToList();
		var missed = typeof(IMacroDeckPaths).GetProperties()
			.Select(property => (string)property.GetValue(_paths)!)
			.Append(Path.Combine(_paths.DataRootDirectory, CompanionAppService.DirectoryName))
			.Except(kept)
			.Where(path => !reset.Any(entry =>
				path == entry || path.StartsWith(entry + Path.DirectorySeparatorChar, StringComparison.Ordinal)));

		Assert.That(missed, Is.Empty);
	}

	private Task<PendingResetOutcome> Apply()
	{
		return PendingResetApplier.ApplyPending(_paths,
			() => _store,
			token =>
			{
				_removedTokens.Add(token);

				return Task.CompletedTask;
			});
	}

	private void Request(params Guid[] tokens)
	{
		File.WriteAllText(PendingResetApplier.MarkerPath(_paths),
			JsonSerializer.Serialize(new PendingResetDocument
				{
					ResetId = _resetId,
					KeystoreService = "Macro Deck",
					KeystoreAccount = "old",
					McpTokenIds = [.. tokens]
				},
				JsonSerializerOptions.Web));
	}

	private void MoveAside(string entry)
	{
		var target = Path.Combine(_paths.DataRootDirectory, ".reset-" + _resetId.ToString("N"), entry);
		Directory.CreateDirectory(Path.GetDirectoryName(target)!);
		Directory.Move(Path.Combine(_paths.DataRootDirectory, entry), target);
	}

	private FileStream HoldLock()
	{
		return new FileStream(Path.Combine(_paths.DataRootDirectory, "restore.lock"),
			FileMode.OpenOrCreate,
			FileAccess.ReadWrite,
			FileShare.None);
	}

	private void AssertInstallationIntact()
	{
		Assert.That(_userFiles.Concat(_keptFiles).Where(file => !Exists(file) || Read(file) != file), Is.Empty);
		Assert.That(_store.Deleted, Is.Empty);
	}

	private void AssertNoResetLeftovers()
	{
		Assert.That(Directory.GetDirectories(_paths.DataRootDirectory, ".reset-*"), Is.Empty);
		Assert.That(File.Exists(PendingResetApplier.MarkerPath(_paths)), Is.False);
	}

	private void Write(string relative, string content)
	{
		var path = Path.Combine(_paths.DataRootDirectory, relative);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, content);
	}

	private string Read(string relative)
	{
		return File.ReadAllText(Path.Combine(_paths.DataRootDirectory, relative));
	}

	private bool Exists(string relative)
	{
		return File.Exists(Path.Combine(_paths.DataRootDirectory, relative));
	}

	// Moving a directory to another parent needs write permission on the directory itself.
	private sealed class Blocked : IDisposable
	{
		private readonly string _directory;

		public Blocked(string directory)
		{
			_directory = directory;
			if (!OperatingSystem.IsWindows())
			{
				File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserExecute);
			}
		}

		public void Dispose()
		{
			if (!OperatingSystem.IsWindows())
			{
				File.SetUnixFileMode(_directory,
					UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
			}
		}
	}
}
