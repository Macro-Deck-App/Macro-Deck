using System.Text;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups.Store;
using SecureSnapshot;

namespace MacroDeckHost.Infrastructure.Backups;

public sealed partial class BackupService
{
	private async Task<(long Bytes, int Files)> ExpectNewContent(
		BackupSnapshotPlan plan,
		long databaseBytes,
		CancellationToken cancellationToken)
	{
		// Only backups made with the current recovery key share a store, and content, with the next one.
		var previous = (await _catalog.List(cancellationToken))
			.Where(backup => backup.DecryptableLocally && BackupSnapshotStores.IsSnapshot(backup.StorageId))
			.Select(backup => (DateTimeOffset?)backup.CreatedAt)
			.Max();
		if (previous is not { } since)
		{
			return (plan.TotalBytes + databaseBytes, plan.Files.Count + 1);
		}

		var changed = plan.Files
			.Select(file => new FileInfo(file.AbsolutePath))
			.Where(file => file.Exists && file.LastWriteTimeUtc > since.UtcDateTime)
			.ToList();

		return (changed.Sum(file => file.Length) + databaseBytes, changed.Count + 1);
	}

	private List<SnapshotSource> ContentOf(
		CreateRun run,
		BackupSnapshotPlan plan,
		string databaseCopyPath,
		string schemaVersion)
	{
		var sources = new List<SnapshotSource>(plan.Files.Count + plan.Skipped.Count + 1)
		{
			BackupDocuments.DatabaseSource(schemaVersion,
				_ => ValueTask.FromResult<Stream>(OpenDatabaseCopy(run, databaseCopyPath)))
		};

		var files = plan.Files
			.Select(file => (Path: StoredPath(file.RelativePath), File: (BackupSnapshotFile?)file))
			.Concat(plan.Skipped.Select(skipped => (Path: StoredPath(skipped.Path), File: (BackupSnapshotFile?)null)))
			.ToList();
		var folders = files
			.Where(item => BackupArchiveLimits.IsSafeEntryPath(item.Path))
			.SelectMany(item => FoldersOf(item.Path))
			.ToHashSet(StringComparer.Ordinal);
		var taken = new HashSet<string>(StringComparer.Ordinal);

		foreach (var (path, file) in files)
		{
			// Names with a backslash on macOS and Linux read as folders here and can collide with real ones.
			if (!BackupArchiveLimits.IsSafeEntryPath(path) || folders.Contains(path) || !taken.Add(path))
			{
				_logger.Warning("The file {Path} has a name a backup cannot hold and was left out", path);
				run.LeftOut++;
				continue;
			}

			// A source that cannot be opened is how the library records a file as skipped.
			sources.Add(file is null
				? new SnapshotSource(path, _ => throw new IOException("The file could not be read."))
				: BackupDocuments.FileSource(path,
					file.Component,
					_ => ValueTask.FromResult<Stream>(OpenFile(run, file.AbsolutePath))));
		}

		return sources;
	}

	// Windows allows half a surrogate pair in a name, which no text encoding can hold.
	private static string StoredPath(string path)
	{
		return Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(path));
	}

	private static IEnumerable<string> FoldersOf(string path)
	{
		for (var end = path.LastIndexOf('/'); end > 0; end = path.LastIndexOf('/', end - 1))
		{
			yield return path[..end];
		}
	}

	private FileStream OpenDatabaseCopy(CreateRun run, string path)
	{
		try
		{
			return OpenFile(run, path);
		}
		catch (IOException e) when (BackupFileLockedException.IsLockViolation(e))
		{
			throw new BackupFileLockedException(path, e);
		}
	}

	private FileStream OpenFile(CreateRun run, string path)
	{
		var opened = File.OpenRead(path);
		if (!run.Work.ScanComplete)
		{
			ReportScan(run, run.Work.ScanFile());
		}

		return opened;
	}

	private void ReportScan(CreateRun run, double fraction)
	{
		ReportProgress(run,
			BackupOperationStage.CreatingSnapshot,
			fraction,
			run.Work.Scanned,
			run.Work.TotalBytes);
	}

	private void ReportSave(CreateRun run, double fraction)
	{
		ReportProgress(run, BackupOperationStage.Saving, fraction, run.Work.Written, run.Work.NewBytes);
	}

	private void ContentWritten(CreateRun run, string contentId)
	{
		run.Written[contentId] = run.Work.Written - run.AssignedBytes;
		run.AssignedBytes = run.Work.Written;
		ReportSave(run, run.Work.CompleteFile());
	}

	private void ContentReadBack(CreateRun run, string contentId)
	{
		ReportValidate(run, run.Work.Validate(run.Written.GetValueOrDefault(contentId)));
	}

	private void ReportValidate(CreateRun run, double fraction)
	{
		ReportProgress(run,
			BackupOperationStage.Validating,
			fraction,
			run.Work.Validated,
			run.Work.NewBytes);
	}

	private sealed class ByteStep : IProgress<long>
	{
		private readonly Action<long> _advanced;

		public ByteStep(Action<long> advanced)
		{
			_advanced = advanced;
		}

		public void Report(long value)
		{
			_advanced(value);
		}
	}

	private sealed class CreateRun
	{
		public CreateRun(Guid operationId, BackupTrigger trigger, Guid backupId, BackupWorkProgress work)
		{
			OperationId = operationId;
			Trigger = trigger;
			BackupId = backupId;
			Work = work;
		}

		public Guid OperationId { get; }

		public BackupTrigger Trigger { get; }

		public Guid BackupId { get; }

		public BackupWorkProgress Work { get; }

		public Dictionary<string, long> Written { get; } = new(StringComparer.Ordinal);

		public long AssignedBytes { get; set; }

		public int LeftOut { get; set; }
	}
}
