using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Backups.Storage;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups.Crypto;
using MacroDeckHost.Infrastructure.Backups.Store;

namespace MacroDeckHost.Infrastructure.Backups;

public sealed partial class BackupService
{
	public async Task<Result<BackupVerification, BackupError>> Verify(
		Guid backupId,
		string? recoveryKey,
		CancellationToken cancellationToken = default)
	{
		var descriptor = await _catalog.Find(backupId, cancellationToken);
		if (descriptor is null)
		{
			return Result.Fail<BackupVerification, BackupError>(BackupError.NotFound, "The backup was not found.");
		}

		var provider = _storageRegistry.Find(descriptor.ProviderId);
		if (provider is null)
		{
			return Result.Fail<BackupVerification, BackupError>(BackupError.ProviderUnavailable,
				"The storage provider is not available.");
		}

		var leaseResult = _gate.TryAcquire(BackupOperationKind.Verify, BackupTrigger.Manual);
		if (!leaseResult.Success)
		{
			return Result.Fail<BackupVerification, BackupError>(leaseResult.Error!.Value, leaseResult.ErrorMessage);
		}

		using var lease = leaseResult.Data!;
		var operationId = lease.OperationId;
		using var cancellation = _cancellation.Begin(operationId, cancellationToken);
		var token = cancellation.Token;

		try
		{
			ReportVerify(operationId, BackupOperationStage.Preparing, backupId);

			var result = BackupContentStore.IsSnapshot(descriptor.StorageId)
				? await VerifySnapshot(operationId, provider, descriptor, recoveryKey, token)
				: await VerifyArchive(operationId, provider, descriptor, recoveryKey, token);
			if (!result.Success)
			{
				return FailVerify(operationId, backupId, result.Error!.Value, result.ErrorMessage);
			}

			ReportVerify(operationId, BackupOperationStage.Completed, backupId, 1);
			await PublishListChanged("verified", CancellationToken.None);

			return result;
		}
		catch (OperationCanceledException) when (cancellation.IsCancelled || cancellationToken.IsCancellationRequested)
		{
			var cancelled = FailVerify(operationId, backupId, BackupError.Cancelled, "The check was cancelled.");
			if (cancellationToken.IsCancellationRequested)
			{
				throw;
			}

			return cancelled;
		}
		catch (BackupStoreException e)
		{
			return FailVerify(operationId, backupId, e.Error, e.Message);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			return FailVerify(operationId, backupId, BackupError.StorageFailure, e.Message);
		}
	}

	private async Task<Result<BackupVerification, BackupError>> VerifyArchive(
		Guid operationId,
		IBackupStorageProvider provider,
		BackupDescriptor descriptor,
		string? recoveryKey,
		CancellationToken cancellationToken)
	{
		var opened = await provider.OpenRead(descriptor.StorageId, cancellationToken);
		if (!opened.Success)
		{
			return Result.Fail<BackupVerification, BackupError>(opened.Error!.Value, opened.ErrorMessage);
		}

		await using var archive = opened.Data!;
		var manifest = _archiveReader.ReadManifest(archive);
		if (manifest is null)
		{
			return Unreadable(descriptor.BackupId);
		}

		var key = await _sources.ResolveRecoveryKey(manifest, recoveryKey, cancellationToken);
		if (!key.Success)
		{
			return Result.Fail<BackupVerification, BackupError>(key.Error!.Value, key.ErrorMessage);
		}

		var total = archive.Length;
		var read = new ByteCounter(processed => ReportVerify(operationId,
			BackupOperationStage.Validating,
			descriptor.BackupId,
			total > 0 ? Math.Clamp((double)processed / total, 0, 1) : 0,
			Math.Min(processed, total),
			total));

		try
		{
			await _archiveReader.DecryptPayload(archive, key.Data!, Stream.Null, read, cancellationToken);
		}
		catch (BackupCryptoException e) when (e.Result is BackupDecryptResult.TooLarge
			or BackupDecryptResult.UnsupportedAlgorithm)
		{
			return Result.Fail<BackupVerification, BackupError>(MapCryptoError(e.Result), e.Message);
		}
		catch (BackupCryptoException)
		{
			// The key is the one the archive names, so a wrap that does not open is a changed file.
			return Unreadable(descriptor.BackupId);
		}

		_health.Clear(descriptor.BackupId);

		return Result.Ok<BackupVerification, BackupError>(new BackupVerification(descriptor.BackupId, true, 0, false));
	}

