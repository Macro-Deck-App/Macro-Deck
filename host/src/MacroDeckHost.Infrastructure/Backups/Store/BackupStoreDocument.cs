using System.Security.Cryptography;
using System.Text;
using MacroDeckHost.Infrastructure.Backups.Crypto;
using MacroDeckHost.Infrastructure.Security.KeyRing.Crypto;

namespace MacroDeckHost.Infrastructure.Backups.Store;

public sealed class BackupStoreDocument
{
	public const int CurrentVersion = 1;

	private static ReadOnlySpan<byte> WrapInfo => "MacroDeck.BackupStore.v1.wrap"u8;

	public int Version { get; set; } = CurrentVersion;

	public Guid StoreId { get; set; }

	public string RecoveryKeyId { get; set; } = string.Empty;

	public DateTimeOffset CreatedAt { get; set; }

	public string Salt { get; set; } = string.Empty;

	public string Nonce { get; set; } = string.Empty;

	public string Ciphertext { get; set; } = string.Empty;

	public string Tag { get; set; } = string.Empty;

	public static BackupStoreDocument Create(
		Guid storeId,
		ReadOnlySpan<byte> storeKey,
		ReadOnlySpan<byte> recoveryKey,
		DateTimeOffset createdAt)
	{
		var recoveryKeyId = BackupKeyDerivation.DeriveKeyId(recoveryKey);
		var salt = RandomNumberGenerator.GetBytes(BackupKeyDerivation.SaltBytes);
		var wrappingKey = DeriveWrappingKey(recoveryKey, salt);

		try
		{
			var sealedValue = KeyRingAead.Seal(wrappingKey,
				storeKey,
				AssociatedData(CurrentVersion, storeId, recoveryKeyId));

			return new BackupStoreDocument
			{
				StoreId = storeId,
				RecoveryKeyId = recoveryKeyId,
				CreatedAt = createdAt,
				Salt = Convert.ToBase64String(salt),
				Nonce = Convert.ToBase64String(sealedValue.Nonce),
				Ciphertext = Convert.ToBase64String(sealedValue.Ciphertext),
				Tag = Convert.ToBase64String(sealedValue.Tag)
			};
		}
		finally
		{
			CryptographicOperations.ZeroMemory(wrappingKey);
		}
	}

	public byte[]? TryOpen(ReadOnlySpan<byte> recoveryKey)
	{
		if (Version != CurrentVersion)
		{
			return null;
		}

		byte[] salt;
		KeyRingSealed sealedValue;
		try
		{
			salt = Convert.FromBase64String(Salt);
			sealedValue = new KeyRingSealed(Convert.FromBase64String(Nonce),
				Convert.FromBase64String(Ciphertext),
				Convert.FromBase64String(Tag));
		}
		catch (FormatException)
		{
			return null;
		}

		var wrappingKey = DeriveWrappingKey(recoveryKey, salt);
		try
		{
			var storeKey = KeyRingAead.TryOpen(wrappingKey,
				sealedValue,
				AssociatedData(Version, StoreId, RecoveryKeyId));

			return storeKey is { Length: BackupStoreKeys.StoreKeyBytes } ? storeKey : null;
		}
		finally
		{
			CryptographicOperations.ZeroMemory(wrappingKey);
		}
	}

	private static byte[] DeriveWrappingKey(ReadOnlySpan<byte> recoveryKey, ReadOnlySpan<byte> salt)
	{
		var key = new byte[BackupKeyDerivation.KeyBytes];
		HKDF.DeriveKey(HashAlgorithmName.SHA256, recoveryKey, key, salt, WrapInfo);

		return key;
	}

	// Binds the wrap to the store and the recovery key it names, so it cannot be moved to another store.
	private static byte[] AssociatedData(int version, Guid storeId, string recoveryKeyId)
	{
		return Encoding.UTF8.GetBytes($"{version}:{storeId:N}:{recoveryKeyId}");
	}
}
