using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Backups.Storage;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using SecureSnapshot;
using SecureSnapshot.Archives;

namespace MacroDeckHost.Infrastructure.Backups.Store;

public sealed class BackupContentSource : IAsyncDisposable
{
	private readonly BackupContent _content;
	private readonly Dictionary<string, ContentEntry> _entries;

	private BackupContentSource(
		BackupContent content,
		BackupArchiveManifest manifest,
		BackupContentIndex index,
		byte[] recoveryKey)
	{
		_content = content;
		_entries = content.Index.Entries.ToDictionary(entry => entry.Path, StringComparer.Ordinal);
		Manifest = manifest;
		Index = index;
		RecoveryKey = recoveryKey;
	}

	public BackupArchiveManifest Manifest { get; }

	public BackupContentIndex Index { get; }

	public byte[] RecoveryKey { get; }

	public long ContentBytes => _content.ContentBytes;

	public long DatabaseLength => Index.Database?.Size ?? 0;

	public Task<Stream> OpenEntry(BackupContentEntry entry, CancellationToken cancellationToken)
	{
		return _content.OpenEntryAsync(_entries[entry.Path], cancellationToken);
	}

	public Task<Stream> OpenDatabase(CancellationToken cancellationToken)
	{
		return _entries.TryGetValue(BackupFileNames.DatabaseEntry, out var database)
			? _content.OpenEntryAsync(database, cancellationToken)
			: throw new BackupStoreException(BackupError.IntegrityFailure, "The backup is missing its database.");
	}

	public ValueTask DisposeAsync()
	{
		return _content.DisposeAsync();
	}

	internal static Result<BackupContentSource, BackupError> Create(
		BackupContent content,
		byte[] recoveryKey,
		string root)
	{
		var manifest = BackupDocuments.FromLibrary(content.Manifest);
		var index = BackupDocuments.FromLibrary(content.Index);
		if (manifest is null || index is null)
		{
			return Result.Fail<BackupContentSource, BackupError>(BackupError.InvalidArchive,
				"The description of the backup could not be read.");
		}

		// The library checks that a path is safe. Whether its group may own it is Macro Deck's own rule.
		foreach (var entry in index.Entries)
		{
			if (BackupArchiveLimits.ResolveRestorePath(root, entry.Path, entry.Component) is null)
			{
				return Result.Fail<BackupContentSource, BackupError>(BackupError.InvalidArchive,
					$"The backup entry '{entry.Path}' tagged {entry.Component} cannot be restored safely.");
			}
		}

		return Result.Ok<BackupContentSource, BackupError>(new BackupContentSource(content,
			manifest,
			index,
			recoveryKey));
	}
}

public sealed class BackupContentSources
{
	private readonly IBackupStorageRegistry _storageRegistry;
	private readonly BackupSnapshotStores _stores;
	private readonly IServiceScopeFactory _scopeFactory;

	public BackupContentSources(
		IBackupStorageRegistry storageRegistry,
		BackupSnapshotStores stores,
		IServiceScopeFactory scopeFactory)
	{
		_storageRegistry = storageRegistry;
		_stores = stores;
		_scopeFactory = scopeFactory;
	}

	public async Task<Result<BackupContentSource, BackupError>> Open(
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

		await using var file = opened.Data!;
		var manifest = await BackupDocuments.ReadManifest(file, cancellationToken);
		if (manifest is null)
		{
			return Fail(BackupError.InvalidArchive, null);
		}

		if (manifest.FormatVersion > BackupArchiveManifest.CurrentFormatVersion)
		{
			return Fail(BackupError.UnsupportedVersion, null);
		}

		if (manifest.Encryption.Version != ManifestEncryption.CurrentVersion)
		{
			return Fail(BackupError.UnsupportedEncryption, null);
		}

		var key = await ResolveRecoveryKey(manifest, typedRecoveryKey, cancellationToken);
		if (!key.Success)
		{
			return Fail(key.Error!.Value, key.ErrorMessage);
		}

		var content = BackupSnapshotStores.IsSnapshot(descriptor.StorageId)
			? await OpenSnapshot(provider, descriptor.StorageId, key.Data!, cancellationToken)
			: await OpenArchive(file, key.Data!, workDirectory, decrypted, cancellationToken);
		if (!content.Success)
		{
			return Fail(content.Error!.Value, content.ErrorMessage);
		}

		var source = BackupContentSource.Create(content.Data!, key.Data!, workDirectory);
		if (!source.Success)
		{
			await content.Data!.DisposeAsync();
		}

		return source;
	}

	public async Task<Result<BackupContent, BackupError>> OpenSnapshot(
		IBackupStorageProvider provider,
		string storageId,
		byte[] recoveryKey,
		CancellationToken cancellationToken)
	{
		using var key = BackupRecoveryKeys.Open(recoveryKey);
		using var store = _stores.Open(new BackupStorageAdapter(provider));
		try
		{
			return Result.Ok<BackupContent, BackupError>(await store.OpenSnapshotAsync(storageId,
				key,
				cancellationToken));
		}
		catch (SecureSnapshotException e)
		{
			return Result.Fail<BackupContent, BackupError>(BackupErrors.Of(e), e.Message);
		}
		catch (ArgumentException e) when (BackupErrors.IsUnaddressable(e))
		{
			return Result.Fail<BackupContent, BackupError>(BackupError.IntegrityFailure, e.Message);
		}
	}

	public static async Task<Result<BackupContent, BackupError>> OpenArchive(
		Stream file,
		byte[] recoveryKey,
		string workDirectory,
		IProgress<long>? decrypted,
		CancellationToken cancellationToken)
	{
		using var key = BackupRecoveryKeys.Open(recoveryKey);
		try
		{
			return Result.Ok<BackupContent, BackupError>(await BackupArchive.OpenAsync(file,
				key,
				workDirectory,
				BackupFormat.Limits,
				decrypted,
				cancellationToken));
		}
		catch (SecureSnapshotException e)
		{
			// Content nobody changed was written this way, so it is an invalid archive and not damage.
			var error = e.Error == SecureSnapshotError.Corrupt
				&& await IsAuthentic(file, recoveryKey, cancellationToken)
					? BackupError.InvalidArchive
					: BackupErrors.Of(e);

			return Result.Fail<BackupContent, BackupError>(error, e.Message);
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
		var localKeyId = localKey is not null ? BackupRecoveryKeys.IdOf(localKey) : null;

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
		if (!string.Equals(manifest.RecoveryKeyId, BackupRecoveryKeys.IdOf(parsedKey), StringComparison.Ordinal))
		{
			return Result.Fail<byte[], BackupError>(BackupError.RecoveryKeyInvalid,
				"The recovery key is not the one this backup was made with.");
		}

		return Result.Ok<byte[], BackupError>(parsedKey);
	}

	public static async Task<bool> IsAuthentic(
		Stream file,
		byte[] recoveryKey,
		CancellationToken cancellationToken)
	{
		using var key = BackupRecoveryKeys.Open(recoveryKey);
		try
		{
			await BackupArchive.VerifyAsync(file, key, BackupFormat.Limits, null, cancellationToken);

			return true;
		}
		catch (SecureSnapshotException)
		{
			return false;
		}
	}

	private static Result<BackupContentSource, BackupError> Fail(BackupError error, string? message)
	{
		return Result.Fail<BackupContentSource, BackupError>(error, message);
	}
}
