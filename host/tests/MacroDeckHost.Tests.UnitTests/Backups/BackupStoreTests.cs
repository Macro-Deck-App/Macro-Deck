using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups.Store;
using MacroDeckHost.Infrastructure.Persistence;
using MacroDeckHost.Tests.UnitTests.Backups.Reference;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using SecureSnapshot;
using SecureSnapshot.Store;

namespace MacroDeckHost.Tests.UnitTests.Backups;

[TestFixture]
public class BackupStoreTests
{
	private const int Megabyte = 1024 * 1024;

	private BackupStoreHarness _harness = null!;

	[SetUp]
	public void SetUp()
	{
		_harness = new BackupStoreHarness(TestLocalization.Resolver);
	}

	[TearDown]
	public void TearDown()
	{
		_harness.Dispose();
	}

	[Test]
	public async Task A_second_backup_takes_about_the_space_of_what_changed()
	{
		_harness.Seed("data/icons/packs/large.png", 4 * Megabyte);
		_harness.Seed("data/scripts/small.json", 20 * 1024);
		await _harness.Backup();
		var afterFirst = await _harness.Catalog.StorageBytes();

		_harness.Seed("data/scripts/small.json", 20 * 1024);
		var second = await _harness.Backup();
		var afterSecond = await _harness.Catalog.StorageBytes();

		Assert.Multiple(() =>
		{
			Assert.That(afterFirst, Is.GreaterThan(4 * Megabyte));
			Assert.That(afterSecond - afterFirst, Is.LessThan(100 * 1024), "the unchanged 4 MB are not stored again");
			Assert.That(second.SizeBytes, Is.GreaterThan(4 * Megabyte), "the backup still holds everything");
		});
	}

	[Test]
	public async Task The_same_content_under_two_names_is_stored_once_and_stays_stored_once()
	{
		var content = _harness.Seed("data/icons/packs/tile.png", 300 * 1024);
		_harness.Write("data/scripts/copy.json", content);

		var first = await _harness.Backup();
		var objectsAfterFirst = _harness.ObjectFiles();
		await _harness.Backup();
		var objectsAfterSecond = _harness.ObjectFiles();
		var restored = await _harness.ReadAll(first);

		Assert.Multiple(() =>
		{
			Assert.That(objectsAfterFirst, Has.Count.EqualTo(2), "the database and the one shared content");
			Assert.That(objectsAfterSecond, Is.EquivalentTo(objectsAfterFirst));
			Assert.That(restored["data/icons/packs/tile.png"], Is.EqualTo(content));
			Assert.That(restored["data/scripts/copy.json"], Is.EqualTo(content));
		});
	}

	[Test]
	public async Task Backups_of_the_installation_before_a_reset_are_not_cleaned_up()
	{
		_harness.InstallationId = Guid.NewGuid();
		_harness.Seed("data/scripts/changing.json", 1024);
		var before = await _harness.Backup();

		_harness.InstallationId = Guid.NewGuid();
		_harness.KeepLatest = 1;
		await _harness.Catalog.Invalidate();
		await _harness.Backup();
		var latest = await _harness.Backup();

		var remaining = await _harness.Catalog.List();
		Assert.That(remaining.Select(backup => backup.BackupId),
			Is.EquivalentTo(new[] { before.BackupId, latest.BackupId }));
	}

	[Test]
	public async Task Every_remaining_backup_restores_after_older_ones_were_removed()
	{
		_harness.KeepLatest = 2;
		var kept = _harness.Seed("data/icons/packs/kept.png", 200 * 1024);
		var versions = new List<(BackupDescriptor Backup, byte[] Content)>();

		for (var round = 0; round < 4; round++)
		{
			var content = _harness.Seed("data/scripts/changing.json", 50 * 1024);
			versions.Add((await _harness.Backup(), content));
		}

		var listed = await _harness.Catalog.List();
		var remaining = versions.Where(version => listed.Any(backup => backup.BackupId == version.Backup.BackupId))
			.ToList();
		var restored = new List<Dictionary<string, byte[]>>();
		foreach (var version in remaining)
		{
			restored.Add(await _harness.ReadAll(version.Backup));
		}

		Assert.Multiple(() =>
		{
			Assert.That(remaining.Select(version => version.Backup.BackupId),
				Is.EqualTo(versions.Skip(2).Select(version => version.Backup.BackupId)));
			Assert.That(restored.Select(files => files["data/scripts/changing.json"]),
				Is.EqualTo(remaining.Select(version => version.Content)));
			Assert.That(restored.Select(files => files["data/icons/packs/kept.png"]), Is.All.EqualTo(kept));
			Assert.That(_harness.ObjectFiles(),
				Has.Count.EqualTo(4),
				"the database, the kept icon and the two versions still referred to");
		});
	}

	[Test]
	public async Task Nothing_is_removed_while_a_backup_of_the_store_cannot_be_read()
	{
		_harness.Seed("data/scripts/one.json", 30 * 1024);
		var first = await _harness.Backup();
		_harness.Seed("data/scripts/one.json", 30 * 1024);
		var second = await _harness.Backup();
		_harness.Seed("data/scripts/one.json", 30 * 1024);
		var third = await _harness.Backup();
		var before = _harness.ObjectFiles();

		Damage(_harness.SnapshotFile(second), -200);
		await _harness.Service.Delete(first.BackupId);

		var listed = await _harness.Catalog.List();
		var readable = await _harness.ReadAll(third);

		Assert.Multiple(() =>
		{
			Assert.That(_harness.ObjectFiles(), Is.EquivalentTo(before), "what the unreadable backup needs is unknown");
			Assert.That(listed.Single(backup => backup.BackupId == second.BackupId).Damaged, Is.True);
			Assert.That(listed.Single(backup => backup.BackupId == third.BackupId).Damaged, Is.False);
			Assert.That(readable, Does.ContainKey("data/scripts/one.json"));
		});
	}

