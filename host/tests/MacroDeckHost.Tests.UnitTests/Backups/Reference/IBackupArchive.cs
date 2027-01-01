using MacroDeckHost.Application.Backups;

namespace MacroDeckHost.Tests.UnitTests.Backups.Reference;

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
