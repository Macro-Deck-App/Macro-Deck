using System.Text;
using System.Text.Json;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups.Store;
using MacroDeckHost.Infrastructure.Persistence;

namespace MacroDeckHost.Infrastructure.Backups;

public sealed partial class BackupService
{
	private async Task<List<ContentItem>> Scan(
		CreateRun run,
		BackupSnapshotPlan plan,
		string databaseCopyPath,
		OpenBackupStore store,
		StoredContent stored,
		CancellationToken cancellationToken)
	{
		var items = new List<ContentItem>(plan.Files.Count + 1)
		{
			new(databaseCopyPath, BackupFileNames.DatabaseEntry, null)
		};
		items.AddRange(plan.Files.Select(file
			=> new ContentItem(file.AbsolutePath, file.RelativePath, file.Component)));

		var counted = new HashSet<string>(StringComparer.Ordinal);
		var buffer = new byte[81_920];

		foreach (var item in items)
		{
			cancellationToken.ThrowIfCancellationRequested();

			var source = OpenContent(item);
			if (source is null)
			{
				continue;
			}

			await using (source)
			{
				using var hash = store.Keys.CreateContentIdHash();
				while (true)
				{
					var read = await source.ReadAsync(buffer, cancellationToken);
					if (read == 0)
					{
						break;
					}

					item.Size += read;
					hash.AppendData(buffer, 0, read);
					ReportProgress(run,
						BackupOperationStage.CreatingSnapshot,
						run.Work.Scan(read),
						run.Work.Scanned,
						run.Work.TotalBytes);
				}

				item.ContentId = Convert.ToHexStringLower(hash.GetHashAndReset());
			}

			EnsureWithinLimit(item);

			if (stored.TryGet(item.ContentId, out var storedLength))
			{
				item.StoredLength = storedLength;
			}
			else if (counted.Add(item.ContentId))
			{
				run.Work.AddNew(item.Size);
			}

			ReportProgress(run,
				BackupOperationStage.CreatingSnapshot,
				run.Work.ScanFile(),
				run.Work.Scanned,
				run.Work.TotalBytes);
		}

		return items;
	}

	private async Task<Dictionary<string, WrittenContent>> WriteNewContent(
		CreateRun run,
		List<ContentItem> items,
		OpenBackupStore store,
		StoredContent stored,
		CancellationToken cancellationToken)
	{
		var written = new Dictionary<string, WrittenContent>(StringComparer.Ordinal);
		var stagedPath = Path.Combine(run.StagingDirectory, "object.tmp");
		ReportProgress(run, BackupOperationStage.Saving, run.Work.Fraction, 0, run.Work.NewBytes);

		foreach (var item in items)
		{
			if (item.Skipped || item.StoredLength is not null)
			{
				continue;
			}

			cancellationToken.ThrowIfCancellationRequested();

			if (written.TryGetValue(item.ContentId, out var known))
			{
				item.StoredLength = known.StoredLength;
				continue;
			}

			var source = OpenContent(item);
			if (source is null)
			{
				continue;
			}

			await using (source)
			await using (var staged = new FileStream(stagedPath, FileMode.Create, FileAccess.Write, FileShare.None))
			{
				// A file that changed since the scan is stored as it reads now, under the id of that content.
				(item.ContentId, item.Size) = await BackupObjectCodec.Encode(source,
					staged,
					store.Keys,
					item.Compress,
					new ByteStep(read => ReportProgress(run,
						BackupOperationStage.Saving,
						run.Work.Write(read),
						run.Work.Written,
						run.Work.NewBytes)),
					cancellationToken);
				await staged.FlushAsync(cancellationToken);

				// Flushed to the disk before it gets its final name: a file that is listed in the store
				// is a file that is complete, also after a power cut.
				staged.Flush(true);
			}

			EnsureWithinLimit(item);

			if (written.TryGetValue(item.ContentId, out known))
			{
				item.StoredLength = known.StoredLength;
			}
			else if (stored.TryGet(item.ContentId, out var storedLength))
			{
				item.StoredLength = storedLength;
			}
			else
			{
				item.StoredLength
					= await BackupContentStore.WriteObject(store, item.ContentId, stagedPath, cancellationToken);
				written[item.ContentId] = new WrittenContent(item.Size, item.StoredLength.Value);
				ReportProgress(run,
					BackupOperationStage.Saving,
					run.Work.CompleteFile(),
					run.Work.Written,
					run.Work.NewBytes);
			}
		}

		return written;
	}