	[Test]
	public async Task A_backup_file_that_cannot_even_be_described_is_removed_with_the_next_backup()
	{
		_harness.Seed("data/scripts/one.json", 30 * 1024);
		var first = await _harness.Backup();
		File.WriteAllText(_harness.SnapshotFile(first), "not a backup");

		var second = await _harness.Backup();
		var restored = await _harness.ReadAll(second);

		Assert.Multiple(() =>
		{
			Assert.That(File.Exists(_harness.SnapshotFile(first)), Is.False);
			Assert.That(restored, Does.ContainKey("data/scripts/one.json"));
		});
	}

	[Test]
	public async Task A_backup_that_stops_halfway_leaves_the_earlier_backup_whole_and_is_not_trusted_later()
	{
		var original = _harness.Seed("data/scripts/a.json", 40 * 1024);
		var first = await _harness.Backup();
		var objectsOfFirst = _harness.ObjectFiles();

		_harness.Seed("data/scripts/b.json", 40 * 1024);
		_harness.Seed("data/scripts/c.json", 40 * 1024);
		var objectWrites = 0;
		_harness.Provider.FailWrite = id => id.Contains("/objects/") && ++objectWrites > 1;
		var failed = await _harness.Service.Create(new CreateBackupRequest(BackupTrigger.Manual));
		_harness.Provider.FailWrite = null;

		var leftovers = _harness.ObjectFiles().Except(objectsOfFirst).ToList();
		foreach (var leftover in leftovers)
		{
			File.WriteAllBytes(leftover, [1, 2, 3]);
		}

		var listedAfterFailure = await _harness.Catalog.List();
		var firstVerified = await _harness.Service.Verify(first.BackupId, null);
		var third = await _harness.Backup();
		var thirdVerified = await _harness.Service.Verify(third.BackupId, null);
		var restored = await _harness.ReadAll(first);

		Assert.Multiple(() =>
		{
			Assert.That(failed.Success, Is.False);
			Assert.That(failed.Error, Is.EqualTo(BackupError.StorageFailure));
			Assert.That(leftovers, Is.Not.Empty, "the interrupted run had already stored content");
			Assert.That(listedAfterFailure.Select(backup => backup.BackupId), Is.EqualTo(new[] { first.BackupId }));
			Assert.That(firstVerified.Data!.Healthy, Is.True);
			Assert.That(restored["data/scripts/a.json"], Is.EqualTo(original));
			Assert.That(thirdVerified.Data!.Healthy,
				Is.True,
				"content left behind by the interrupted run is written again, not trusted");
		});
	}

	[Test]
	public async Task A_cleanup_that_stops_halfway_leaves_every_backup_restorable()
	{
		_harness.KeepLatest = 1;
		_harness.Seed("data/scripts/a.json", 40 * 1024);
		await _harness.Backup();
		_harness.Seed("data/scripts/a.json", 40 * 1024);
		_harness.Seed("data/scripts/b.json", 40 * 1024);
		_harness.Provider.FailDelete = id => id.Contains("/objects/");

		var second = await _harness.Backup();
		_harness.Provider.FailDelete = null;
		var verified = await _harness.Service.Verify(second.BackupId, null);
		var third = await _harness.Backup();

		Assert.Multiple(() =>
		{
			Assert.That(verified.Data!.Healthy, Is.True);
			Assert.That(_harness.ObjectFiles(), Has.Count.EqualTo(3), "the next backup finishes the cleanup");
			Assert.That(third.SizeBytes, Is.EqualTo(second.SizeBytes));
		});
	}

