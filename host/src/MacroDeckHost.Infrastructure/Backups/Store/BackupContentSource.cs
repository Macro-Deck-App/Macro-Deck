using System.IO.Compression;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Backups.Storage;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups.Crypto;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Infrastructure.Backups.Store;

public interface IBackupContentSource : IAsyncDisposable
{
	BackupArchiveManifest Manifest { get; }

	BackupContentIndex Index { get; }

	byte[] RecoveryKey { get; }

	long ContentBytes { get; }

	long LengthOf(BackupContentEntry entry);

	long DatabaseLength { get; }

	bool VerifiesContentOnRead { get; }

	Task<Stream> OpenEntry(BackupContentEntry entry, CancellationToken cancellationToken);

	Task<Stream> OpenDatabase(CancellationToken cancellationToken);
}

public sealed class BackupContentSources
{
	private const int SupportedEncryptionVersion = 1;

	private readonly IBackupStorageRegistry _storageRegistry;
	private readonly IBackupArchiveReader _archiveReader;
	private readonly BackupContentStore _store;
	private readonly IServiceScopeFactory _scopeFactory;

	public BackupContentSources(
		IBackupStorageRegistry storageRegistry,
		IBackupArchiveReader archiveReader,
		BackupContentStore store,
		IServiceScopeFactory scopeFactory)
	{
		_storageRegistry = storageRegistry;
		_archiveReader = archiveReader;
		_store = store;
		_scopeFactory = scopeFactory;
	}

	public async Task<Result<IBackupContentSource, BackupError>> Open(
		BackupDescriptor descriptor,
		string? typedRecoveryKey,
		string workDirectory,
		IProgress<long>? decrypted,
		CancellationToken cancellationToken)
	{
		var provider = _storageRegistry.Find(descriptor.ProviderId);
		if (provider is null)
		{
			return Fail(BackupError.ProviderUnavailable, "The storage provider is not available.");
		}

		var opened = await provider.OpenRead(descriptor.StorageId, cancellationToken);
		if (!opened.Success)
		{
			return Fail(opened.Error!.Value, opened.ErrorMessage);
		}

		var file = opened.Data!;
		try
		{
			var manifest = _archiveReader.ReadManifest(file);
			if (manifest is null)
			{
				return Fail(BackupError.InvalidArchive, null);
			}

			if (manifest.FormatVersion > BackupArchiveManifest.CurrentFormatVersion)
			{
				return Fail(BackupError.UnsupportedVersion, null);
			}

			if (manifest.Encryption.Version != SupportedEncryptionVersion)
			{
				return Fail(BackupError.UnsupportedEncryption, null);
			}

			var key = await ResolveRecoveryKey(manifest, typedRecoveryKey, cancellationToken);
			if (!key.Success)
			{
				return Fail(key.Error!.Value, key.ErrorMessage);
			}

			return BackupContentStore.IsSnapshot(descriptor.StorageId)
				? await OpenSnapshot(provider, descriptor, manifest, key.Data!, cancellationToken)
				: await OpenArchive(file, manifest, key.Data!, workDirectory, decrypted, cancellationToken);
		}
		finally
		{
			await file.DisposeAsync();
		}
	}

	public async Task<Result<byte[], BackupError>> ResolveRecoveryKey(
		BackupArchiveManifest manifest,
		string? providedKey,
		CancellationToken cancellationToken)
	{
		await using var scope = _scopeFactory.CreateAsyncScope();
		var recoveryKeyService = scope.ServiceProvider.GetRequiredService<IBackupRecoveryKeyService>();

		var resolved = await recoveryKeyService.Resolve(cancellationToken);
		var localKey = resolved.Success ? resolved.Data : null;
		var localKeyId = localKey is not null ? BackupKeyDerivation.DeriveKeyId(localKey) : null;

		if (localKeyId is not null && string.Equals(manifest.RecoveryKeyId, localKeyId, StringComparison.Ordinal))
		{
			return Result.Ok<byte[], BackupError>(localKey!);
		}

		if (string.IsNullOrWhiteSpace(providedKey))
		{
			return Result.Fail<byte[], BackupError>(BackupError.RecoveryKeyRequired,
				"A recovery key is required to open this backup.");
		}

		if (!recoveryKeyService.TryParseExportedKey(providedKey, out var parsedKey))
		{
			return Result.Fail<byte[], BackupError>(BackupError.RecoveryKeyInvalid,
				"The recovery key could not be parsed.");
		}

		// Told apart here, because past this point a key that does not open the backup reads as damage.
		if (!string.Equals(manifest.RecoveryKeyId,
			BackupKeyDerivation.DeriveKeyId(parsedKey),
			StringComparison.Ordinal))
		{
			return Result.Fail<byte[], BackupError>(BackupError.RecoveryKeyInvalid,
				"The recovery key is not the one this backup was made with.");
		}

		return Result.Ok<byte[], BackupError>(parsedKey);
	}

