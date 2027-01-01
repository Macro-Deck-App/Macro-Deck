using System.Security.Cryptography;
using System.Text.Json;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Backups.Storage;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups.Crypto;
using MacroDeckHost.Infrastructure.Persistence;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Backups.Store;

public sealed record BackupStoreLocation(
	IBackupStorageProvider Provider,
	Guid StoreId,
	string Prefix,
	BackupStoreDocument? Document);

public sealed class OpenBackupStore : IDisposable
{
	public OpenBackupStore(BackupStoreLocation location, BackupStoreKeys keys)
	{
		Provider = location.Provider;
		StoreId = location.StoreId;
		Prefix = location.Prefix;
		RecoveryKeyId = location.Document!.RecoveryKeyId;
		Keys = keys;
	}

	public IBackupStorageProvider Provider { get; }

	public Guid StoreId { get; }

	public string Prefix { get; }

	public string RecoveryKeyId { get; }

	public BackupStoreKeys Keys { get; }

	public string ObjectStorageId(string contentId)
	{
		return Prefix + BackupFileNames.StoreObjectsFolder + contentId;
	}

	public void Dispose()
	{
		Keys.Dispose();
	}
}

public sealed record BackupStoreSnapshot(string StorageId, BackupArchiveManifest Manifest, BackupContentIndex Index);

public sealed class BackupStoreContents
{
	public List<BackupStoreSnapshot> Snapshots { get; } = [];

	public List<Guid> Undecryptable { get; } = [];

	public bool HasUnknownReferences { get; set; }

	public HashSet<string> Live { get; } = new(StringComparer.Ordinal);

	public HashSet<(string ContentId, long StoredLength)> Recorded { get; } = [];
}

public sealed class BackupContentStore
{
	private const int MaxStoreDocumentBytes = 64 * 1024;

	private static readonly JsonSerializerOptions _json = PersistenceJsonOptions.RejectNulls;

	private readonly IBackupArchiveReader _archiveReader;
	private readonly BackupHealthRegistry _health;
	private readonly TimeProvider _time;
	private readonly ILogger _logger;

	public BackupContentStore(
		IBackupArchiveReader archiveReader,
		BackupHealthRegistry health,
		TimeProvider time,
		ILogger logger)
	{
		_archiveReader = archiveReader;
		_health = health;
		_time = time;
		_logger = logger.ForContext<BackupContentStore>();
	}

	public static bool IsSnapshot(string storageId)
	{
		return storageId.StartsWith(BackupFileNames.StorePrefix, StringComparison.Ordinal)
			&& storageId.EndsWith(BackupFileNames.SnapshotExtension, StringComparison.OrdinalIgnoreCase);
	}

	public static Guid? StoreIdOf(string storageId)
	{
		var segments = storageId.Split('/');

		return segments.Length > 1 && Guid.TryParseExact(segments[1], "N", out var storeId) ? storeId : null;
	}

	public static async Task<IReadOnlyList<BackupStoreLocation>> ListStores(
		IBackupStorageProvider provider,
		CancellationToken cancellationToken)
	{
		var stores = new List<BackupStoreLocation>();

		await foreach (var prefix in provider.ListPrefixes(BackupFileNames.StorePrefix, cancellationToken))
		{
			if (StoreIdOf(prefix) is not { } storeId)
			{
				continue;
			}

			var document = await ReadDocument(provider, prefix + BackupFileNames.StoreDocumentName, cancellationToken)
				?? await ReadDocument(provider, prefix + BackupFileNames.StoreDocumentCopyName, cancellationToken);

			stores.Add(new BackupStoreLocation(provider,
				storeId,
				prefix,
				document?.StoreId == storeId ? document : null));
		}

		return stores;
	}

	public static async Task<BackupStoreLocation?> Find(
		IBackupStorageProvider provider,
		Guid storeId,
		CancellationToken cancellationToken)
	{
		var stores = await ListStores(provider, cancellationToken);

		return stores.FirstOrDefault(store => store.StoreId == storeId);
	}

	public static OpenBackupStore? Open(BackupStoreLocation location, ReadOnlySpan<byte> recoveryKey)
	{
		var storeKey = location.Document?.TryOpen(recoveryKey);
		if (storeKey is null)
		{
			return null;
		}

		try
		{
			return new OpenBackupStore(location, BackupStoreKeys.Derive(storeKey));
		}
		finally
		{
			CryptographicOperations.ZeroMemory(storeKey);
		}
	}

