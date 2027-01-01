using MacroDeckHost.Application.Backups;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups.Store;
using SecureSnapshot;
using SecureSnapshot.Archives;

namespace MacroDeckHost.Infrastructure.Backups;

public sealed partial class BackupService
{
	private const string ExportsDirectoryName = "exports";

	public async Task<Result<BackupError>> PrepareExport(
		Guid backupId,
		string? recoveryKey,
		CancellationToken cancellationToken = default)
	{
		var descriptor = await _catalog.Find(backupId, cancellationToken);
		if (descriptor is null)
		{
			return Result.Fail(BackupError.NotFound, "The backup was not found.");
		}

		if (!BackupSnapshotStores.IsSnapshot(descriptor.StorageId))
		{
			return Result.Ok<BackupError>();
		}

		var leaseResult = _gate.TryAcquire(BackupOperationKind.Export, BackupTrigger.Manual);
		if (!leaseResult.Success)
		{
			return Result.Fail(leaseResult.Error!.Value, leaseResult.ErrorMessage);
		}

		using var lease = leaseResult.Data!;
		var operationId = lease.OperationId;
		using var cancellation = _cancellation.Begin(operationId, cancellationToken);
		var token = cancellation.Token;
		var exportsDirectory = ExportsDirectory();
		var workDirectory = Path.Combine(_paths.BackupsDirectory, StagingDirectoryName, operationId.ToString("N"));
		var partialPath = Path.Combine(exportsDirectory, backupId.ToString("N") + ".part");

		try
		{
			ReportExport(operationId, BackupOperationStage.Preparing, backupId);

			TryDeleteDirectory(exportsDirectory);
			Directory.CreateDirectory(exportsDirectory);

			var opened = await _sources.Open(descriptor, recoveryKey, workDirectory, null, token);
			if (!opened.Success)
			{
				return FailExport(operationId, backupId, opened.Error!.Value, opened.ErrorMessage);
			}

			await using var source = opened.Data!;
			var contentBytes = source.ContentBytes;
			if (contentBytes > BackupArchiveLimits.MaxArchiveFileBytes)
			{
				return FailExport(operationId,
					backupId,
					BackupError.TooLarge,
					"The backup is too large to be saved as one file.");
			}

			if (!VolumeSpace.Holds(AvailableFreeSpace(exportsDirectory), contentBytes))
			{
				return FailExport(operationId,
					backupId,
					BackupError.InsufficientDiskSpace,
					"Not enough free space is available to prepare the backup file.");
			}

			var written = new ByteCounter(processed =>
			{
				var fraction = contentBytes > 0 ? Math.Clamp((double)processed / contentBytes, 0, 1) : 0;
				ReportExport(operationId, BackupOperationStage.Saving, backupId, fraction, processed, contentBytes);
			});

			await using (var archive = new FileStream(partialPath, FileMode.Create, FileAccess.Write, FileShare.None))
			{
				using var key = BackupRecoveryKeys.Open(source.RecoveryKey);
				await BackupArchive.WriteAsync(archive,
					new ArchiveWriteRequest
					{
						Manifest = BackupDocuments.ToLibrary(ExportManifest(source.Manifest)),
						Files =
						[
							BackupDocuments.DatabaseSource(source.Index.Database?.SchemaVersion ?? string.Empty,
								ct => Guarded(() => source.OpenDatabase(ct))),
							.. source.Index.Entries.Select(entry => ExportSource(source, entry))
						],
						Skipped =
						[
							.. source.Index.Skipped.Select(skipped => new SkippedEntry
							{
								Path = skipped.Path,
								Reason = skipped.Reason
							})
						],
						CompleteIndex = BackupDocuments.CompleteIndex,
						Limits = BackupFormat.Limits,
						BytesProcessed = written
					},
					key,
					token);
			}

			if (new FileInfo(partialPath).Length > BackupArchiveLimits.MaxArchiveFileBytes)
			{
				return FailExport(operationId,
					backupId,
					BackupError.TooLarge,
					"The backup is too large to be saved as one file.");
			}

			File.Move(partialPath, PreparedExportPath(backupId), true);
			ReportExport(operationId, BackupOperationStage.Completed, backupId, 1, contentBytes, contentBytes);

			return Result.Ok<BackupError>();
		}
		catch (OperationCanceledException) when (cancellation.IsCancelled || cancellationToken.IsCancellationRequested)
		{
			var cancelled = FailExport(operationId, backupId, BackupError.Cancelled, "The export was cancelled.");
			if (cancellationToken.IsCancellationRequested)
			{
				throw;
			}

			return cancelled;
		}
		catch (SecureSnapshotException e)
		{
			return FailExport(operationId, backupId, BackupErrors.Of(e), e.Message);
		}
		catch (BackupStoreException e)
		{
			return FailExport(operationId, backupId, e.Error, e.Message);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
		{
			return FailExport(operationId, backupId, BackupError.StorageFailure, e.Message);
		}
		finally
		{
			TryDeleteFile(partialPath);
			TryDeleteDirectory(workDirectory);
		}
	}

	public async Task<Result<BackupExportHandle, BackupError>> OpenExport(
		Guid backupId,
		CancellationToken cancellationToken = default)
	{
		var descriptor = await _catalog.Find(backupId, cancellationToken);
		if (descriptor is null)
		{
			return Result.Fail<BackupExportHandle, BackupError>(BackupError.NotFound, "The backup was not found.");
		}

		var fileName = descriptor.Name.EndsWith(BackupFileNames.Extension, StringComparison.OrdinalIgnoreCase)
			? descriptor.Name
			: descriptor.Name + BackupFileNames.Extension;

		if (BackupSnapshotStores.IsSnapshot(descriptor.StorageId))
		{
			return await OpenPreparedExport(backupId, fileName, cancellationToken);
		}

		var provider = _storageRegistry.Find(descriptor.ProviderId);
		if (provider is null)
		{
			return Result.Fail<BackupExportHandle, BackupError>(BackupError.ProviderUnavailable,
				"The storage provider is not available.");
		}

		var opened = await provider.OpenRead(descriptor.StorageId, cancellationToken);
		if (!opened.Success)
		{
			return Result.Fail<BackupExportHandle, BackupError>(opened.Error!.Value, opened.ErrorMessage);
		}

		var handle = new BackupExportHandle(opened.Data!, fileName, descriptor.SizeBytes);
		return Result.Ok<BackupExportHandle, BackupError>(handle);
	}

	public Task<Result<BackupError>> DiscardExport(Guid backupId, CancellationToken cancellationToken = default)
	{
		DeletePreparedExport(backupId);

		return Task.FromResult(Result.Ok<BackupError>());
	}

	private async Task<Result<BackupExportHandle, BackupError>> OpenPreparedExport(
		Guid backupId,
		string fileName,
		CancellationToken cancellationToken)
	{
		var path = PreparedExportPath(backupId);
		if (!File.Exists(path))
		{
			// A client that only knows the download builds the file here, with the local recovery key.
			var prepared = await PrepareExport(backupId, null, cancellationToken);
			if (!prepared.Success)
			{
				return Result.Fail<BackupExportHandle, BackupError>(prepared.Error!.Value, prepared.ErrorMessage);
			}
		}

		try
		{
			var stream = new FileStream(path,
				FileMode.Open,
				FileAccess.Read,
				FileShare.Read | FileShare.Delete,
				81_920,
				FileOptions.DeleteOnClose | FileOptions.SequentialScan);

			return Result.Ok<BackupExportHandle, BackupError>(new BackupExportHandle(stream, fileName, stream.Length));
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			return Result.Fail<BackupExportHandle, BackupError>(BackupError.StorageFailure, e.Message);
		}
	}

	// Required, so content the store cannot hand out fails the export instead of thinning it.
	private static SnapshotSource ExportSource(BackupContentSource source, BackupContentEntry entry)
	{
		return BackupDocuments.FileSource(entry.Path,
			entry.Component,
			ct => Guarded(() => source.OpenEntry(entry, ct)),
			true);
	}

	private static async ValueTask<Stream> Guarded(Func<Task<Stream>> open)
	{
		try
		{
			return await open();
		}
		catch (Exception e) when (e is not BackupStoreException and (IOException or UnauthorizedAccessException))
		{
			throw new BackupStoreException(BackupError.StorageFailure, e.Message);
		}
	}

	private static BackupArchiveManifest ExportManifest(BackupArchiveManifest manifest)
	{
		return new BackupArchiveManifest
		{
			BackupId = manifest.BackupId,
			MacroDeckVersion = manifest.MacroDeckVersion,
			CreatedAt = manifest.CreatedAt,
			Trigger = manifest.Trigger,
			InstallationId = manifest.InstallationId,
			RecoveryKeyId = manifest.RecoveryKeyId,
			Note = manifest.Note,
			HostPlatform = manifest.HostPlatform,
			DatabaseSchemaVersion = manifest.DatabaseSchemaVersion,
			Components = [.. manifest.Components]
		};
	}

	private string ExportsDirectory()
	{
		return Path.Combine(_paths.BackupsDirectory, StagingDirectoryName, ExportsDirectoryName);
	}

	private string PreparedExportPath(Guid backupId)
	{
		return Path.Combine(ExportsDirectory(), backupId.ToString("N") + BackupFileNames.Extension);
	}

	private void DeletePreparedExport(Guid backupId)
	{
		TryDeleteFile(PreparedExportPath(backupId));
	}

	private void ReportExport(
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
			BackupOperationKind.Export);
	}

	private Result<BackupError> FailExport(Guid operationId, Guid backupId, BackupError error, string? errorMessage)
	{
		ReportExport(operationId, BackupOperationStage.Failed, backupId, error: error, errorMessage: errorMessage);

		return Result.Fail(error, errorMessage);
	}
}
