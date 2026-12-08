using MacroDeckHost.Application.Paths;
using MacroDeckHost.Infrastructure.Persistence;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Backups.Store;

internal sealed class BackupHealthDocument
{
	public Dictionary<Guid, BackupHealthEntry> Backups { get; set; } = [];
}

internal sealed class BackupHealthEntry
{
	public bool Unreadable { get; set; }

	public List<string> DamagedContentIds { get; set; } = [];
}

public sealed class BackupHealthRegistry
{
	private const string FileName = "backup-health.json";

	private readonly IMacroDeckPaths _paths;
	private readonly DurableJsonFile _file;
	private readonly Lock _sync = new();

	private BackupHealthDocument? _document;

	public BackupHealthRegistry(IMacroDeckPaths paths, ILogger logger)
	{
		_paths = paths;
		_file = new DurableJsonFile("backup health",
			PersistenceJsonOptions.Default,
			logger.ForContext<BackupHealthRegistry>());
	}

	public bool IsDamaged(Guid backupId)
	{
		lock (_sync)
		{
			return Load().Backups.ContainsKey(backupId);
		}
	}

	public bool IsUnreadable(Guid backupId)
	{
		lock (_sync)
		{
			return Load().Backups.TryGetValue(backupId, out var entry) && entry.Unreadable;
		}
	}

	public void MarkUnreadable(Guid backupId)
	{
		Change(document =>
		{
			var entry = Entry(document, backupId);
			if (entry.Unreadable)
			{
				return false;
			}

			entry.Unreadable = true;

			return true;
		});
	}

	public void MarkDamaged(Guid backupId, IEnumerable<string> contentIds)
	{
		Change(document =>
		{
			var entry = Entry(document, backupId);
			var added = false;
			foreach (var contentId in contentIds)
			{
				if (!entry.DamagedContentIds.Contains(contentId))
				{
					entry.DamagedContentIds.Add(contentId);
					added = true;
				}
			}

			return added;
		});
	}

	public void Clear(Guid backupId)
	{
		Change(document => document.Backups.Remove(backupId));
	}

	public void Healed(IReadOnlyCollection<string> contentIds)
	{
		if (contentIds.Count == 0)
		{
			return;
		}

		Change(document =>
		{
			var changed = false;
			foreach (var (backupId, entry) in document.Backups.ToList())
			{
				changed |= entry.DamagedContentIds.RemoveAll(contentIds.Contains) > 0;
				if (!entry.Unreadable && entry.DamagedContentIds.Count == 0)
				{
					document.Backups.Remove(backupId);
					changed = true;
				}
			}

			return changed;
		});
	}

	private static BackupHealthEntry Entry(BackupHealthDocument document, Guid backupId)
	{
		if (!document.Backups.TryGetValue(backupId, out var entry))
		{
			entry = new BackupHealthEntry();
			document.Backups[backupId] = entry;
		}

		return entry;
	}

	private void Change(Func<BackupHealthDocument, bool> change)
	{
		lock (_sync)
		{
			var document = Load();
			if (!change(document))
			{
				return;
			}

			Directory.CreateDirectory(_paths.BackupsDirectory);
			_file.Write(Path.Combine(_paths.BackupsDirectory, FileName), document);
		}
	}

	private BackupHealthDocument Load()
	{
		return _document ??= _file.Read<BackupHealthDocument>(Path.Combine(_paths.BackupsDirectory, FileName), false)
			?? new BackupHealthDocument();
	}
}