	// One store belongs to one recovery key: a key the stores on disk do not know starts a new store.
	public async Task<OpenBackupStore> OpenActive(
		IBackupStorageProvider provider,
		ReadOnlyMemory<byte> recoveryKey,
		CancellationToken cancellationToken)
	{
		var recoveryKeyId = BackupKeyDerivation.DeriveKeyId(recoveryKey.Span);

		foreach (var location in await ListStores(provider, cancellationToken))
		{
			if (string.Equals(location.Document?.RecoveryKeyId, recoveryKeyId, StringComparison.Ordinal)
				&& Open(location, recoveryKey.Span) is { } opened)
			{
				return opened;
			}
		}

		return await Create(provider, recoveryKey, cancellationToken);
	}

	public static async Task<IReadOnlyList<BackupStorageObject>> ListSnapshotFiles(
		IBackupStorageProvider provider,
		string storePrefix,
		CancellationToken cancellationToken)
	{
		var files = new List<BackupStorageObject>();

		await foreach (var file in provider.List(storePrefix + BackupFileNames.StoreSnapshotsFolder, cancellationToken))
		{
			if (file.Name.EndsWith(BackupFileNames.SnapshotExtension, StringComparison.OrdinalIgnoreCase))
			{
				files.Add(file);
			}
		}

		return files;
	}

	public async Task<BackupStoreContents> ReadContents(OpenBackupStore store, CancellationToken cancellationToken)
	{
		var contents = new BackupStoreContents();

		foreach (var file in await ListSnapshotFiles(store.Provider, store.Prefix, cancellationToken))
		{
			var manifest = await ReadManifest(store.Provider, file.StorageId, cancellationToken);
			if (manifest is null && !await HasManifest(store.Provider, file.StorageId, cancellationToken))
			{
				continue;
			}

			BackupContentIndex index;
			try
			{
				index = await ReadIndex(store, file.StorageId, cancellationToken);
			}
			catch (BackupCryptoException)
			{
				contents.HasUnknownReferences = true;
				if (manifest is not null)
				{
					contents.Undecryptable.Add(manifest.BackupId);
				}

				continue;
			}

			if (manifest is not null)
			{
				contents.Snapshots.Add(new BackupStoreSnapshot(file.StorageId, manifest, index));
			}

			foreach (var (contentId, storedLength) in References(index))
			{
				contents.Live.Add(contentId);
				contents.Recorded.Add((contentId, storedLength));
			}
		}

		return contents;
	}

	public static IEnumerable<(string ContentId, long StoredLength)> References(BackupContentIndex index)
	{
		if (index.Database is { ContentId: { } databaseId, StoredLength: { } databaseLength })
		{
			yield return (databaseId, databaseLength);
		}

		foreach (var entry in index.Entries)
		{
			if (entry is { ContentId: { } contentId, StoredLength: { } storedLength })
			{
				yield return (contentId, storedLength);
			}
		}
	}

	public static async Task<Dictionary<string, long>> ListObjects(
		OpenBackupStore store,
		CancellationToken cancellationToken)
	{
		var objects = new Dictionary<string, long>(StringComparer.Ordinal);

		await foreach (var obj in store.Provider.List(store.Prefix + BackupFileNames.StoreObjectsFolder,
			cancellationToken))
		{
			objects[obj.Name] = obj.SizeBytes;
		}

		return objects;
	}

	public static async Task<long> WriteObject(
		OpenBackupStore store,
		string contentId,
		string stagedPath,
		CancellationToken cancellationToken)
	{
		var written = await WriteStaged(store.Provider,
			store.ObjectStorageId(contentId),
			stagedPath,
			cancellationToken);

		return written.SizeBytes;
	}

	// A missing object is damage to the backup. A provider that cannot answer is not, so it is
	// reported as a storage failure and nothing is concluded about the object.
	public static async Task<Stream> OpenObject(
		OpenBackupStore store,
		string contentId,
		long size,
		CancellationToken cancellationToken)
	{
		var opened = await store.Provider.OpenRead(store.ObjectStorageId(contentId), cancellationToken);
		if (!opened.Success)
		{
			if (opened.Error == BackupError.NotFound)
			{
				throw new BackupCryptoException(BackupDecryptResult.Corrupt,
					"Stored content of the backup is missing.");
			}

			throw new BackupStoreException(opened.Error!.Value, opened.ErrorMessage ?? "The backup storage failed.");
		}

		return BackupObjectCodec.Decode(opened.Data!, store.Keys, contentId, size);
	}