	private async Task<Result<BackupVerification, BackupError>> VerifySnapshot(
		Guid operationId,
		IBackupStorageProvider provider,
		BackupDescriptor descriptor,
		string? recoveryKey,
		CancellationToken cancellationToken)
	{
		var manifest = await _store.ReadManifest(provider, descriptor.StorageId, cancellationToken);
		var storeId = BackupContentStore.StoreIdOf(descriptor.StorageId);
		var location = storeId is null
			? null
			: await BackupContentStore.Find(provider, storeId.Value, cancellationToken);
		if (manifest is null || location?.Document is null)
		{
			return Unreadable(descriptor.BackupId);
		}

		var key = await _sources.ResolveRecoveryKey(manifest, recoveryKey, cancellationToken);
		if (!key.Success)
		{
			return Result.Fail<BackupVerification, BackupError>(key.Error!.Value, key.ErrorMessage);
		}

		using var store = BackupContentStore.Open(location, key.Data!);
		if (store is null)
		{
			return Unreadable(descriptor.BackupId);
		}

		BackupContentIndex index;
		try
		{
			index = await _store.ReadIndex(store, descriptor.StorageId, cancellationToken);
		}
		catch (BackupCryptoException)
		{
			return Unreadable(descriptor.BackupId);
		}

		var objects = await BackupContentStore.ListObjects(store, cancellationToken);
		var contents = ContentOf(index);
		var total = contents.Values.Sum();
		var processed = 0L;
		var damaged = new HashSet<string>(StringComparer.Ordinal);
		var buffer = new byte[81_920];

		foreach (var (contentId, size) in contents)
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (!objects.ContainsKey(contentId))
			{
				damaged.Add(contentId);
			}
			else if (!await ReadsBack(store, contentId, size, buffer, Advance, cancellationToken))
			{
				// Removed so the next backup stores the content again instead of trusting what is there.
				damaged.Add(contentId);
				await provider.Delete(store.ObjectStorageId(contentId), cancellationToken);
			}
		}

		if (damaged.Count == 0)
		{
			_health.Clear(descriptor.BackupId);

			return Result.Ok<BackupVerification, BackupError>(new BackupVerification(descriptor.BackupId,
				true,
				0,
				false));
		}

		foreach (var snapshot in (await _store.ReadContents(store, cancellationToken)).Snapshots)
		{
			var affected = ContentOf(snapshot.Index).Keys.Where(damaged.Contains).ToList();
			if (affected.Count > 0)
			{
				_health.MarkDamaged(snapshot.Manifest.BackupId, affected);
			}
		}

		_health.MarkDamaged(descriptor.BackupId, damaged);
		await _catalog.Invalidate();

		var damagedFiles = index.Entries.Count(entry => entry.ContentId is { } id && damaged.Contains(id))
			+ (index.Database?.ContentId is { } databaseId && damaged.Contains(databaseId) ? 1 : 0);

		return Result.Ok<BackupVerification, BackupError>(new BackupVerification(descriptor.BackupId,
			false,
			damagedFiles,
			false));

		void Advance(int read)
		{
			processed += read;
			ReportVerify(operationId,
				BackupOperationStage.Validating,
				descriptor.BackupId,
				total > 0 ? Math.Clamp((double)processed / total, 0, 1) : 0,
				Math.Min(processed, total),
				total);
		}
	}

	private static async Task<bool> ReadsBack(
		OpenBackupStore store,
		string contentId,
		long size,
		byte[] buffer,
		Action<int> advance,
		CancellationToken cancellationToken)
	{
		try
		{
			await using var stream = await BackupContentStore.OpenObject(store, contentId, size, cancellationToken);
			while (true)
			{
				var read = await stream.ReadAsync(buffer, cancellationToken);
				if (read == 0)
				{
					return true;
				}

				advance(read);
			}
		}
		catch (BackupCryptoException)
		{
			return false;
		}
	}

	private static Dictionary<string, long> ContentOf(BackupContentIndex index)
	{
		var contents = new Dictionary<string, long>(StringComparer.Ordinal);

		if (index.Database is { ContentId: { } databaseId } database)
		{
			contents[databaseId] = database.Size;
		}

		foreach (var entry in index.Entries)
		{
			if (entry.ContentId is { } contentId)
			{
				contents[contentId] = entry.Size;
			}
		}

		return contents;
	}

	private Result<BackupVerification, BackupError> Unreadable(Guid backupId)
	{
		_health.MarkUnreadable(backupId);

		return Result.Ok<BackupVerification, BackupError>(new BackupVerification(backupId, false, 0, true));
	}

	private void ReportVerify(
		Guid operationId,
		BackupOperationStage stage,
		Guid backupId,
		double? fraction = null,
		long? processed = null,
		long? total = null,
		BackupError? error = null,
		string? errorMessage = null)
	{
		ReportStatus(operationId,
			stage,
			BackupTrigger.Manual,
			backupId,
			stage == BackupOperationStage.Completed ? 100 : fraction is { } value ? ToPercent(value) : null,
			processed,
			total,
			fraction,
			error,
			errorMessage,
			BackupOperationKind.Verify);
	}

	private Result<BackupVerification, BackupError> FailVerify(
		Guid operationId,
		Guid backupId,
		BackupError error,
		string? errorMessage)
	{
		ReportVerify(operationId, BackupOperationStage.Failed, backupId, error: error, errorMessage: errorMessage);

		return Result.Fail<BackupVerification, BackupError>(error, errorMessage);
	}
}
