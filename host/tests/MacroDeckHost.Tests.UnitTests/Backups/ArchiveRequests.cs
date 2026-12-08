using MacroDeckHost.Application.Backups;

namespace MacroDeckHost.Tests.UnitTests.Backups;

internal static class ArchiveRequests
{
	public static BackupArchiveWriteRequest FromPlan(
		BackupArchiveManifest manifest,
		BackupSnapshotPlan plan,
		string databaseCopyPath)
	{
		return new BackupArchiveWriteRequest(manifest,
			[
				.. plan.Files.Select(file => new BackupArchiveSource(file.RelativePath,
					file.Component,
					_ => ValueTask.FromResult<Stream>(File.OpenRead(file.AbsolutePath))))
			],
			_ => ValueTask.FromResult<Stream>(File.OpenRead(databaseCopyPath)),
			plan.Skipped);
	}
}
