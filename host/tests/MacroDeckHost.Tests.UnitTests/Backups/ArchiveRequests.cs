using MacroDeckHost.Application.Backups;
using MacroDeckHost.Infrastructure.Backups.Store;
using SecureSnapshot.Archives;

namespace MacroDeckHost.Tests.UnitTests.Backups;

internal static class ArchiveRequests
{
	public static async Task<byte[]> Write(
		BackupArchiveManifest manifest,
		BackupSnapshotPlan plan,
		string databaseCopyPath,
		byte[] recoveryKey)
	{
		using var key = BackupRecoveryKeys.Open(recoveryKey);
		using var destination = new MemoryStream();
		await BackupArchive.WriteAsync(destination,
			new ArchiveWriteRequest
			{
				Manifest = BackupDocuments.ToLibrary(manifest),
				Files =
				[
					BackupDocuments.DatabaseSource(string.Empty,
						_ => ValueTask.FromResult<Stream>(File.OpenRead(databaseCopyPath))),
					.. plan.Files.Select(file => BackupDocuments.FileSource(file.RelativePath,
						file.Component,
						_ => ValueTask.FromResult<Stream>(File.OpenRead(file.AbsolutePath))))
				],
				CompleteIndex = BackupDocuments.CompleteIndex,
				Limits = BackupFormat.Limits
			},
			key);

		return destination.ToArray();
	}
}