	private async Task<Result<IBackupContentSource, BackupError>> OpenArchive(
		Stream file,
		BackupArchiveManifest manifest,
		byte[] recoveryKey,
		string workDirectory,
		IProgress<long>? decrypted,
		CancellationToken cancellationToken)
	{
		Directory.CreateDirectory(workDirectory);
		var payloadPath = Path.Combine(workDirectory, "payload.zip");
		await _archiveReader.DecryptPayload(file, recoveryKey, payloadPath, decrypted, cancellationToken);

		var payload = ZipFile.OpenRead(payloadPath);
		try
		{
			var index = await BackupContentIndexReader.Read(payload, cancellationToken);
			if (!index.Success)
			{
				payload.Dispose();
				return Fail(index.Error!.Value, index.ErrorMessage);
			}

			var source = new ArchiveContentSource(manifest, index.Data!, recoveryKey, payload);
			var checkedEntries = source.CheckEntries(workDirectory);
			if (!checkedEntries.Success)
			{
				payload.Dispose();
				return Fail(checkedEntries.Error!.Value, checkedEntries.ErrorMessage);
			}

			return Result.Ok<IBackupContentSource, BackupError>(source);
		}
		catch
		{
			payload.Dispose();
			throw;
		}
	}

	private async Task<Result<IBackupContentSource, BackupError>> OpenSnapshot(
		IBackupStorageProvider provider,
		BackupDescriptor descriptor,
		BackupArchiveManifest manifest,
		byte[] recoveryKey,
		CancellationToken cancellationToken)
	{
		var storeId = BackupContentStore.StoreIdOf(descriptor.StorageId);
		var location = storeId is null
			? null
			: await BackupContentStore.Find(provider, storeId.Value, cancellationToken);
		if (location?.Document is null)
		{
			return Fail(BackupError.IntegrityFailure, "The store this backup belongs to cannot be read.");
		}

		var store = BackupContentStore.Open(location, recoveryKey);
		if (store is null)
		{
			return Fail(BackupError.IntegrityFailure, "The store this backup belongs to cannot be read.");
		}

		try
		{
			var index = await _store.ReadIndex(store, descriptor.StorageId, cancellationToken);
			var source = new SnapshotContentSource(manifest, index, recoveryKey, store);
			var checkedEntries = source.CheckEntries();
			if (!checkedEntries.Success)
			{
				store.Dispose();
				return Fail(checkedEntries.Error!.Value, checkedEntries.ErrorMessage);
			}

			return Result.Ok<IBackupContentSource, BackupError>(source);
		}
		catch
		{
			store.Dispose();
			throw;
		}
	}

	private static Result<IBackupContentSource, BackupError> Fail(BackupError error, string? message)
	{
		return Result.Fail<IBackupContentSource, BackupError>(error, message);
	}
}

internal sealed class ArchiveContentSource : IBackupContentSource
{
	private readonly ZipArchive _payload;

	public ArchiveContentSource(
		BackupArchiveManifest manifest,
		BackupContentIndex index,
		byte[] recoveryKey,
		ZipArchive payload)
	{
		Manifest = manifest;
		Index = index;
		RecoveryKey = recoveryKey;
		_payload = payload;
	}

	public BackupArchiveManifest Manifest { get; }

	public BackupContentIndex Index { get; }

	public byte[] RecoveryKey { get; }

	public long ContentBytes => Index.Entries.Sum(LengthOf) + DatabaseLength;

	public long DatabaseLength => _payload.GetEntry(BackupFileNames.DatabaseEntry)?.Length ?? 0;

	public bool VerifiesContentOnRead => false;

	public long LengthOf(BackupContentEntry entry)
	{
		return _payload.GetEntry(BackupFileNames.FilesPrefix + entry.Path)?.Length ?? entry.Size;
	}

	public Task<Stream> OpenEntry(BackupContentEntry entry, CancellationToken cancellationToken)
	{
		var zipEntry = _payload.GetEntry(BackupFileNames.FilesPrefix + entry.Path)
			?? throw new BackupStoreException(BackupError.IntegrityFailure,
				$"The staged file '{entry.Path}' is missing from the archive.");

		return Task.FromResult(zipEntry.Open());
	}

	public Task<Stream> OpenDatabase(CancellationToken cancellationToken)
	{
		var zipEntry = _payload.GetEntry(BackupFileNames.DatabaseEntry)
			?? throw new BackupStoreException(BackupError.IntegrityFailure, "The archive is missing its database.");

		return Task.FromResult(zipEntry.Open());
	}

