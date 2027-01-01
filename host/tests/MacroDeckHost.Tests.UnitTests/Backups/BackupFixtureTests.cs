using System.Security.Cryptography;
using System.Text.Json;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Persistence;
using MacroDeckHost.Tests.UnitTests.Backups.Reference;

namespace MacroDeckHost.Tests.UnitTests.Backups;

// The fixtures were written by the backup code SecureSnapshot.NET replaced and stand for the backups
// users already have: never regenerate them.
[TestFixture]
public class BackupFixtureTests
{
	private static readonly string _fixtures = Path.Combine(TestContext.CurrentContext.TestDirectory,
		"Backups",
		"Fixtures");

	private static readonly Guid _installationId = Guid.Parse("7d0c2b1e-5a3f-4c58-9a51-0d6c8f1e2a34");

	private BackupStoreHarness _harness = null!;
	private Expected _expected = null!;

	[SetUp]
	public void SetUp()
	{
		_expected = JsonSerializer.Deserialize<Expected>(File.ReadAllText(Path.Combine(_fixtures, "expected.json")),
			JsonSerializerOptions.Web)!;
		_harness = new BackupStoreHarness { InstallationId = _installationId };
		_harness.Keys.Use([.. Enumerable.Range(0, BackupRecoveryKeys.KeyBytes).Select(value => (byte)value)]);
	}

	[TearDown]
	public void TearDown()
	{
		_harness.Dispose();
	}

	[Test]
	public void The_recovery_key_id_and_text_are_what_users_saved()
	{
		var key = _harness.Keys.Current;
		var parsed = BackupRecoveryKeys.TryParse(_expected.RecoveryKey.Export, out var imported);

		Assert.Multiple(() =>
		{
			Assert.That(BackupRecoveryKeys.IdOf(key), Is.EqualTo(_expected.RecoveryKey.Id));
			Assert.That(BackupRecoveryKeys.Export(key), Is.EqualTo(_expected.RecoveryKey.Export));
			Assert.That(parsed, Is.True);
			Assert.That(imported, Is.EqualTo(key));
		});
	}

	[Test]
	public async Task Existing_backups_are_listed_verified_and_read_back_byte_for_byte()
	{
		CopyStore();

		var listed = (await _harness.Catalog.List()).OrderBy(backup => backup.CreatedAt).ToList();
		Assert.That(listed.Select(backup => backup.BackupId),
			Is.EquivalentTo(new[] { _expected.First.BackupId, _expected.Second.BackupId }));
		var first = listed.Single(backup => backup.BackupId == _expected.First.BackupId);
		var second = listed.Single(backup => backup.BackupId == _expected.Second.BackupId);
		var firstFiles = await Read(first);
		var secondFiles = await Read(second);
		var firstVerified = await _harness.Service.Verify(first.BackupId, null);
		var secondVerified = await _harness.Service.Verify(second.BackupId, null);

		Assert.Multiple(() =>
		{
			Assert.That(listed.Select(backup => backup.DecryptableLocally), Is.All.True);
			Assert.That(listed.Select(backup => backup.FromAnotherInstallation), Is.All.False);
			Assert.That(firstFiles.Files, Is.EquivalentTo(_expected.First.Files));
			Assert.That(firstFiles.Skipped, Is.EqualTo(new[] { ("plugins/locked.dll", "The file is in use.") }));
			Assert.That(secondFiles.Files, Is.EquivalentTo(_expected.Second.Files));
			Assert.That(firstVerified.Data!.Healthy, Is.True);
			Assert.That(secondVerified.Data!.Healthy, Is.True);
		});
	}

	[Test]
	public async Task An_existing_backup_file_is_inspected_imported_verified_and_read_back_byte_for_byte()
	{
		_harness.Keys.Replace();
		var source = new BackupSourceRef(null, null, Path.Combine(_fixtures, "export.macroDeckBackup"));
		var keyText = Convert.ToHexString([.. Enumerable.Range(0, 32).Select(value => (byte)value)]);

		var inspected = await _harness.Service.Inspect(source, keyText);
		var imported = await _harness.Service.Import(source);
		var files = await Read(imported.Data!, keyText);
		var verified = await _harness.Service.Verify(imported.Data!.BackupId, keyText);

		Assert.Multiple(() =>
		{
			Assert.That(inspected.Data!.RecoveryKeyRequired, Is.True);
			Assert.That(inspected.Data.Components.Sum(component => component.EntryCount),
				Is.EqualTo(_expected.Second.Files.Count - 1),
				"every file but the database");
			Assert.That(imported.Data.BackupId, Is.EqualTo(_expected.Second.BackupId));
			Assert.That(files.Files, Is.EquivalentTo(_expected.Second.Files));
			Assert.That(verified.Data!.Healthy, Is.True);
		});
	}

	[Test]
	public async Task An_existing_store_is_continued_without_storing_unchanged_files_again()
	{
		CopyStore();
		var before = _harness.ObjectFiles();
		var previous = await _harness.Catalog.Find(_expected.Second.BackupId);
		foreach (var (path, content) in await _harness.ReadAll(previous!))
		{
			_harness.Write(path, content);
		}

		var added = await _harness.Backup();
		var stored = _harness.Provider.Written.Where(id => id.Contains("/objects/")).ToList();
		var addedFiles = await Read(added);
		var previousFiles = await Read(previous!);

		Assert.Multiple(() =>
		{
			Assert.That(_harness.StoreFolders(), Has.Count.EqualTo(1));
			Assert.That(stored, Has.Count.EqualTo(1), "only the database differs");
			Assert.That(_harness.ObjectFiles(), Is.SupersetOf(before), "both existing backups still need theirs");
			Assert.That(WithoutDatabase(addedFiles.Files), Is.EquivalentTo(WithoutDatabase(_expected.Second.Files)));
			Assert.That(previousFiles.Files, Is.EquivalentTo(_expected.Second.Files));
		});
	}

