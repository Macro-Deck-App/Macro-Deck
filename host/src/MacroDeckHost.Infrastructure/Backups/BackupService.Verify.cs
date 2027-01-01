using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Backups.Storage;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups.Store;
using SecureSnapshot;
using SecureSnapshot.Archives;
using SecureSnapshot.Store;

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

			var result = BackupSnapshotStores.IsSnapshot(descriptor.StorageId)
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
		var manifest = await BackupDocuments.ReadManifest(archive, cancellationToken);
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
			using var libraryKey = BackupRecoveryKeys.Open(key.Data!);
			await BackupArchive.VerifyAsync(archive, libraryKey, BackupFormat.Limits, read, cancellationToken);
		}
		catch (SecureSnapshotException e) when (e.Error is SecureSnapshotError.TooLarge
			or SecureSnapshotError.Unsupported)
		{
			return Result.Fail<BackupVerification, BackupError>(BackupErrors.Of(e), e.Message);
		}
		catch (SecureSnapshotException)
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
		var opened = await provider.OpenRead(descriptor.StorageId, cancellationToken);
		if (!opened.Success)
		{
			return Result.Fail<BackupVerification, BackupError>(opened.Error!.Value, opened.ErrorMessage);
		}

		BackupArchiveManifest? manifest;
		await using (var file = opened.Data!)
		{
			manifest = await BackupDocuments.ReadManifest(file, cancellationToken);
		}

		if (manifest is null)
		{
			return Unreadable(descriptor.BackupId);
		}

		var resolved = await _sources.ResolveRecoveryKey(manifest, recoveryKey, cancellationToken);
		if (!resolved.Success)
		{
			return Result.Fail<BackupVerification, BackupError>(resolved.Error!.Value, resolved.ErrorMessage);
		}

		using var store = _stores.Open(new BackupStorageAdapter(provider)
		{
			DeleteFailed = e => _logger.Warning(e, "Damaged content of a backup could not be removed")
		});
		using var key = BackupRecoveryKeys.Open(resolved.Data!);
		var total = 0L;
		var read = new ByteCounter(processed => ReportVerify(operationId,
			BackupOperationStage.Validating,
			descriptor.BackupId,
			total > 0 ? Math.Clamp((double)processed / total, 0, 1) : 0,
			Math.Min(processed, total),
			total));

		SnapshotVerification verified;
		try
		{
			await using (var content = await store.OpenSnapshotAsync(descriptor.StorageId, key, cancellationToken))
			{
				total = content.Index.Entries.DistinctBy(entry => entry.ContentId).Sum(entry => entry.Size);
			}

			verified = await store.VerifySnapshotAsync(descriptor.StorageId, key, read, cancellationToken);
		}
		catch (SecureSnapshotException e) when (e.Error is SecureSnapshotError.TooLarge
			or SecureSnapshotError.Unsupported)
		{
			return Result.Fail<BackupVerification, BackupError>(BackupErrors.Of(e), e.Message);
		}
		catch (SecureSnapshotException)
		{
			return Unreadable(descriptor.BackupId);
		}
		catch (ArgumentException e) when (BackupErrors.IsUnaddressable(e))
		{
			return Unreadable(descriptor.BackupId);
		}

		if (!verified.IsReadable)
		{
			return Unreadable(descriptor.BackupId);
		}

		if (verified.IsIntact)
		{
			_health.Clear(descriptor.BackupId);

			return Result.Ok<BackupVerification, BackupError>(new BackupVerification(descriptor.BackupId,
				true,
				0,
				false));
		}

		var damaged = verified.DamagedEntries.Select(entry => entry.ContentId!).ToHashSet(StringComparer.Ordinal);
		_health.MarkDamaged(descriptor.BackupId, damaged);

		// The damaged content is already deleted, so every backup that lost it is marked even after a cancel.
		foreach (var storageId in verified.AffectedSnapshots.Where(id => id != descriptor.StorageId))
		{
			await MarkDamaged(store, storageId, key, damaged);
		}

		await _catalog.Invalidate();

		return Result.Ok<BackupVerification, BackupError>(new BackupVerification(descriptor.BackupId,
			false,
			verified.DamagedEntries.Count,
			false));
	}

	private async Task MarkDamaged(SnapshotStore store, string storageId, RecoveryKey key, HashSet<string> damaged)
	{
		try
		{
			await using var content = await store.OpenSnapshotAsync(storageId, key, CancellationToken.None);
			_health.MarkDamaged(content.Manifest.BackupId,
				content.Index.Entries.Select(entry => entry.ContentId!).Where(damaged.Contains));
		}
		catch (Exception e) when (e is SecureSnapshotException or IOException or UnauthorizedAccessException)
		{
			_logger.Warning(e, "The backup {StorageId} lost content and could not be marked as damaged", storageId);
		}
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
