using MacroDeckHost.Application.Paths;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Persistence;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Backups;

public sealed record BackupStageTiming(
	BackupOperationStage Stage,
	double FromFraction,
	double ToFraction,
	double Seconds);

public sealed record BackupTimingProfile(long TotalBytes, IReadOnlyList<BackupStageTiming> Stages);

public interface IBackupTimingHistory
{
	BackupTimingProfile? Latest();

	void Record(BackupTimingProfile profile);
}

internal sealed class BackupTimingDocument
{
	public BackupTimingProfile? LastBackup { get; set; }
}

public sealed class BackupTimingHistory : IBackupTimingHistory
{
	private const string FileName = "backup-timings.json";

	private readonly IMacroDeckPaths _paths;
	private readonly DurableJsonFile _store;
	private readonly ILogger _logger;
	private readonly Lock _sync = new();

	private BackupTimingDocument? _document;

	public BackupTimingHistory(IMacroDeckPaths paths, ILogger logger)
	{
		_paths = paths;
		_logger = logger.ForContext<BackupTimingHistory>();
		_store = new DurableJsonFile("backup timings", PersistenceJsonOptions.Default, _logger);
	}

	public BackupTimingProfile? Latest()
	{
		lock (_sync)
		{
			return Load().LastBackup;
		}
	}

	public void Record(BackupTimingProfile profile)
	{
		lock (_sync)
		{
			var document = Load();
			document.LastBackup = profile;

			// The timings only feed an estimate: failing to keep them must never fail the backup itself.
			try
			{
				_store.Write(ResolvePath(), document);
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				_logger.Warning(e, "Failed to store the backup timings");
			}
		}
	}

	private BackupTimingDocument Load()
	{
		return _document ??= _store.Read<BackupTimingDocument>(ResolvePath(), false) ?? new BackupTimingDocument();
	}

	private string ResolvePath()
	{
		return Path.Combine(_paths.BackupsDirectory, FileName);
	}
}