	[TestCase("RAISE(IGNORE)")]
	[TestCase("RAISE(ABORT, 'refused')")]
	public async Task A_backup_whose_account_credential_cannot_be_removed_is_not_made(string refusal)
	{
		_harness.Execute($"""
						  CREATE TABLE secret (s_id TEXT PRIMARY KEY, s_kind INTEGER NOT NULL);
						  INSERT INTO secret VALUES ('credential', {(int)SecretKind.ConnectCredential});
						  CREATE TRIGGER keep_secret BEFORE DELETE ON secret BEGIN SELECT {refusal}; END;
						  """);

		var result = await _harness.Service.Create(new CreateBackupRequest(BackupTrigger.Manual));
		var listed = await _harness.Catalog.List();
		const string localized = "Der Sicherungs-Snapshot konnte nicht erstellt werden";

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(BackupError.SnapshotFailed));
			Assert.That(result.ErrorMessage, Is.EqualTo(localized));
			Assert.That(_harness.Progress.Reports[^1].ErrorMessage, Is.EqualTo(localized));
			Assert.That(_harness.Progress.Reports[^1].Stage, Is.EqualTo(BackupOperationStage.Failed));
			Assert.That(listed, Is.Empty);
			Assert.That(_harness.ObjectFiles(), Is.Empty);
			Assert.That(Directory.EnumerateFiles(_harness.Paths.BackupsDirectory,
					"database.db*",
					SearchOption.AllDirectories),
				Is.Empty);
		});
	}

	[Test]
	public async Task A_data_folder_with_more_files_than_a_backup_can_hold_is_refused_before_anything_is_stored()
	{
		_harness.Seed("data/scripts/a.json", 1024);
		_harness.Snapshot.Replan = plan => plan with
		{
			Files =
			[
				.. Enumerable.Range(0, BackupArchiveLimits.MaxFiles + 1)
					.Select(index => plan.Files[0] with { RelativePath = $"data/scripts/{index}.json" })
			]
		};

		var result = await _harness.Service.Create(new CreateBackupRequest(BackupTrigger.Manual));

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(BackupError.TooLarge));
			Assert.That(Directory.Exists(_harness.StoreRoot), Is.False);
		});
	}

	[Test]
	public async Task A_backup_needs_free_space_for_what_is_new_only()
	{
		_harness.Seed("data/icons/packs/large.png", 4 * Megabyte);
		await _harness.Backup();
		_harness.Seed("data/scripts/small.json", 10 * 1024);

		_harness.Service.AvailableFreeSpace = _ => Megabyte;
		var enough = await _harness.Service.Create(new CreateBackupRequest(BackupTrigger.Manual));
		_harness.Seed("data/scripts/small.json", 10 * 1024);
		_harness.Service.AvailableFreeSpace = _ => 1024;
		var tooLittle = await _harness.Service.Create(new CreateBackupRequest(BackupTrigger.Manual));

		Assert.Multiple(() =>
		{
			Assert.That(enough.Success, Is.True, "1 MB is enough although the data is 4 MB");
			Assert.That(tooLittle.Error, Is.EqualTo(BackupError.InsufficientDiskSpace));
		});
	}

	[TestCase(40, 0, null, TestName = "A_backup_in_the_store_may_be_larger_than_one_archive_file")]
	[TestCase(1, 1, BackupError.TooLarge, TestName = "A_backup_in_the_store_may_not_hold_an_oversized_file")]
	public async Task Content_size_is_limited_per_file(int files, long excess, BackupError? expected)
	{
		_harness.Seed("data/scripts/a.json", 1024);
		var backup = await _harness.Backup();
		await RewriteIndex(backup,
			index =>
			{
				var entry = index.Entries.Single();
				index.Entries =
				[
					.. Enumerable.Range(0, files)
						.Select(number => new BackupContentEntry
						{
							Path = $"data/scripts/{number}.json",
							Component = entry.Component,
							ContentId = number.ToString("x64", CultureInfo.InvariantCulture),
							Sha256 = entry.Sha256,
							Size = BackupArchiveLimits.MaxSingleEntryBytes + excess
						})
				];
			});

		var opened = await _harness.Sources.Open(backup, null, _harness.Paths.BackupsDirectory, null, default);
		await using var source = opened.Data;

		Assert.That(opened.Error, Is.EqualTo(expected), opened.ErrorMessage);
	}

	[Test]
	public async Task Checking_a_backup_with_identical_files_reports_progress_to_the_end()
	{
		var content = _harness.Seed("data/icons/packs/0.png", 4 * Megabyte);
		for (var copy = 1; copy < 5; copy++)
		{
			_harness.Write($"data/icons/packs/{copy}.png", content);
		}

		var backup = await _harness.Backup();

		await _harness.Service.Verify(backup.BackupId, null);

		Assert.That(_harness.Progress.Reports
				.Where(status => status.Kind == BackupOperationKind.Verify
					&& status.Stage == BackupOperationStage.Validating)
				.Max(status => status.ProgressFraction),
			Is.EqualTo(1));
	}

	[Test]
	public async Task A_backup_in_a_renamed_store_folder_is_reported_as_unreadable()
	{
		_harness.Seed("data/scripts/a.json", 1024);
		await _harness.Backup();
		var folder = _harness.StoreFolders().Single();
		Directory.Move(folder, folder + " copy");
		await _harness.Catalog.Invalidate();
		var renamed = (await _harness.Catalog.List()).Single();

		var opened = await _harness.Sources.Open(renamed, null, _harness.Paths.BackupsDirectory, null, default);
		var verified = await _harness.Service.Verify(renamed.BackupId, null);
		var next = await _harness.Backup();

		Assert.Multiple(() =>
		{
			Assert.That(opened.Error, Is.EqualTo(BackupError.IntegrityFailure));
			Assert.That(verified.Data!.Unreadable, Is.True);
			Assert.That(next.BackupId, Is.Not.EqualTo(renamed.BackupId), "the next backup starts a new store");
		});
	}

	[Test]
	public async Task A_downloaded_backup_is_one_file_the_archive_format_reads_back_identically()
	{
		var icon = _harness.Seed("data/icons/packs/tile.png", 300 * 1024);
		var script = _harness.Seed("data/scripts/a.json", 20 * 1024);
		var backup = await _harness.Backup();

		var archivePath = await Download(backup);

		var payloadPath = Path.Combine(_harness.Paths.BaseDirectory, "payload.zip");
		BackupArchiveManifest? manifest;
		var previousReader = new BackupArchiveReader();
		await using (var archive = File.OpenRead(archivePath))
		{
			manifest = previousReader.ReadManifest(archive);
			await previousReader.DecryptPayload(archive, _harness.Keys.Current, payloadPath);
		}

		using var payload = ZipFile.OpenRead(payloadPath);
		var exportsLeft = Directory.EnumerateFiles(Path.Combine(_harness.Paths.BackupsDirectory, "staging"),
			"*",
			SearchOption.AllDirectories);

		Assert.Multiple(() =>
		{
			Assert.That(manifest!.BackupId, Is.EqualTo(backup.BackupId));
			Assert.That(manifest.FormatVersion, Is.EqualTo(BackupArchiveManifest.CurrentFormatVersion));
			Assert.That(Read(payload, "files/data/icons/packs/tile.png"), Is.EqualTo(icon));
			Assert.That(Read(payload, "files/data/scripts/a.json"), Is.EqualTo(script));
			Assert.That(payload.GetEntry(BackupFileNames.DatabaseEntry), Is.Not.Null);
			Assert.That(payload.Entries.Count - 2 + BackupArchiveLimits.MaxFiles,
				Is.LessThanOrEqualTo(BackupArchiveLimits.MaxInnerEntries),
				"a backup with as many files as one can hold still fits the file it is downloaded as");
			Assert.That(exportsLeft, Is.Empty, "the prepared file is gone once it was handed out");
		});
	}

	[Test]
	public async Task A_prepared_download_nobody_fetched_can_be_dropped()
	{
		_harness.Seed("data/scripts/a.json", 20 * 1024);
		var backup = await _harness.Backup();
		var exports = Path.Combine(_harness.Paths.BackupsDirectory, "staging", "exports");

		await _harness.Service.PrepareExport(backup.BackupId, null);
		var prepared = Directory.EnumerateFiles(exports).ToList();
		await _harness.Service.DiscardExport(backup.BackupId);

		Assert.Multiple(() =>
		{
			Assert.That(prepared, Has.Count.EqualTo(1));
			Assert.That(Directory.EnumerateFiles(exports), Is.Empty);
		});
	}

	[Test]
	public async Task A_new_recovery_key_starts_a_new_store_and_older_backups_keep_needing_their_key()
	{
		var content = _harness.Seed("data/scripts/a.json", 40 * 1024);
		var old = await _harness.Backup();
		var oldObjects = _harness.ObjectFiles();
		var oldKey = _harness.Keys.Replace();
		await _harness.Catalog.Invalidate();

		var current = await _harness.Backup();
		var listed = await _harness.Catalog.List();
		var work = Path.Combine(_harness.Paths.BackupsDirectory, "work");
		var withoutKey = await _harness.Sources.Open(listed.Single(backup => backup.BackupId == old.BackupId),
			null,
			work,
			null,
			default);
		var exportWithoutKey = await _harness.Service.PrepareExport(old.BackupId, null);
		var exportWithWrongKey = await _harness.Service.PrepareExport(old.BackupId, _harness.Keys.CurrentText);
		var exportWithKey = await _harness.Service.PrepareExport(old.BackupId, oldKey);
		var checkWithoutKey = await _harness.Service.Verify(old.BackupId, null);
		var checkWithWrongKey = await _harness.Service.Verify(old.BackupId, _harness.Keys.CurrentText);
		var checkWithKey = await _harness.Service.Verify(old.BackupId, oldKey);
		var restored = await _harness.ReadAll(old, oldKey);

		Assert.Multiple(() =>
		{
			Assert.That(_harness.StoreFolders(), Has.Count.EqualTo(2));
			Assert.That(_harness.ObjectFiles().Select(Path.GetFileName),
				Is.Unique,
				"the same content has another id in another store");
			Assert.That(oldObjects, Is.SubsetOf(_harness.ObjectFiles()), "the older store is left as it is");
			Assert.That(listed.Single(backup => backup.BackupId == old.BackupId).DecryptableLocally, Is.False);
			Assert.That(listed.Single(backup => backup.BackupId == old.BackupId).Damaged, Is.False);
			Assert.That(listed.Single(backup => backup.BackupId == current.BackupId).DecryptableLocally, Is.True);
			Assert.That(withoutKey.Error, Is.EqualTo(BackupError.RecoveryKeyRequired));
			Assert.That(exportWithoutKey.Error, Is.EqualTo(BackupError.RecoveryKeyRequired));
			Assert.That(exportWithWrongKey.Error, Is.EqualTo(BackupError.RecoveryKeyInvalid));
			Assert.That(exportWithKey.Success, Is.True, $"{exportWithKey.Error}: {exportWithKey.ErrorMessage}");
			Assert.That(checkWithoutKey.Error, Is.EqualTo(BackupError.RecoveryKeyRequired));
			Assert.That(checkWithWrongKey.Error, Is.EqualTo(BackupError.RecoveryKeyInvalid));
			Assert.That(checkWithKey.Data?.Healthy, Is.True, $"{checkWithKey.Error}: {checkWithKey.ErrorMessage}");
			Assert.That(restored["data/scripts/a.json"], Is.EqualTo(content));
		});
	}

	[Test]
	public async Task The_store_of_an_earlier_recovery_key_goes_with_its_last_backup()
	{
		_harness.Seed("data/scripts/a.json", 40 * 1024);
		var old = await _harness.Backup();
		_harness.Keys.Replace();
		await _harness.Catalog.Invalidate();
		await _harness.Backup();

		await _harness.Service.Delete(old.BackupId);

		Assert.That(_harness.StoreFolders(), Has.Count.EqualTo(1));
	}

	[Test]
	public async Task Missing_content_marks_every_backup_that_needs_it_and_the_next_backup_stores_it_again()
	{
		var content = _harness.Seed("data/scripts/shared.json", 60 * 1024);
		var first = await _harness.Backup();
		_harness.Seed("data/scripts/other.json", 10 * 1024);
		var second = await _harness.Backup();
		File.Delete(LargestObject());

		var verified = await _harness.Service.Verify(second.BackupId, null);
		var damaged = await _harness.Catalog.List();
		var opened = await _harness.Sources.Open(first,
			null,
			Path.Combine(_harness.Paths.BackupsDirectory, "work"),
			null,
			default);
		SecureSnapshotException? readFailure;
		await using (var source = opened.Data!)
		{
			readFailure = await Assert.ThrowsAsync<SecureSnapshotException>(() => source.OpenEntry(
				source.Index.Entries.Single(entry => entry.Path == "data/scripts/shared.json"),
				default));
		}

		var third = await _harness.Backup();
		var healed = await _harness.Catalog.List();
		var restored = await _harness.ReadAll(first);

		Assert.Multiple(() =>
		{
			Assert.That(verified.Data!.Healthy, Is.False);
			Assert.That(verified.Data.DamagedFiles, Is.EqualTo(1));
			Assert.That(verified.Data.Unreadable, Is.False, "the next backup can store the content again");
			Assert.That(damaged.Select(backup => backup.Damaged), Is.All.True, "both backups share the content");
			Assert.That(readFailure!.Error, Is.EqualTo(SecureSnapshotError.Corrupt), "damage, not a wrong key");
			Assert.That(healed.Select(backup => backup.Damaged), Is.All.False);
			Assert.That(healed.Select(backup => backup.BackupId), Does.Contain(third.BackupId));
			Assert.That(restored["data/scripts/shared.json"], Is.EqualTo(content));
		});
	}

	[TestCase(10, TestName = "Changed_content_is_reported_as_damage(its key wrap)")]
	[TestCase(-40, TestName = "Changed_content_is_reported_as_damage(its body)")]
	public async Task Changed_content_is_reported_as_damage(int offset)
	{
		_harness.Seed("data/scripts/a.json", 60 * 1024);
		var backup = await _harness.Backup();
		var target = LargestObject();
		Damage(target, offset);

		var verified = await _harness.Service.Verify(backup.BackupId, null);
		var listed = await _harness.Catalog.List();

		Assert.Multiple(() =>
		{
			Assert.That(verified.Success, Is.True, $"{verified.Error}: {verified.ErrorMessage}");
			Assert.That(verified.Data!.Healthy, Is.False);
			Assert.That(listed.Single().Damaged, Is.True);
			Assert.That(File.Exists(target), Is.False, "the next backup has to store the content again");
		});
	}

	[Test]
	public async Task A_downloaded_backup_file_that_was_changed_is_reported_as_beyond_repair()
	{
		_harness.Seed("data/scripts/a.json", 60 * 1024);
		var backup = await _harness.Backup();
		var archivePath = await Download(backup);
		await _harness.Service.Delete(backup.BackupId);
		var imported = await _harness.Service.Import(new BackupSourceRef(null, null, archivePath));
		Damage(_harness.SnapshotFile(imported.Data!), -200);

		var verified = await _harness.Service.Verify(backup.BackupId, null);
		var listed = await _harness.Catalog.List();
		await _harness.Backup();
		var afterNextBackup = await _harness.Catalog.List();

		Assert.Multiple(() =>
		{
			Assert.That(verified.Success, Is.True, $"{verified.Error}: {verified.ErrorMessage}");
			Assert.That(verified.Data!.Healthy, Is.False);
			Assert.That(verified.Data.Unreadable, Is.True);
			Assert.That(listed.Single().Unreadable, Is.True);
			Assert.That(afterNextBackup.Single(entry => entry.BackupId == backup.BackupId).Unreadable,
				Is.True,
				"a new backup does not repair a file that stands alone");
		});
	}

	[Test]
	public async Task A_backup_whose_list_of_files_was_changed_is_reported_as_beyond_repair()
	{
		_harness.Seed("data/scripts/a.json", 60 * 1024);
		var backup = await _harness.Backup();
		Damage(_harness.SnapshotFile(backup), -200);

		var verified = await _harness.Service.Verify(backup.BackupId, null);
		var listed = await _harness.Catalog.List();

		Assert.Multiple(() =>
		{
			Assert.That(verified.Success, Is.True, $"{verified.Error}: {verified.ErrorMessage}");
			Assert.That(verified.Data!.Healthy, Is.False);
			Assert.That(verified.Data.Unreadable, Is.True);
			Assert.That(listed.Single().Unreadable, Is.True);
		});
	}

	[Test]
	public async Task Content_that_cannot_be_read_right_now_is_neither_removed_nor_called_damaged()
	{
		_harness.Seed("data/scripts/a.json", 60 * 1024);
		var backup = await _harness.Backup();
		var target = LargestObject();

		BackupError? error;
		using (new FileStream(target, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
		{
			error = (await _harness.Service.Verify(backup.BackupId, null)).Error;
		}

		var listed = await _harness.Catalog.List();
		var afterwards = await _harness.Service.Verify(backup.BackupId, null);

		Assert.Multiple(() =>
		{
			Assert.That(error, Is.EqualTo(BackupError.StorageFailure));
			Assert.That(File.Exists(target), Is.True);
			Assert.That(listed.Single().Damaged, Is.False);
			Assert.That(afterwards.Data!.Healthy, Is.True);
		});
	}

	[Test]
	public async Task A_store_whose_description_was_cut_off_while_written_still_opens()
	{
		var content = _harness.Seed("data/scripts/a.json", 40 * 1024);
		var first = await _harness.Backup();
		File.WriteAllText(Path.Combine(_harness.StoreFolders().Single(), ReferenceFormat.StoreDocumentName), "{");

		var second = await _harness.Backup();
		var restored = await _harness.ReadAll(first);

		Assert.Multiple(() =>
		{
			Assert.That(_harness.StoreFolders(), Has.Count.EqualTo(1), "no second store was started");
			Assert.That(second.SizeBytes, Is.EqualTo(first.SizeBytes));
			Assert.That(restored["data/scripts/a.json"], Is.EqualTo(content));
		});
	}

	[Test]
	public async Task A_store_whose_description_misses_a_value_still_opens()
	{
		var content = _harness.Seed("data/scripts/a.json", 40 * 1024);
		var first = await _harness.Backup();
		var description = Path.Combine(_harness.StoreFolders().Single(), ReferenceFormat.StoreDocumentName);
		var json = JsonNode.Parse(File.ReadAllText(description))!;
		json["salt"] = null;
		File.WriteAllText(description, json.ToJsonString());

		var restored = await _harness.ReadAll(first);

		Assert.That(restored["data/scripts/a.json"], Is.EqualTo(content));
	}

	[Test]
	public async Task A_backup_whose_description_misses_a_value_is_not_listed_but_nothing_it_needs_is_removed()
	{
		_harness.Seed("data/scripts/one.json", 30 * 1024);
		var first = await _harness.Backup();
		var incomplete = await WriteIncompleteCopy(first);
		_harness.Seed("data/scripts/one.json", 30 * 1024);
		var second = await _harness.Backup();
		var before = _harness.ObjectFiles();

		await _harness.Service.Delete(first.BackupId);

		var listed = await _harness.Catalog.List();
		Assert.Multiple(() =>
		{
			Assert.That(File.Exists(incomplete), Is.True);
			Assert.That(_harness.ObjectFiles(), Is.EquivalentTo(before));
			Assert.That(listed.Select(backup => backup.BackupId), Is.EqualTo(new[] { second.BackupId }));
		});
	}

	[Test]
	public async Task A_damaged_list_of_imported_backups_does_not_hide_the_backups()
	{
		_harness.Seed("data/scripts/one.json", 1024);
		var backup = await _harness.Backup();
		File.WriteAllText(Path.Combine(_harness.Paths.BackupsDirectory, "imported-backups.json"),
			"{\"backupIds\":null}");

		var listed = await _harness.Catalog.List();

		Assert.That(listed.Select(item => item.BackupId), Is.EqualTo(new[] { backup.BackupId }));
	}

	private async Task<string> WriteIncompleteCopy(BackupDescriptor backup)
	{
		var files = await _harness.ReadAll(backup);
		var manifest = BackupDocuments.ToLibrary(new BackupArchiveManifest
		{
			BackupId = Guid.NewGuid(),
			CreatedAt = backup.CreatedAt,
			MacroDeckVersion = backup.MacroDeckVersion
		});
		manifest.Properties!["components"] = JsonSerializer.SerializeToElement<object?>(null);
		using var key = BackupRecoveryKeys.Open(_harness.Keys.Current);
		using var store = _harness.Stores.Open(new BackupStorageAdapter(_harness.Provider));
		await using var draft = await store.PrepareSnapshotAsync(new SnapshotRequest
			{
				Manifest = manifest,
				Files =
				[
					.. files.Select(file => BackupDocuments.FileSource(file.Key,
						BackupComponentGroup.Scripts,
						_ => ValueTask.FromResult<Stream>(new MemoryStream(file.Value))))
				]
			},
			key);
		var written = await draft.CommitAsync();

		return Path.Combine(_harness.Paths.BackupsDirectory,
			written.StorageId.Replace('/', Path.DirectorySeparatorChar));
	}

	[Test]
	public async Task Checking_and_downloading_report_how_far_they_are()
	{
		_harness.Seed("data/icons/packs/large.png", 2 * Megabyte);
		var backup = await _harness.Backup();

		await _harness.Service.Verify(backup.BackupId, null);
		await _harness.Service.PrepareExport(backup.BackupId, null);

		var verify = Fractions(BackupOperationKind.Verify);
		var export = Fractions(BackupOperationKind.Export);

		Assert.Multiple(() =>
		{
			Assert.That(verify, Has.Count.GreaterThan(2));
			Assert.That(verify, Is.Ordered);
			Assert.That(verify[^1], Is.EqualTo(1));
			Assert.That(export, Has.Count.GreaterThan(2));
			Assert.That(export, Is.Ordered);
			Assert.That(export[^1], Is.EqualTo(1));
		});
	}

	[Test]
	public async Task Healing_one_damaged_content_leaves_the_other_reported()
	{
		_harness.Seed("data/scripts/gone.json", 30 * 1024);
		var first = await _harness.Backup();
		var gone = LargestObject();
		File.Delete(Path.Combine(_harness.Paths.BaseDirectory, "data", "scripts", "gone.json"));
		_harness.Seed("data/scripts/kept.json", 60 * 1024);
		var second = await _harness.Backup();
		_harness.Write("data/scripts/gone.json", (await _harness.ReadAll(first))["data/scripts/gone.json"]);
		var both = await _harness.Backup();
		Damage(gone, -40);
		Damage(LargestObject(), -40);

		var verified = await _harness.Service.Verify(both.BackupId, null);
		var damaged = await _harness.Catalog.List();
		File.Delete(Path.Combine(_harness.Paths.BaseDirectory, "data", "scripts", "gone.json"));
		await _harness.Backup();
		var healed = await _harness.Catalog.List();

		Assert.Multiple(() =>
		{
			Assert.That(verified.Data!.DamagedFiles, Is.EqualTo(2));
			Assert.That(damaged.Select(backup => backup.Damaged), Is.All.True);
			Assert.That(healed.Single(backup => backup.BackupId == second.BackupId).Damaged, Is.False);
			Assert.That(healed.Where(backup => backup.Damaged).Select(backup => backup.BackupId),
				Is.EquivalentTo(new[] { first.BackupId, both.BackupId }));
		});
	}

	[Test]
	public async Task Damage_is_reported_although_the_damaged_content_cannot_be_removed()
	{
		_harness.Seed("data/scripts/a.json", 60 * 1024);
		var backup = await _harness.Backup();
		Damage(LargestObject(), -40);
		_harness.Provider.FailDelete = _ => true;

		var verified = await _harness.Service.Verify(backup.BackupId, null);
		var listed = await _harness.Catalog.List();

		Assert.Multiple(() =>
		{
			Assert.That(verified.Success, Is.True, $"{verified.Error}: {verified.ErrorMessage}");
			Assert.That(verified.Data!.DamagedFiles, Is.EqualTo(1));
			Assert.That(listed.Single().Damaged, Is.True);
		});
	}

	[Test]
	public async Task A_store_that_cannot_be_cleaned_up_does_not_stop_the_others()
	{
		_harness.Seed("data/scripts/a.json", 1024);
		await _harness.Backup();
		var failing = Path.GetFileName(_harness.StoreFolders().Single());
		var leftovers = new[] { new string('0', 31) + "1", new string('f', 32) }
			.Select(store => Path.Combine(_harness.StoreRoot, store, "objects", new string('a', 64)))
			.ToList();
		foreach (var leftover in leftovers)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(leftover)!);
			await File.WriteAllBytesAsync(leftover, [1]);
		}

		_harness.Provider.FailList = prefix => prefix.Contains(failing);
		await _harness.Stores.Cleanup(_harness.Provider, _harness.Keys.Current, default);

		Assert.That(leftovers.Where(File.Exists), Is.Empty);
	}

	[Test]
	public async Task Backups_of_an_earlier_recovery_key_are_not_reported_as_unreadable()
	{
		_harness.Seed("data/scripts/a.json", 1024);
		var first = await _harness.Backup();
		_harness.Keys.Replace();

		await _harness.Backup();
		var listed = await _harness.Catalog.List();

		Assert.That(listed.Single(backup => backup.BackupId == first.BackupId).Damaged, Is.False);
	}

	[Test]
	public async Task Backups_of_a_store_that_lost_its_description_are_reported_as_unreadable()
	{
		_harness.Seed("data/scripts/a.json", 1024);
		var first = await _harness.Backup();
		var folder = _harness.StoreFolders().Single();
		File.Delete(Path.Combine(folder, ReferenceFormat.StoreDocumentName));
		File.Delete(Path.Combine(folder, ReferenceFormat.StoreDocumentCopyName));

		var second = await _harness.Backup();
		var listed = await _harness.Catalog.List();

		Assert.Multiple(() =>
		{
			Assert.That(listed.Single(backup => backup.BackupId == first.BackupId).Unreadable, Is.True);
			Assert.That(listed.Single(backup => backup.BackupId == second.BackupId).Unreadable, Is.False);
		});
	}

	[Test]
	[Platform(Exclude = "Win", Reason = "A backslash cannot be part of a file name there.")]
	public async Task File_names_a_backup_cannot_hold_are_left_out_and_reported()
	{
		_harness.Write("data/scripts/a/b.json", [1]);
		_harness.Write("data/scripts/a\\b.json", [2]);
		_harness.Write("data/scripts/c", [3]);
		_harness.Write("data/scripts/c\\d.json", [4]);
		_harness.Write("data/scripts/e\\\\f.json", [5]);

		var backup = await _harness.Backup();
		var files = await _harness.ReadAll(backup);

		Assert.Multiple(() =>
		{
			Assert.That(files.Keys,
				Is.EquivalentTo(new[] { "data/scripts/a/b.json", "data/scripts/c/d.json" }));
			Assert.That(files["data/scripts/c/d.json"], Is.EqualTo(new byte[] { 4 }));
			Assert.That(_harness.Published.OfType<BackupCompletedIncompleteNotification>().Single().SkippedFileCount,
				Is.EqualTo(3));
		});
	}

	[Test]
	public async Task A_file_that_could_not_be_planned_is_recorded_as_skipped()
	{
		_harness.Seed("data/scripts/a.json", 1024);
		_harness.Snapshot.Replan = plan => plan with
		{
			Skipped = [new BackupSkippedEntry { Path = "plugins/locked.dll", Reason = "in use" }]
		};

		var backup = await _harness.Backup();
		var opened = await _harness.Sources.Open(backup, null, _harness.Paths.BackupsDirectory, null, default);
		await using var source = opened.Data!;

		Assert.Multiple(() =>
		{
			Assert.That(source.Index.Skipped.Select(skipped => skipped.Path),
				Is.EqualTo(new[] { "plugins/locked.dll" }));
			Assert.That(_harness.Published.OfType<BackupCompletedIncompleteNotification>().Single().SkippedFileCount,
				Is.EqualTo(1));
		});
	}

	[Test]
	public async Task The_bar_leaves_room_for_storing_everything_again_after_the_recovery_key_changed()
	{
		_harness.Seed("data/icons/packs/large.png", 8 * Megabyte);
		await _harness.Backup();
		await _harness.Backup();
		var unchanged = ScanShareOfLastBackup();

		_harness.Keys.Replace();
		await _harness.Catalog.Invalidate();
		await _harness.Backup();

		Assert.Multiple(() =>
		{
			Assert.That(unchanged, Is.GreaterThan(0.5), "reading is nearly all there is to do");
			Assert.That(ScanShareOfLastBackup(), Is.LessThan(0.3), "a new key starts a new store");
		});
	}

	[Test]
	public async Task The_bar_leaves_room_for_storing_everything_when_only_a_backup_file_exists()
	{
		_harness.Seed("data/icons/packs/large.png", 8 * Megabyte);
		var backup = await _harness.Backup();
		var archivePath = await Download(backup);
		await _harness.Service.Delete(backup.BackupId);
		await _harness.Service.Import(new BackupSourceRef(null, null, archivePath));

		await _harness.Backup();

		Assert.That(ScanShareOfLastBackup(), Is.LessThan(0.3));
	}

	[Test]
	public async Task A_backup_can_be_inspected_while_another_one_is_being_made()
	{
		_harness.Seed("data/scripts/a.json", 1024);
		var first = await _harness.Backup();
		_harness.Seed("data/scripts/a.json", 1024);
		Task<Domain.Common.Result<BackupInspection, BackupError>>? inspection = null;
		var finished = false;
		_harness.Provider.FailWrite = id =>
		{
			if (inspection is null && id.Contains("/objects/"))
			{
				inspection = Task.Run(() => _harness.Service.Inspect(
					new BackupSourceRef(first.ProviderId, first.StorageId, null),
					null));
				finished = inspection.Wait(TimeSpan.FromSeconds(20));
			}

			return false;
		};

		await _harness.Backup();

		Assert.Multiple(() =>
		{
			Assert.That(finished, Is.True);
			Assert.That(inspection!.Result.Data!.Components.Sum(component => component.EntryCount), Is.EqualTo(1));
		});
	}

	private async Task RewriteIndex(BackupDescriptor backup, Action<BackupContentIndex> change)
	{
		var document = JsonSerializer.Deserialize<BackupStoreDocument>(await File.ReadAllBytesAsync(Path.Combine(
				_harness.StoreFolders().Single(),
				ReferenceFormat.StoreDocumentName)),
			PersistenceJsonOptions.RejectNulls)!;
		using var keys = BackupStoreKeys.Derive(document.TryOpen(_harness.Keys.Current)!);
		var reader = new BackupArchiveReader();
		var path = _harness.SnapshotFile(backup);
		using var original = new MemoryStream(await File.ReadAllBytesAsync(path));
		var manifest = reader.ReadManifest(original)!;
		original.Position = 0;
		var index = await Reference.BackupSnapshotFile.ReadIndex(original, keys.SnapshotKey, reader, default);
		change(index);

		await using var rewritten = File.Create(path);
		await Reference.BackupSnapshotFile.Write(rewritten, manifest, index, keys.SnapshotKey, default);
	}

	private double ScanShareOfLastBackup()
	{
		return _harness.Progress.Reports
			.Where(status => status.Kind == BackupOperationKind.Create)
			.Reverse()
			.First(status => status.Stage == BackupOperationStage.CreatingSnapshot)
			.ProgressFraction!.Value;
	}

	private List<double> Fractions(BackupOperationKind kind)
	{
		return
		[
			.. _harness.Progress.Reports
				.Where(status => status.Kind == kind)
				.Select(status => status.ProgressFraction)
				.OfType<double>()
		];
	}

	private async Task<string> Download(BackupDescriptor backup)
	{
		var prepared = await _harness.Service.PrepareExport(backup.BackupId, null);
		Assert.That(prepared.Success, Is.True, $"{prepared.Error}: {prepared.ErrorMessage}");

		var archivePath = Path.Combine(_harness.Paths.BaseDirectory, "downloaded" + BackupFileNames.Extension);
		using var handle = (await _harness.Service.OpenExport(backup.BackupId)).Data!;
		await using var target = File.Create(archivePath);
		await handle.Content.CopyToAsync(target);

		return archivePath;
	}

	private string LargestObject()
	{
		return _harness.ObjectFiles().OrderByDescending(path => new FileInfo(path).Length).First();
	}

	private static void Damage(string path, int offset)
	{
		var bytes = File.ReadAllBytes(path);
		var index = offset >= 0 ? offset : bytes.Length + offset;
		bytes[index] ^= 0xFF;
		File.WriteAllBytes(path, bytes);
	}

	private static byte[] Read(ZipArchive archive, string name)
	{
		using var stream = archive.GetEntry(name)!.Open();
		using var buffer = new MemoryStream();
		stream.CopyTo(buffer);

		return buffer.ToArray();
	}
}
