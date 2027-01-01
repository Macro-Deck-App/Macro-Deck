using System.Security.Cryptography;

namespace MacroDeckHost.Tests.UnitTests.Backups.Reference;

public sealed class BackupStoreKeys : IDisposable
{
	public const int StoreKeyBytes = 32;

	private static ReadOnlySpan<byte> ContentIdInfo => "MacroDeck.BackupStore.v1.content-id"u8;
	private static ReadOnlySpan<byte> ObjectInfo => "MacroDeck.BackupStore.v1.object"u8;
	private static ReadOnlySpan<byte> SnapshotInfo => "MacroDeck.BackupStore.v1.snapshot"u8;

	private readonly byte[] _contentIdKey;

	private BackupStoreKeys(byte[] contentIdKey, byte[] objectKey, byte[] snapshotKey)
	{
		_contentIdKey = contentIdKey;
		ObjectKey = objectKey;
		SnapshotKey = snapshotKey;
	}

	public byte[] ObjectKey { get; }

	public byte[] SnapshotKey { get; }

	public static ReadOnlySpan<byte> ObjectAssociatedData => ObjectInfo;

	public static BackupStoreKeys Derive(ReadOnlySpan<byte> storeKey)
	{
		return new BackupStoreKeys(Expand(storeKey, ContentIdInfo),
			Expand(storeKey, ObjectInfo),
			Expand(storeKey, SnapshotInfo));
	}

	// Keyed, so two stores never give the same id to the same content and an id reveals nothing
	// about the file it names to someone who only sees the store.
	public IncrementalHash CreateContentIdHash()
	{
		return IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, _contentIdKey);
	}

	public void Dispose()
	{
		CryptographicOperations.ZeroMemory(_contentIdKey);
		CryptographicOperations.ZeroMemory(ObjectKey);
		CryptographicOperations.ZeroMemory(SnapshotKey);
	}

	private static byte[] Expand(ReadOnlySpan<byte> storeKey, ReadOnlySpan<byte> info)
	{
		var key = new byte[StoreKeyBytes];
		HKDF.DeriveKey(HashAlgorithmName.SHA256, storeKey, key, default, info);

		return key;
	}
}
