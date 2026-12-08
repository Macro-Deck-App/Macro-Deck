using System.IO.Compression;
using System.Text.Json;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Infrastructure.Backups.Crypto;
using MacroDeckHost.Infrastructure.Persistence;

namespace MacroDeckHost.Infrastructure.Backups.Store;

public static class BackupSnapshotFile
{
	private static readonly JsonSerializerOptions _json = PersistenceJsonOptions.Default;

	public static async Task Write(
		Stream destination,
		BackupArchiveManifest manifest,
		BackupContentIndex index,
		ReadOnlyMemory<byte> snapshotKey,
		CancellationToken cancellationToken)
	{
		var indexBytes = JsonSerializer.SerializeToUtf8Bytes(index, _json);
		if (indexBytes.LongLength > BackupArchiveLimits.MaxContentIndexBytes)
		{
			throw new BackupCryptoException(BackupDecryptResult.TooLarge, "The backup holds too many files.");
		}

		var manifestBytes = JsonSerializer.SerializeToUtf8Bytes(manifest, _json);

		using var outer = new ZipArchive(destination, ZipArchiveMode.Create, true);

		var manifestEntry = outer.CreateEntry(BackupFileNames.ManifestEntry, CompressionLevel.Optimal);
		await using (var manifestStream = manifestEntry.Open())
		{
			await manifestStream.WriteAsync(manifestBytes, cancellationToken);
		}

		var payloadEntry = outer.CreateEntry(BackupFileNames.PayloadEntry, CompressionLevel.NoCompression);
		await using var payloadStream = payloadEntry.Open();
		await using var encryptor = BackupPayloadCrypto.CreateEncryptor(payloadStream,
			snapshotKey.Span,
			manifestBytes,
			true);

		using (var inner = new ZipArchive(encryptor, ZipArchiveMode.Create, true))
		{
			var entry = inner.CreateEntry(BackupFileNames.ContentIndexEntry, CompressionLevel.Optimal);
			await using var stream = entry.Open();
			await stream.WriteAsync(indexBytes, cancellationToken);
		}

		encryptor.Finish();
	}

	public static async Task<BackupContentIndex> ReadIndex(
		Stream snapshot,
		ReadOnlyMemory<byte> snapshotKey,
		IBackupArchiveReader reader,
		CancellationToken cancellationToken)
	{
		using var payload = new MemoryStream();
		try
		{
			await reader.DecryptPayload(snapshot, snapshotKey, payload, null, cancellationToken);
		}
		catch (BackupCryptoException e) when (e.Result == BackupDecryptResult.WrongKey)
		{
			throw new BackupCryptoException(BackupDecryptResult.Corrupt, "The backup is damaged.");
		}

		payload.Position = 0;

		using var inner = new ZipArchive(payload, ZipArchiveMode.Read);
		var read = await BackupContentIndexReader.Read(inner, cancellationToken);
		if (!read.Success)
		{
			throw new BackupCryptoException(BackupDecryptResult.Corrupt, "The backup is damaged.");
		}

		return read.Data!;
	}
}