	[Test]
	public async Task Cleaning_up_an_existing_store_removes_only_what_the_deleted_backup_needed()
	{
		CopyStore();

		await _harness.Service.Delete(_expected.First.BackupId);
		var remaining = await _harness.Catalog.List();
		var files = await Read(remaining.Single());

		Assert.Multiple(() =>
		{
			Assert.That(files.Files, Is.EquivalentTo(_expected.Second.Files));
			Assert.That(_harness.ObjectFiles(),
				Has.Count.EqualTo(_expected.Second.Files.Values.Distinct().Count()));
		});
	}

	[Test]
	public async Task The_previous_code_reads_a_backup_added_to_its_store()
	{
		CopyStore();
		var content = _harness.Seed("data/scripts/new.json", 200 * 1024);
		_harness.Write("data/automations/empty.json", []);

		var backup = await _harness.Backup();

		var store = _harness.StoreFolders().Single();
		var document = JsonSerializer.Deserialize<BackupStoreDocument>(
			await File.ReadAllBytesAsync(Path.Combine(store, "store.json")),
			PersistenceJsonOptions.RejectNulls)!;
		var keys = BackupStoreKeys.Derive(document.TryOpen(_harness.Keys.Current)!);
		var reader = new BackupArchiveReader();
		await using var file = File.OpenRead(_harness.SnapshotFile(backup));
		var manifest = reader.ReadManifest(file);
		file.Position = 0;
		var index = await Reference.BackupSnapshotFile.ReadIndex(file, keys.SnapshotKey, reader, default);
		var database = await ReadObject(store, keys, index.Database!.ContentId!, index.Database.Size);
		var files = new Dictionary<string, byte[]>();
		foreach (var entry in index.Entries)
		{
			files[entry.Path] = await ReadObject(store, keys, entry.ContentId!, entry.Size);
		}

		Assert.Multiple(() =>
		{
			Assert.That(manifest!.BackupId, Is.EqualTo(backup.BackupId));
			Assert.That(manifest.ContentBytes, Is.EqualTo(backup.SizeBytes));
			Assert.That(manifest.InstallationId, Is.EqualTo(_installationId));
			Assert.That(files.Keys,
				Is.EquivalentTo(new[] { "data/scripts/new.json", "data/automations/empty.json" }));
			Assert.That(files["data/scripts/new.json"], Is.EqualTo(content));
			Assert.That(index.Entries.Single(entry => entry.Path == "data/scripts/new.json").Component,
				Is.EqualTo(BackupComponentGroup.Scripts));
			Assert.That(index.Components.Sum(component => component.EntryCount), Is.EqualTo(2));
			Assert.That(database.AsSpan(0, 15).SequenceEqual("SQLite format 3"u8), Is.True);
		});
	}

	private static async Task<byte[]> ReadObject(string store, BackupStoreKeys keys, string contentId, long size)
	{
		await using var content = BackupObjectCodec.Decode(File.OpenRead(Path.Combine(store, "objects", contentId)),
			keys,
			contentId,
			size);
		using var buffer = new MemoryStream();
		await content.CopyToAsync(buffer);

		return buffer.ToArray();
	}

	private static Dictionary<string, string> WithoutDatabase(Dictionary<string, string> files)
	{
		return files.Where(file => file.Key != BackupFileNames.DatabaseEntry).ToDictionary();
	}

	private async Task<(Dictionary<string, string> Files, List<(string, string)> Skipped)> Read(
		BackupDescriptor backup,
		string? recoveryKey = null)
	{
		var files = (await _harness.ReadAll(backup, recoveryKey)).ToDictionary(file => file.Key,
			file => Convert.ToHexStringLower(SHA256.HashData(file.Value)));
		var work = Path.Combine(_harness.Paths.BackupsDirectory, "read-database");
		var opened = await _harness.Sources.Open(backup, recoveryKey, work, null, default);
		await using var source = opened.Data!;
		await using var database = await source.OpenDatabase(default);
		files[BackupFileNames.DatabaseEntry] = Convert.ToHexStringLower(await SHA256.HashDataAsync(database));

		return (files, [.. source.Index.Skipped.Select(skipped => (skipped.Path, skipped.Reason))]);
	}

	private void CopyStore()
	{
		var source = Path.Combine(_fixtures, "store");
		foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
		{
			var target = Path.Combine(_harness.StoreRoot, Path.GetRelativePath(source, file));
			Directory.CreateDirectory(Path.GetDirectoryName(target)!);
			File.Copy(file, target);
		}
	}

	private sealed record Expected(ExpectedBackup First, ExpectedBackup Second, ExpectedKey RecoveryKey);

	private sealed record ExpectedBackup(Guid BackupId, Dictionary<string, string> Files);

	private sealed record ExpectedKey(string Id, string Export);
}
