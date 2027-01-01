using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Backups.Storage;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Infrastructure.Backups.Crypto;
using MacroDeckHost.Infrastructure.Backups.Store;
using MacroDeckHost.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Backups;

internal static class LocalRecoveryKey
{
	public static async Task<string?> ResolveId(IServiceScopeFactory scopeFactory, CancellationToken cancellationToken)
	{
		var (keyId, _) = await Resolve(scopeFactory, cancellationToken);
		return keyId;
	}

	public static async Task<(string? KeyId, byte[]? Key)> Resolve(
		IServiceScopeFactory scopeFactory,
		CancellationToken cancellationToken)
	{
		await using var scope = scopeFactory.CreateAsyncScope();
		var recoveryKeyService = scope.ServiceProvider.GetRequiredService<IBackupRecoveryKeyService>();
		var resolved = await recoveryKeyService.Resolve(cancellationToken);

		return resolved.Success && resolved.Data is { } key
			? (BackupKeyDerivation.DeriveKeyId(key), key)
			: (null, null);
	}
}

internal sealed class ImportedBackupsDocument
{
	public List<Guid> BackupIds { get; set; } = [];
}

internal static class ImportedBackupRegistry
{
	private const string FileName = "imported-backups.json";

	public static string ResolvePath(IMacroDeckPaths paths)
	{
		return Path.Combine(paths.BackupsDirectory, FileName);
	}
}

public sealed class BackupCatalog : IBackupCatalog
{
	private readonly IBackupStorageRegistry _registry;
	private readonly IBackupArchiveReader _archiveReader;
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly IMacroDeckPaths _paths;
	private readonly BackupContentStore _store;
	private readonly BackupHealthRegistry _health;
	private readonly DurableJsonFile _importedStore;
	private readonly ILogger _logger;
	private readonly ConcurrentDictionary<CacheKey, BackupDescriptor> _cache = new();

	private long? _storageBytes;

	public BackupCatalog(
		IBackupStorageRegistry registry,
		IBackupArchiveReader archiveReader,
		IServiceScopeFactory scopeFactory,
		IMacroDeckPaths paths,
		BackupContentStore store,
		BackupHealthRegistry health,
		ILogger logger)
	{
		_registry = registry;
		_archiveReader = archiveReader;
		_store = store;
		_health = health;
		_scopeFactory = scopeFactory;
		_paths = paths;
		_logger = logger.ForContext<BackupCatalog>();
		_importedStore = new DurableJsonFile("imported backups",
			PersistenceJsonOptions.RejectNulls,
			_logger);
	}

	public async Task<IReadOnlyList<BackupDescriptor>> List(CancellationToken cancellationToken = default)
	{
		var localKeyId = await LocalRecoveryKey.ResolveId(_scopeFactory, cancellationToken);
		var installationId = await ReadInstallationId();
		var importedIds = ReadImportedBackupIds();
		var live = new HashSet<CacheKey>();
		var result = new List<BackupDescriptor>();

		foreach (var provider in _registry.Providers)
		{
			try
			{
				await foreach (var obj in ListBackupFiles(provider, cancellationToken))
				{
					cancellationToken.ThrowIfCancellationRequested();

					var key = new CacheKey(obj.ProviderId, obj.StorageId, obj.SizeBytes);
					live.Add(key);

					if (!_cache.TryGetValue(key, out var descriptor))
					{
						var built = await BuildDescriptor(provider,
							obj,
							localKeyId,
							importedIds,
							installationId,
							cancellationToken);
						if (built is null)
						{
							continue;
						}

						descriptor = built;
						_cache[key] = descriptor;
					}

					// Health changes without the file changing, so it is read for every listing.
					result.Add(descriptor with
					{
						Damaged = _health.IsDamaged(descriptor.BackupId),
						Unreadable = _health.IsUnreadable(descriptor.BackupId)
					});
				}
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
			}
		}

		foreach (var key in _cache.Keys)
		{
			if (!live.Contains(key))
			{
				_cache.TryRemove(key, out _);
			}
		}

		return result;
	}