	public Result<BackupError> CheckEntries(string root)
	{
		if (_payload.Entries.Count > BackupArchiveLimits.MaxInnerEntries
			|| Index.Entries.Count > BackupArchiveLimits.MaxInnerEntries)
		{
			return Result.Fail(BackupError.TooLarge, "The archive holds more entries than a backup can.");
		}

		if (DatabaseLength > BackupArchiveLimits.MaxSingleEntryBytes)
		{
			return Result.Fail(BackupError.TooLarge, "The archive database is too large.");
		}

		var seen = new HashSet<string>(StringComparer.Ordinal);
		var total = 0L;

		foreach (var entry in Index.Entries)
		{
			if (!BackupContentEntryRules.IsRestorable(entry, root) || !seen.Add(entry.Path))
			{
				return Result.Fail(BackupError.InvalidArchive,
					$"The archive entry '{entry.Path}' tagged {entry.Component} cannot be restored safely.");
			}

			// The size stands in for a missing file and feeds the free space check, so a negative one would
			// hide what the other entries need.
			if (entry.Size < 0)
			{
				return Result.Fail(BackupError.InvalidArchive,
					$"The archive entry '{entry.Path}' states an impossible size.");
			}

			var size = Math.Max(entry.Size, LengthOf(entry));
			total += size;
			if (size > BackupArchiveLimits.MaxSingleEntryBytes || total > BackupArchiveLimits.MaxTotalPlaintextBytes)
			{
				return Result.Fail(BackupError.TooLarge, $"The archive entry '{entry.Path}' is too large to restore.");
			}
		}

		return Result.Ok<BackupError>();
	}

	public ValueTask DisposeAsync()
	{
		_payload.Dispose();

		return ValueTask.CompletedTask;
	}
}

internal sealed class SnapshotContentSource : IBackupContentSource
{
	private readonly OpenBackupStore _store;

	public SnapshotContentSource(
		BackupArchiveManifest manifest,
		BackupContentIndex index,
		byte[] recoveryKey,
		OpenBackupStore store)
	{
		Manifest = manifest;
		Index = index;
		RecoveryKey = recoveryKey;
		_store = store;
	}

	public BackupArchiveManifest Manifest { get; }

	public BackupContentIndex Index { get; }

	public byte[] RecoveryKey { get; }

	public long ContentBytes => Index.Entries.Sum(entry => entry.Size) + DatabaseLength;

	public long DatabaseLength => Index.Database?.Size ?? 0;

	public bool VerifiesContentOnRead => true;

	public long LengthOf(BackupContentEntry entry)
	{
		return entry.Size;
	}

	public Task<Stream> OpenEntry(BackupContentEntry entry, CancellationToken cancellationToken)
	{
		return entry.ContentId is { } contentId
			? BackupContentStore.OpenObject(_store, contentId, entry.Size, cancellationToken)
			: throw new BackupStoreException(BackupError.IntegrityFailure,
				$"The backup does not say where '{entry.Path}' is stored.");
	}

	public Task<Stream> OpenDatabase(CancellationToken cancellationToken)
	{
		return Index.Database is { ContentId: { } contentId } database
			? BackupContentStore.OpenObject(_store, contentId, database.Size, cancellationToken)
			: throw new BackupStoreException(BackupError.IntegrityFailure, "The backup is missing its database.");
	}

	// The limits Create enforces, checked again because a snapshot file is input like any other.
	public Result<BackupError> CheckEntries()
	{
		if (Index.Entries.Count > BackupArchiveLimits.MaxFiles)
		{
			return Result.Fail(BackupError.TooLarge, "The backup holds more entries than a backup can.");
		}

		if (DatabaseLength is < 0 or > BackupArchiveLimits.MaxSingleEntryBytes)
		{
			return Result.Fail(BackupError.TooLarge, "The backup database is too large.");
		}

		var seen = new HashSet<string>(StringComparer.Ordinal);

		foreach (var entry in Index.Entries)
		{
			if (!BackupContentEntryRules.IsRestorable(entry, Path.GetTempPath()) || !seen.Add(entry.Path))
			{
				return Result.Fail(BackupError.InvalidArchive,
					$"The backup entry '{entry.Path}' tagged {entry.Component} cannot be restored safely.");
			}

			if (entry.Size is < 0 or > BackupArchiveLimits.MaxSingleEntryBytes)
			{
				return Result.Fail(BackupError.TooLarge, $"The backup entry '{entry.Path}' is too large to restore.");
			}
		}

		return Result.Ok<BackupError>();
	}

	public ValueTask DisposeAsync()
	{
		_store.Dispose();

		return ValueTask.CompletedTask;
	}
}

internal static class BackupContentEntryRules
{
	public static bool IsRestorable(BackupContentEntry entry, string root)
	{
		return BackupArchiveLimits.ResolveRestorePath(root, entry.Path, entry.Component) is not null;
	}
}
