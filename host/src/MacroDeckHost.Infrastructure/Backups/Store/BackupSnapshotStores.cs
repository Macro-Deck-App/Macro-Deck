using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Backups.Storage;
using MacroDeckHost.Application.Paths;
using SecureSnapshot;
using SecureSnapshot.Store;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Backups.Store;

public sealed class BackupSnapshotStores
{
	private readonly BackupHealthRegistry _health;
	private readonly IMacroDeckPaths _paths;
	private readonly ILogger _logger;

	public BackupSnapshotStores(BackupHealthRegistry health, IMacroDeckPaths paths, ILogger logger)
	{
		_health = health;
		_paths = paths;
		_logger = logger.ForContext<BackupSnapshotStores>();
	}

	public static bool IsSnapshot(string storageId)
	{
		return storageId.StartsWith(BackupFileNames.StorePrefix, StringComparison.Ordinal)
			&& storageId.EndsWith(BackupFileNames.SnapshotExtension, StringComparison.OrdinalIgnoreCase);
	}

	// Not shared: an instance runs one operation at a time, so reading a backup would wait for one being
	// created. IBackupOperationGate already keeps the operations that change a store apart.
	internal SnapshotStore Open(BackupStorageAdapter storage)
	{
		return new SnapshotStore(storage,
			BackupFormat.Current,
			Path.Combine(_paths.BackupsDirectory, BackupService.StagingDirectoryName),
			new SnapshotStoreOptions { Prefix = BackupFileNames.StorePrefix, Limits = BackupFormat.Limits });
	}

	public async Task Cleanup(
		IBackupStorageProvider provider,
		byte[]? localRecoveryKey,
		CancellationToken cancellationToken)
	{
		using var key = localRecoveryKey is null ? null : BackupRecoveryKeys.Open(localRecoveryKey);
		var prefixes = await provider.ListPrefixes(BackupFileNames.StorePrefix, cancellationToken)
			.ToListAsync(cancellationToken);

		foreach (var prefix in prefixes)
		{
			try
			{
				await CleanupStore(provider, prefix, key, cancellationToken);
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecureSnapshotException)
			{
				_logger.Warning(e, "The backup store {StorePrefix} was not cleaned up", prefix);
			}
		}
	}

	public static async Task<long> MeasureStorage(IBackupStorageProvider provider, CancellationToken cancellationToken)
	{
		var total = await Measure(provider, string.Empty, cancellationToken);

		await foreach (var store in provider.ListPrefixes(BackupFileNames.StorePrefix, cancellationToken))
		{
			total += await Measure(provider, store, cancellationToken);
			total += await Measure(provider, store + BackupFileNames.StoreObjectsFolder, cancellationToken);
			total += await Measure(provider, store + BackupFileNames.StoreSnapshotsFolder, cancellationToken);
		}

		return total;
	}

	private async Task CleanupStore(
		IBackupStorageProvider provider,
		string prefix,
		RecoveryKey? key,
		CancellationToken cancellationToken)
	{
		using var store = Open(new BackupStorageAdapter(provider) { OnlyStore = prefix });
		var collected = await store.CollectGarbageAsync(key, cancellationToken);

		foreach (var storageId in collected.RemovedSnapshots)
		{
			_logger.Warning("Removed the backup file {StorageId}: its description cannot be read", storageId);
		}

		if (collected.RemovedStores.Count > 0)
		{
			_logger.Information("Removed the empty backup store {StorePrefix}", prefix);
		}

		if (key is not null && collected.SkippedStores.Count > 0)
		{
			await MarkUnreadable(store, key, cancellationToken);
		}
	}

	// The library names the store it left alone, but not the backup in it that is the reason.
	private async Task MarkUnreadable(SnapshotStore store, RecoveryKey key, CancellationToken cancellationToken)
	{
		foreach (var snapshot in await store.ListSnapshotsAsync(cancellationToken))
		{
			if (snapshot.Manifest is not { } manifest || manifest.RecoveryKeyId != key.Id)
			{
				continue;
			}

			try
			{
				await using var content = await store.OpenSnapshotAsync(snapshot.StorageId, key, cancellationToken);
			}
			catch (SecureSnapshotException e)
			{
				if (e.Error is SecureSnapshotError.Corrupt or SecureSnapshotError.Truncated)
				{
					_health.MarkUnreadable(manifest.BackupId);
				}
			}
		}
	}

	private static async Task<long> Measure(
		IBackupStorageProvider provider,
		string prefix,
		CancellationToken cancellationToken)
	{
		var total = 0L;
		await foreach (var stored in provider.List(prefix, cancellationToken))
		{
			total += stored.SizeBytes;
		}

		return total;
	}
}