	public async Task<BackupDescriptor?> Find(Guid backupId, CancellationToken cancellationToken = default)
	{
		var backups = await List(cancellationToken);
		return backups.FirstOrDefault(backup => backup.BackupId == backupId);
	}

	public async Task<long> StorageBytes(CancellationToken cancellationToken = default)
	{
		if (_storageBytes is { } known)
		{
			return known;
		}

		var total = 0L;
		foreach (var provider in _registry.Providers)
		{
			try
			{
				total += await BackupContentStore.MeasureStorage(provider, cancellationToken);
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
			}
		}

		_storageBytes = total;

		return total;
	}

	public Task Invalidate()
	{
		_cache.Clear();
		_storageBytes = null;
		return Task.CompletedTask;
	}

	private static async IAsyncEnumerable<BackupStorageObject> ListBackupFiles(
		IBackupStorageProvider provider,
		[EnumeratorCancellation] CancellationToken cancellationToken)
	{
		await foreach (var archive in provider.List(string.Empty, cancellationToken))
		{
			yield return archive;
		}

		await foreach (var storePrefix in provider.ListPrefixes(BackupFileNames.StorePrefix, cancellationToken))
		{
			foreach (var snapshot in await BackupContentStore.ListSnapshotFiles(provider,
				storePrefix,
				cancellationToken))
			{
				yield return snapshot;
			}
		}
	}

	private async Task<BackupDescriptor?> BuildDescriptor(
		IBackupStorageProvider provider,
		BackupStorageObject obj,
		string? localKeyId,
		HashSet<Guid> importedIds,
		Guid installationId,
		CancellationToken cancellationToken)
	{
		try
		{
			var opened = await provider.OpenRead(obj.StorageId, cancellationToken);
			if (!opened.Success || opened.Data is not { } stream)
			{
				return null;
			}

			BackupArchiveManifest? manifest;
			await using (stream)
			{
				manifest = _archiveReader.ReadManifest(stream);
			}

			if (manifest is null)
			{
				return null;
			}

			var decryptableLocally = localKeyId is not null
				&& string.Equals(manifest.RecoveryKeyId, localKeyId, StringComparison.Ordinal);

			var isSnapshot = BackupContentStore.IsSnapshot(obj.StorageId);

			return new BackupDescriptor(manifest.BackupId,
				obj.ProviderId,
				obj.StorageId,
				isSnapshot ? Path.GetFileNameWithoutExtension(obj.Name) : obj.Name,
				manifest.CreatedAt,
				manifest.Trigger,
				manifest.MacroDeckVersion,
				manifest.FormatVersion,
				manifest.Encryption.Version,
				isSnapshot ? manifest.ContentBytes ?? obj.SizeBytes : obj.SizeBytes,
				provider.Capabilities.IsRemote,
				decryptableLocally,
				importedIds.Contains(manifest.BackupId),
				manifest.Note,
				[.. manifest.Components])
			{
				FromAnotherInstallation = manifest.InstallationId is { } madeBy && madeBy != installationId
			};
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
		{
			return null;
		}
		catch (Exception e) when (e is not OperationCanceledException)
		{
			_logger.Warning(e, "The backup {StorageId} cannot be described and is not listed", obj.StorageId);

			return null;
		}
	}

	private async Task<Guid> ReadInstallationId()
	{
		await using var scope = _scopeFactory.CreateAsyncScope();

		return await scope.ServiceProvider.GetRequiredService<IAppPreferenceService>().GetInstallationId();
	}

	private HashSet<Guid> ReadImportedBackupIds()
	{
		var path = ImportedBackupRegistry.ResolvePath(_paths);
		var document = _importedStore.Read<ImportedBackupsDocument>(path, false);
		return document is null ? [] : [.. document.BackupIds];
	}

	private readonly record struct CacheKey(string ProviderId, string StorageId, long SizeBytes);
}