	private async Task ValidateNewContent(
		CreateRun run,
		Dictionary<string, WrittenContent> written,
		OpenBackupStore store,
		CancellationToken cancellationToken)
	{
		var buffer = new byte[81_920];

		ReportProgress(run, BackupOperationStage.Validating, run.Work.Fraction, 0, run.Work.NewBytes);

		foreach (var (contentId, content) in written)
		{
			cancellationToken.ThrowIfCancellationRequested();

			await using var stream
				= await BackupContentStore.OpenObject(store, contentId, content.Size, cancellationToken);
			while (true)
			{
				var read = await stream.ReadAsync(buffer, cancellationToken);
				if (read == 0)
				{
					break;
				}

				ReportProgress(run,
					BackupOperationStage.Validating,
					run.Work.Validate(read),
					run.Work.Validated,
					run.Work.NewBytes);
			}
		}
	}

	private static FileStream? OpenContent(ContentItem item)
	{
		try
		{
			return File.OpenRead(item.SourcePath);
		}
		catch (IOException e) when (item.Component is null && BackupFileLockedException.IsLockViolation(e))
		{
			throw new BackupFileLockedException(item.SourcePath, e);
		}
		catch (Exception e) when (item.Component is not null && e is IOException or UnauthorizedAccessException)
		{
			item.Skipped = true;

			return null;
		}
	}

	private static void EnsureWithinLimit(ContentItem item)
	{
		if (item.Size > BackupArchiveLimits.MaxSingleEntryBytes)
		{
			throw new BackupStoreException(BackupError.TooLarge,
				$"The file '{item.RelativePath}' is too large for a backup.");
		}
	}

	private static BackupContentIndex BuildIndex(
		List<ContentItem> items,
		List<BackupSkippedEntry> skipped,
		string schemaVersion)
	{
		var index = new BackupContentIndex { Skipped = skipped };

		foreach (var item in items)
		{
			if (item.Skipped)
			{
				index.Skipped.Add(new BackupSkippedEntry { Path = item.RelativePath, Reason = "unreadable" });
			}
			else if (item.Component is { } component)
			{
				index.Entries.Add(new BackupContentEntry
				{
					Path = item.RelativePath,
					Size = item.Size,
					Component = component,
					ContentId = item.ContentId,
					StoredLength = item.StoredLength
				});
			}
			else
			{
				index.Database = new BackupDatabaseInfo
				{
					Size = item.Size,
					SchemaVersion = schemaVersion,
					ContentId = item.ContentId,
					StoredLength = item.StoredLength
				};
			}
		}

		index.Components =
		[
			.. index.Entries
				.GroupBy(entry => entry.Component)
				.Select(group => new BackupComponentEntry
				{
					Id = group.Key,
					EntryCount = group.Count(),
					ByteSize = group.Sum(entry => entry.Size),
					Tables = [.. BackupComponentGroups.Definition(group.Key).Tables]
				})
		];

		return index;
	}

	private static bool IndexIsTooLarge(List<ContentItem> items)
	{
		var bound = items.Sum(item => 6L * Encoding.UTF8.GetByteCount(item.RelativePath) + 400);
		if (bound <= BackupArchiveLimits.MaxContentIndexBytes)
		{
			return false;
		}

		foreach (var item in items)
		{
			item.StoredLength ??= long.MaxValue;
		}

		var index = BuildIndex(items, [], string.Empty);
		var size = JsonSerializer.SerializeToUtf8Bytes(index, PersistenceJsonOptions.Default).LongLength;

		foreach (var item in items)
		{
			if (item.StoredLength == long.MaxValue)
			{
				item.StoredLength = null;
			}
		}

		return size > BackupArchiveLimits.MaxContentIndexBytes;
	}

	private sealed record CreateRun(
		Guid OperationId,
		BackupTrigger Trigger,
		Guid BackupId,
		string StagingDirectory,
		BackupWorkProgress Work);

	private sealed record WrittenContent(long Size, long StoredLength);

	// Content is taken as stored only when the object has a length some backup that exists recorded
	// for it. Anything else in the store may be a leftover of an interrupted run.
	private sealed record StoredContent(
		HashSet<(string ContentId, long StoredLength)> Recorded,
		Dictionary<string, long> Objects)
	{
		public bool TryGet(string contentId, out long storedLength)
		{
			return Objects.TryGetValue(contentId, out storedLength) && Recorded.Contains((contentId, storedLength));
		}
	}

	private sealed class ContentItem
	{
		public ContentItem(string sourcePath, string relativePath, BackupComponentGroup? component)
		{
			SourcePath = sourcePath;
			RelativePath = relativePath;
			Component = component;
		}

		public string SourcePath { get; }

		public string RelativePath { get; }

		public BackupComponentGroup? Component { get; }

		public bool Compress
			=> Component is null
				|| BackupEntryCompression.For(RelativePath) != System.IO.Compression.CompressionLevel.NoCompression;

		public long Size { get; set; }

		public string ContentId { get; set; } = string.Empty;

		public long? StoredLength { get; set; }

		public bool Skipped { get; set; }
	}
}
