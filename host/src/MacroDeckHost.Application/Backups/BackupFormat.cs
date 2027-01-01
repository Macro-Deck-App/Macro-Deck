using SecureSnapshot;

namespace MacroDeckHost.Application.Backups;

public static class BackupFormat
{
	// Part of every backup users already have: changing a value makes all of them unreadable.
	public static SnapshotFormat Current { get; } = SnapshotFormat.Create(new SnapshotFormatOptions
	{
		Name = "MacroDeck",
		SnapshotExtension = BackupFileNames.SnapshotExtension,
		StreamMagic = "MDBK",
		KeyTextPrefix = "MDBK1",
		SeparateEntry = new SeparateEntry(BackupFileNames.DatabaseEntry, "database")
	});

	public static SnapshotLimits Limits { get; } = new()
	{
		MaxEntries = BackupArchiveLimits.MaxFiles + 1,
		MaxEntryBytes = BackupArchiveLimits.MaxSingleEntryBytes,
		MaxArchiveBytes = BackupArchiveLimits.MaxTotalPlaintextBytes,
		MaxContentIndexBytes = BackupArchiveLimits.MaxContentIndexBytes
	};
}
