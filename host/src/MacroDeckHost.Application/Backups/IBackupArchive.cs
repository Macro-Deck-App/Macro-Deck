using MacroDeckHost.Domain.Enums;

namespace MacroDeckHost.Application.Backups;

public sealed record BackupArchiveSource(
	string RelativePath,
	BackupComponentGroup Component,
	Func<CancellationToken, ValueTask<Stream>> Open);

public sealed record BackupArchiveWriteRequest(
	BackupArchiveManifest Manifest,
	IReadOnlyList<BackupArchiveSource> Files,
	Func<CancellationToken, ValueTask<Stream>> OpenDatabase,
	IReadOnlyList<BackupSkippedEntry> Skipped,
	IProgress<long>? BytesProcessed = null,
	IProgress<int>? EntriesProcessed = null);

public interface IBackupArchiveWriter
{
	Task<BackupContentIndex> Write(
		Stream destination,
		BackupArchiveWriteRequest request,
		ReadOnlyMemory<byte> recoveryKey,
		CancellationToken cancellationToken = default);
}

public interface IBackupArchiveReader
{
	/// <summary>
	/// Reads the plaintext manifest without any key material, so a foreign archive can be listed and
	/// described before the user is asked for its recovery key. Null when it is missing or incomplete.
	/// </summary>
	BackupArchiveManifest? ReadManifest(Stream archive);

	/// <summary>
	/// Whether there is a manifest at all, even one <see cref="ReadManifest"/> refuses as incomplete.
	/// </summary>
	bool HasManifest(Stream archive);

	/// <summary>
	/// Decrypts and authenticates the whole payload into <paramref name="destinationPath"/>, verifying
	/// every segment. Throws <c>BackupCryptoException</c> for an archive that fails authentication.
	/// </summary>
	Task DecryptPayload(
		Stream archive,
		ReadOnlyMemory<byte> recoveryKey,
		string destinationPath,
		IProgress<long>? bytesProcessed = null,
		CancellationToken cancellationToken = default);

	Task DecryptPayload(
		Stream archive,
		ReadOnlyMemory<byte> recoveryKey,
		Stream destination,
		IProgress<long>? bytesProcessed = null,
		CancellationToken cancellationToken = default);
}
