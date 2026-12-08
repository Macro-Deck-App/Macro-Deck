using System.IO.Compression;
using MacroDeckHost.Infrastructure.Backups.Crypto;

namespace MacroDeckHost.Infrastructure.Backups.Store;

public static class BackupObjectCodec
{
	private const byte Raw = 0;
	private const byte Deflated = 1;

	public static async Task<(string ContentId, long Size)> Encode(
		Stream source,
		Stream destination,
		BackupStoreKeys keys,
		bool compress,
		IProgress<long>? progress,
		CancellationToken cancellationToken)
	{
		using var hash = keys.CreateContentIdHash();
		await using var encryptor = BackupPayloadCrypto.CreateEncryptor(destination,
			keys.ObjectKey,
			BackupStoreKeys.ObjectAssociatedData,
			true);
		encryptor.WriteByte(compress ? Deflated : Raw);

		var size = 0L;
		var buffer = new byte[81_920];
		await using (var target = compress ? new DeflateStream(encryptor, CompressionLevel.Fastest, true) : null)
		{
			while (true)
			{
				var read = await source.ReadAsync(buffer, cancellationToken);
				if (read == 0)
				{
					break;
				}

				size += read;
				hash.AppendData(buffer, 0, read);
				await (target ?? (Stream)encryptor).WriteAsync(buffer.AsMemory(0, read), cancellationToken);
				progress?.Report(read);
			}
		}

		encryptor.Finish();

		return (Convert.ToHexStringLower(hash.GetHashAndReset()), size);
	}

	// The store key is already open when an object is read, so a wrap that does not verify is damage
	// to the object, never a wrong recovery key.
	public static Stream Decode(Stream stored, BackupStoreKeys keys, string contentId, long size)
	{
		BackupDecryptingStream decryptor;
		try
		{
			decryptor = BackupPayloadCrypto.CreateDecryptor(stored,
				keys.ObjectKey,
				BackupStoreKeys.ObjectAssociatedData);
		}
		catch (BackupCryptoException e) when (e.Result == BackupDecryptResult.WrongKey)
		{
			stored.Dispose();
			throw new BackupCryptoException(BackupDecryptResult.Corrupt, "The stored content is damaged.");
		}
		catch
		{
			stored.Dispose();
			throw;
		}

		Stream content;
		try
		{
			content = decryptor.ReadByte() switch
			{
				Raw => decryptor,
				Deflated => new DeflateStream(decryptor, CompressionMode.Decompress),
				_ => throw new BackupCryptoException(BackupDecryptResult.Corrupt, "The stored content is damaged.")
			};
		}
		catch
		{
			decryptor.Dispose();
			throw;
		}

		return new VerifyingReadStream(content, keys.CreateContentIdHash(), contentId, size);
	}
}