	public static async Task<BackupStorageObject> WriteSnapshot(
		OpenBackupStore store,
		BackupArchiveManifest manifest,
		BackupContentIndex index,
		string stagingDirectory,
		CancellationToken cancellationToken)
	{
		var stagedPath = Path.Combine(stagingDirectory, "snapshot.tmp");
		await using (var staged = new FileStream(stagedPath, FileMode.Create, FileAccess.Write, FileShare.None))
		{
			await BackupSnapshotFile.Write(staged, manifest, index, store.Keys.SnapshotKey, cancellationToken);
			await staged.FlushAsync(cancellationToken);
			staged.Flush(true);
		}

		var name = $"{manifest.CreatedAt:yyyyMMddTHHmmssZ}-{manifest.BackupId:N}{BackupFileNames.SnapshotExtension}";

		return await WriteStaged(store.Provider,
			store.Prefix + BackupFileNames.StoreSnapshotsFolder + name,
			stagedPath,
			cancellationToken);
	}

	public async Task<BackupArchiveManifest?> ReadManifest(
		IBackupStorageProvider provider,
		string storageId,
		CancellationToken cancellationToken)
	{
		await using var stream = await OpenRequired(provider, storageId, cancellationToken);

		return _archiveReader.ReadManifest(stream);
	}

	private async Task<bool> HasManifest(
		IBackupStorageProvider provider,
		string storageId,
		CancellationToken cancellationToken)
	{
		await using var stream = await OpenRequired(provider, storageId, cancellationToken);

		return _archiveReader.HasManifest(stream);
	}

	public async Task<BackupContentIndex> ReadIndex(
		OpenBackupStore store,
		string storageId,
		CancellationToken cancellationToken)
	{
		await using var stream = await OpenRequired(store.Provider, storageId, cancellationToken);

		try
		{
			return await BackupSnapshotFile.ReadIndex(stream,
				store.Keys.SnapshotKey,
				_archiveReader,
				cancellationToken);
		}
		catch (InvalidDataException e)
		{
			throw new BackupCryptoException(BackupDecryptResult.Corrupt, e.Message);
		}
	}

	public static async Task<long> MeasureStorage(IBackupStorageProvider provider, CancellationToken cancellationToken)
	{
		var total = 0L;

		await foreach (var archive in provider.List(string.Empty, cancellationToken))
		{
			total += archive.SizeBytes;
		}

		await foreach (var prefix in provider.ListPrefixes(BackupFileNames.StorePrefix, cancellationToken))
		{
			string[] folders =
			[
				prefix,
				prefix + BackupFileNames.StoreObjectsFolder,
				prefix + BackupFileNames.StoreSnapshotsFolder
			];

			foreach (var folder in folders)
			{
				await foreach (var obj in provider.List(folder, cancellationToken))
				{
					total += obj.SizeBytes;
				}
			}
		}

		return total;
	}

	// Deletes only what is proven unusable or unreferenced. A read or delete that fails for any other
	// reason ends the pass for that store, because a file that could not be read proves nothing.
	public async Task Cleanup(
		IBackupStorageProvider provider,
		byte[]? localRecoveryKey,
		CancellationToken cancellationToken)
	{
		foreach (var location in await ListStores(provider, cancellationToken))
		{
			try
			{
				await CleanupStore(location, localRecoveryKey, cancellationToken);
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException or BackupStoreException)
			{
				_logger.Warning(e, "The backup store {StoreId} was not cleaned up", location.StoreId);
			}
		}
	}

	private async Task CleanupStore(
		BackupStoreLocation location,
		byte[]? localRecoveryKey,
		CancellationToken cancellationToken)
	{
		var provider = location.Provider;
		var remaining = 0;

		foreach (var file in await ListSnapshotFiles(provider, location.Prefix, cancellationToken))
		{
			if (await HasManifest(provider, file.StorageId, cancellationToken))
			{
				remaining++;
				continue;
			}

			// The manifest authenticates the snapshot, so a file without a readable one can never be opened.
			_logger.Warning("Removing the backup file {StorageId}: its description cannot be read", file.StorageId);
			Ensure(await provider.Delete(file.StorageId, cancellationToken));
		}

		if (remaining == 0)
		{
			await RemoveStore(location, cancellationToken);
			return;
		}

		if (localRecoveryKey is null)
		{
			return;
		}

		using var store = Open(location, localRecoveryKey);
		if (store is null)
		{
			return;
		}

		var contents = await ReadContents(store, cancellationToken);
		foreach (var backupId in contents.Undecryptable)
		{
			_health.MarkUnreadable(backupId);
		}

		// What an unreadable backup refers to is unknown, so nothing may be treated as unreferenced.
		if (contents.HasUnknownReferences)
		{
			return;
		}

		foreach (var contentId in (await ListObjects(store, cancellationToken)).Keys)
		{
			if (!contents.Live.Contains(contentId))
			{
				Ensure(await provider.Delete(store.ObjectStorageId(contentId), cancellationToken));
			}
		}
	}

