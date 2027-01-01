using System.IO.Compression;
using System.Text.Json;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Infrastructure.Backups.Crypto;
using MacroDeckHost.Infrastructure.Persistence;

namespace MacroDeckHost.Infrastructure.Backups;

public sealed class BackupArchiveReader : IBackupArchiveReader
{
	public BackupArchiveManifest? ReadManifest(Stream archive)
	{
		var (manifest, complete) = ReadManifestEntry(archive);

		return complete ? manifest : null;
	}

	public bool HasManifest(Stream archive)
	{
		return ReadManifestEntry(archive).Manifest is not null;
	}

	private static (BackupArchiveManifest? Manifest, bool Complete) ReadManifestEntry(Stream archive)
	{
		try
		{
			using var outer = new ZipArchive(archive, ZipArchiveMode.Read, true);

			if (outer.Entries.Count > BackupArchiveLimits.MaxOuterEntries)
			{
				return default;
			}

			var entry = outer.GetEntry(BackupFileNames.ManifestEntry);
			if (entry is null || entry.Length > BackupArchiveLimits.MaxManifestBytes)
			{
				return default;
			}

			using var stream = entry.Open();
			using var buffer = new MemoryStream();
			stream.CopyTo(buffer);

			var manifest = JsonSerializer.Deserialize<BackupArchiveManifest>(buffer.ToArray(),
				PersistenceJsonOptions.Default);

			// A newer format may use null where this one does not. It is refused for its version instead.
			return (manifest,
				manifest is not null
				&& (manifest.FormatVersion > BackupArchiveManifest.CurrentFormatVersion
					|| IsComplete(manifest, buffer.ToArray())));
		}
		catch (Exception e) when (e is InvalidDataException or JsonException)
		{
			return default;
		}
	}

	private static bool IsComplete(BackupArchiveManifest manifest, byte[] json)
	{
		try
		{
			JsonSerializer.Deserialize<BackupArchiveManifest>(json, PersistenceJsonOptions.RejectNulls);
		}
		catch (JsonException)
		{
			return false;
		}

		// An enum value written as a number is accepted whatever the number is.
		return Enum.IsDefined(manifest.Trigger) && manifest.Components.All(Enum.IsDefined);
	}

	public async Task DecryptPayload(
		Stream archive,
		ReadOnlyMemory<byte> recoveryKey,
		string destinationPath,
		IProgress<long>? bytesProcessed = null,
		CancellationToken cancellationToken = default)
	{
		await using var destination = new FileStream(destinationPath,
			FileMode.Create,
			FileAccess.Write,
			FileShare.None);
		await DecryptPayload(archive, recoveryKey, destination, bytesProcessed, cancellationToken);
	}

	public async Task DecryptPayload(
		Stream archive,
		ReadOnlyMemory<byte> recoveryKey,
		Stream destination,
		IProgress<long>? bytesProcessed = null,
		CancellationToken cancellationToken = default)
	{
		using var outer = new ZipArchive(archive, ZipArchiveMode.Read, true);

		var manifestEntry = outer.GetEntry(BackupFileNames.ManifestEntry)
			?? throw new BackupCryptoException(BackupDecryptResult.Corrupt, "The archive has no manifest.");
		var payloadEntry = outer.GetEntry(BackupFileNames.PayloadEntry)
			?? throw new BackupCryptoException(BackupDecryptResult.Corrupt, "The archive has no payload.");

		if (payloadEntry.Length > BackupArchiveLimits.MaxPayloadBytes)
		{
			throw new BackupCryptoException(BackupDecryptResult.TooLarge, "The archive payload is too large.");
		}

		// .NET 11 checks each entry's CRC while it is read; a damaged entry is a corrupt archive, as before.
		try
		{
			byte[] manifestBytes;
			await using (var manifestStream = manifestEntry.Open())
			{
				using var buffer = new MemoryStream();
				await manifestStream.CopyToAsync(buffer, cancellationToken);
				manifestBytes = buffer.ToArray();
			}

			await using var payloadStream = payloadEntry.Open();
			await using var decryptor = BackupPayloadCrypto.CreateDecryptor(payloadStream,
				recoveryKey.Span,
				manifestBytes,
				true);
			var chunk = new byte[81_920];
			var total = 0L;

			while (true)
			{
				var read = await decryptor.ReadAsync(chunk, cancellationToken);
				if (read == 0)
				{
					break;
				}

				total += read;
				if (total > BackupArchiveLimits.MaxTotalPlaintextBytes)
				{
					throw new BackupCryptoException(BackupDecryptResult.TooLarge,
						"The archive expands beyond the supported size.");
				}

				await destination.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
				bytesProcessed?.Report(read);
			}

			await destination.FlushAsync(cancellationToken);
		}
		catch (InvalidDataException e)
		{
			throw new BackupCryptoException(BackupDecryptResult.Corrupt, $"The archive is corrupt: {e.Message}");
		}
	}
}