	private async Task RemoveStore(BackupStoreLocation location, CancellationToken cancellationToken)
	{
		var provider = location.Provider;
		string[] folders = [location.Prefix + BackupFileNames.StoreObjectsFolder, location.Prefix];

		foreach (var folder in folders)
		{
			var objects = new List<string>();
			await foreach (var obj in provider.List(folder, cancellationToken))
			{
				objects.Add(obj.StorageId);
			}

			foreach (var storageId in objects)
			{
				Ensure(await provider.Delete(storageId, cancellationToken));
			}
		}

		_logger.Information("Removed the empty backup store {StoreId}", location.StoreId);
	}

	private async Task<OpenBackupStore> Create(
		IBackupStorageProvider provider,
		ReadOnlyMemory<byte> recoveryKey,
		CancellationToken cancellationToken)
	{
		var storeId = Guid.NewGuid();
		var prefix = $"{BackupFileNames.StorePrefix}{storeId:N}/";
		var storeKey = RandomNumberGenerator.GetBytes(BackupStoreKeys.StoreKeyBytes);

		try
		{
			var document = BackupStoreDocument.Create(storeId, storeKey, recoveryKey.Span, _time.GetUtcNow());
			var bytes = JsonSerializer.SerializeToUtf8Bytes(document, _json);

			// The copy is written first: a store that lost its only key wrap could never be read again.
			string[] names = [BackupFileNames.StoreDocumentCopyName, BackupFileNames.StoreDocumentName];
			foreach (var name in names)
			{
				var written = await provider.Write(new BackupStorageWriteRequest(prefix + name,
						bytes.LongLength,
						(destination, ct) => destination.WriteAsync(bytes, ct).AsTask()),
					cancellationToken);
				if (!written.Success)
				{
					throw new BackupStoreException(written.Error!.Value,
						written.ErrorMessage ?? "The backup storage failed.");
				}
			}

			_logger.Information("Created the backup store {StoreId}", storeId);

			return new OpenBackupStore(new BackupStoreLocation(provider, storeId, prefix, document),
				BackupStoreKeys.Derive(storeKey));
		}
		finally
		{
			CryptographicOperations.ZeroMemory(storeKey);
		}
	}

	private static async Task<BackupStoreDocument?> ReadDocument(
		IBackupStorageProvider provider,
		string storageId,
		CancellationToken cancellationToken)
	{
		var opened = await provider.OpenRead(storageId, cancellationToken);
		if (!opened.Success)
		{
			return null;
		}

		await using var stream = opened.Data!;
		using var buffer = new MemoryStream();
		if (!await BackupContentIndexReader.CopyBounded(stream, buffer, MaxStoreDocumentBytes, cancellationToken))
		{
			return null;
		}

		try
		{
			return JsonSerializer.Deserialize<BackupStoreDocument>(buffer.ToArray(), _json);
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static async Task<BackupStorageObject> WriteStaged(
		IBackupStorageProvider provider,
		string storageId,
		string stagedPath,
		CancellationToken cancellationToken)
	{
		var written = await provider.Write(new BackupStorageWriteRequest(storageId,
				new FileInfo(stagedPath).Length,
				async (destination, ct) =>
				{
					await using var source = File.OpenRead(stagedPath);
					await source.CopyToAsync(destination, ct);
				},
				stagedPath),
			cancellationToken);

		return written.Success
			? written.Data!
			: throw new BackupStoreException(written.Error!.Value,
				written.ErrorMessage ?? "The backup storage failed.");
	}

	private static async Task<Stream> OpenRequired(
		IBackupStorageProvider provider,
		string storageId,
		CancellationToken cancellationToken)
	{
		var opened = await provider.OpenRead(storageId, cancellationToken);

		return opened.Success
			? opened.Data!
			: throw new BackupStoreException(opened.Error!.Value, opened.ErrorMessage ?? "The backup storage failed.");
	}

	private static void Ensure(Result<BackupError> result)
	{
		if (!result.Success)
		{
			throw new BackupStoreException(result.Error!.Value, result.ErrorMessage ?? "The backup storage failed.");
		}
	}
}
