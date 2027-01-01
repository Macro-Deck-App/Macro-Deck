using System.IO.Compression;
using System.Runtime.InteropServices;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Backups.Retention;
using MacroDeckHost.Application.Backups.Storage;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Ui.Handlers;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups.Crypto;
using MacroDeckHost.Infrastructure.Backups.Store;
using MacroDeckHost.Infrastructure.Persistence;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Backups;

public sealed partial class BackupService : IBackupService
{
	internal const string StagingDirectoryName = "staging";

	private static readonly TimeSpan _waitingTriggerTimeout = TimeSpan.FromSeconds(60);

	private readonly IBackupOperationGate _gate;
	private readonly IBackupOperationCancellation _cancellation;
	private readonly IBackupProgressReporter _progress;
	private readonly IBackupSnapshotSource _snapshotSource;
	private readonly IBackupArchiveWriter _archiveWriter;
	private readonly IBackupArchiveReader _archiveReader;
	private readonly IBackupStorageRegistry _storageRegistry;
	private readonly IBackupCatalog _catalog;
	private readonly IBackupRetentionService _retention;
	private readonly BackupContentStore _store;
	private readonly BackupContentSources _sources;
	private readonly BackupHealthRegistry _health;
	private readonly IMacroDeckPaths _paths;
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly TimeProvider _time;
	private readonly DurableJsonFile _importedStore;
	private readonly ILogger _logger;

	public BackupService(
		IBackupOperationGate gate,
		IBackupOperationCancellation cancellation,
		IBackupProgressReporter progress,
		IBackupSnapshotSource snapshotSource,
		IBackupArchiveWriter archiveWriter,
		IBackupArchiveReader archiveReader,
		IBackupStorageRegistry storageRegistry,
		IBackupCatalog catalog,
		IBackupRetentionService retention,
		BackupContentStore store,
		BackupContentSources sources,
		BackupHealthRegistry health,
		IMacroDeckPaths paths,
		IServiceScopeFactory scopeFactory,
		TimeProvider time,
		ILogger logger)
	{
		_gate = gate;
		_cancellation = cancellation;
		_progress = progress;
		_snapshotSource = snapshotSource;
		_archiveWriter = archiveWriter;
		_archiveReader = archiveReader;
		_storageRegistry = storageRegistry;
		_catalog = catalog;
		_retention = retention;
		_store = store;
		_sources = sources;
		_health = health;
		_paths = paths;
		_scopeFactory = scopeFactory;
		_time = time;
		_logger = logger.ForContext<BackupService>();
		_importedStore = new DurableJsonFile("imported backups",
			PersistenceJsonOptions.RejectNulls,
			_logger);
	}

	internal Func<string, long> AvailableFreeSpace { get; set; } = VolumeSpace.Available;

	public async Task<Result<BackupDescriptor, BackupError>> Create(
		CreateBackupRequest request,
		CancellationToken cancellationToken = default)
	{
		var leaseResult = await AcquireCreateLease(request.Trigger, cancellationToken);
		if (!leaseResult.Success)
		{
			return Result.Fail<BackupDescriptor, BackupError>(leaseResult.Error!.Value, leaseResult.ErrorMessage);
		}

		using var acquiredLease = leaseResult.Data!;
		var operationId = acquiredLease.OperationId;
		var backupId = Guid.NewGuid();
		var stagingDirectory = Path.Combine(_paths.BackupsDirectory, StagingDirectoryName, operationId.ToString("N"));
		using var cancellation = _cancellation.Begin(operationId, cancellationToken);
		var token = cancellation.Token;

		try
		{
			ReportStatus(operationId, BackupOperationStage.Preparing, request.Trigger, backupId);

			byte[] recoveryKey;
			Guid installationId;
			await using (var scope = _scopeFactory.CreateAsyncScope())
			{
				var recoveryKeyService = scope.ServiceProvider.GetRequiredService<IBackupRecoveryKeyService>();
				var ensured = await recoveryKeyService.EnsureCreated(token);
				if (!ensured.Success)
				{
					return Fail(operationId, request.Trigger, backupId, ensured.Error!.Value, ensured.ErrorMessage);
				}

				recoveryKey = ensured.Data!;

				var appPreferences = scope.ServiceProvider.GetRequiredService<IAppPreferenceService>();
				installationId = await appPreferences.GetInstallationId();
			}

			Directory.CreateDirectory(stagingDirectory);
			var provider = _storageRegistry.Primary;
			var plan = _snapshotSource.Plan();
			if (plan.Files.Count > BackupArchiveLimits.MaxFiles)
			{
				return Fail(operationId,
					request.Trigger,
					backupId,
					BackupError.TooLarge,
					"The data folder holds more files than a backup can.");
			}

			if (!VolumeSpace.Holds(AvailableFreeSpace(stagingDirectory), FileLength(_paths.DatabasePath)))
			{
				return Fail(operationId,
					request.Trigger,
					backupId,
					BackupError.InsufficientDiskSpace,
					"Not enough free space is available to stage the backup.");
			}

			ReportStatus(operationId, BackupOperationStage.CreatingSnapshot, request.Trigger, backupId);

			var databaseCopyPath = Path.Combine(stagingDirectory, "database.db");
			await _snapshotSource.CopyDatabase(databaseCopyPath, token);
			var schemaVersion = _snapshotSource.ReadSchemaVersion(databaseCopyPath);
			var work = new BackupWorkProgress(plan.TotalBytes + FileLength(databaseCopyPath), plan.Files.Count + 1);
			var run = new CreateRun(operationId, request.Trigger, backupId, stagingDirectory, work);

			using var store = await _store.OpenActive(provider, recoveryKey, token);
			var contents = await _store.ReadContents(store, token);
			var stored = new StoredContent(contents.Recorded, await BackupContentStore.ListObjects(store, token));

			var items = await Scan(run, plan, databaseCopyPath, store, stored, token);
			var skipped = plan.Skipped.ToList();
			work.CompleteScan();

			if (IndexIsTooLarge(items))
			{
				return Fail(operationId,
					request.Trigger,
					backupId,
					BackupError.TooLarge,
					"The data folder holds more files than a backup can.");
			}

			if (!VolumeSpace.Holds(AvailableFreeSpace(stagingDirectory), work.NewBytes))
			{
				return Fail(operationId,
					request.Trigger,
					backupId,
					BackupError.InsufficientDiskSpace,
					"Not enough free space is available to store the backup.");
			}

			var written = await WriteNewContent(run, items, store, stored, token);
			await ValidateNewContent(run, written, store, token);

			var contentIndex = BuildIndex(items, skipped, schemaVersion);
			var manifest = BuildManifest(backupId,
				request,
				installationId,
				recoveryKey,
				schemaVersion,
				_time.GetUtcNow());
			manifest.ContentBytes = contentIndex.Entries.Sum(entry => entry.Size) + (contentIndex.Database?.Size ?? 0);

			// The snapshot file is what makes the backup exist. Everything it names is stored and read
			// back by now, so a run that stops before this line leaves only content nothing refers to.
			var snapshot
				= await BackupContentStore.WriteSnapshot(store, manifest, contentIndex, stagingDirectory, token);
			_health.Healed(written.Keys);
			await _catalog.Invalidate();

			var descriptor = new BackupDescriptor(manifest.BackupId,
				provider.ProviderId,
				snapshot.StorageId,
				Path.GetFileNameWithoutExtension(snapshot.Name),
				manifest.CreatedAt,
				manifest.Trigger,
				manifest.MacroDeckVersion,
				manifest.FormatVersion,
				manifest.Encryption.Version,
				manifest.ContentBytes.Value,
				provider.Capabilities.IsRemote,
				true,
				false,
				manifest.Note,
				[.. manifest.Components]);

			ReportStatus(operationId,
				BackupOperationStage.Completed,
				request.Trigger,
				backupId,
				100,
				work.TotalBytes,
				work.TotalBytes,
				1);

			// The backup is stored and reported Completed: a cancel arriving now must not turn it into a failure.
			await PublishListChanged("created", CancellationToken.None);
			if (contentIndex.Skipped.Count > 0)
			{
				await PublishIncomplete(backupId, contentIndex.Skipped.Count);
			}

			await _retention.Apply(CancellationToken.None);
			await CleanupStores(provider, recoveryKey);
			await PublishListChanged("retention", CancellationToken.None);

			return Result.Ok<BackupDescriptor, BackupError>(descriptor);
		}
		catch (OperationCanceledException) when (cancellation.IsCancelled || cancellationToken.IsCancellationRequested)
		{
			var cancelled = Fail(operationId,
				request.Trigger,
				backupId,
				BackupError.Cancelled,
				"The backup was cancelled.");
			if (cancellationToken.IsCancellationRequested)
			{
				throw;
			}

			return cancelled;
		}
		catch (BackupSnapshotException e)
		{
			_logger.Error(e, "The database could not be prepared for backup {BackupId}", backupId);

			return Fail(operationId, request.Trigger, backupId, e.Error, await UserFacingReason(e.Error));
		}
		catch (BackupCryptoException e)
		{
			return Fail(operationId, request.Trigger, backupId, MapCryptoError(e.Result), e.Message);
		}
		catch (BackupStoreException e)
		{
			return Fail(operationId, request.Trigger, backupId, e.Error, e.Message);
		}
		catch (IOException e) when (e is BackupFileLockedException || BackupFileLockedException.IsLockViolation(e))
		{
			return Fail(operationId, request.Trigger, backupId, BackupError.FileLocked, e.Message);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
		{
			return Fail(operationId, request.Trigger, backupId, BackupError.SnapshotFailed, e.Message);
		}
		finally
		{
			TryDeleteDirectory(stagingDirectory);
		}
	}

	public async Task<Result<IReadOnlyList<BackupDescriptor>, BackupError>> List(
		CancellationToken cancellationToken = default)
	{
		var backups = await _catalog.List(cancellationToken);
		return Result.Ok<IReadOnlyList<BackupDescriptor>, BackupError>(backups);
	}

	public async Task<Result<BackupInspection, BackupError>> Inspect(
		BackupSourceRef source,
		string? recoveryKey,
		CancellationToken cancellationToken = default)
	{
		var opened = await OpenSource(source, cancellationToken);
		if (!opened.Success)
		{
			return Result.Fail<BackupInspection, BackupError>(opened.Error!.Value, opened.ErrorMessage);
		}

		var (stream, provider) = opened.Data!;
		await using (stream)
		{
			var manifest = _archiveReader.ReadManifest(stream);
			if (manifest is null)
			{
				return Result.Fail<BackupInspection, BackupError>(BackupError.InvalidArchive);
			}

			if (manifest.FormatVersion > BackupArchiveManifest.CurrentFormatVersion)
			{
				return Result.Fail<BackupInspection, BackupError>(BackupError.UnsupportedVersion);
			}

			await using var scope = _scopeFactory.CreateAsyncScope();
			var recoveryKeyService = scope.ServiceProvider.GetRequiredService<IBackupRecoveryKeyService>();
			var resolved = await recoveryKeyService.Resolve(cancellationToken);
			var localKey = resolved.Success ? resolved.Data : null;
			var localKeyId = localKey is not null ? BackupKeyDerivation.DeriveKeyId(localKey) : null;
			var recoveryKeyRequired = localKeyId is null
				|| !string.Equals(manifest.RecoveryKeyId, localKeyId, StringComparison.Ordinal);

			byte[]? effectiveKey = null;
			var keySupplied = !string.IsNullOrWhiteSpace(recoveryKey);
			if (keySupplied && recoveryKeyService.TryParseExportedKey(recoveryKey, out var parsedKey))
			{
				effectiveKey = parsedKey;
			}
			else if (keySupplied && recoveryKeyRequired)
			{
				return Result.Fail<BackupInspection, BackupError>(BackupError.RecoveryKeyInvalid);
			}
			else if (!recoveryKeyRequired)
			{
				effectiveKey = localKey;
			}

			IReadOnlyList<BackupComponentGroupInfo> components;
			try
			{
				components = effectiveKey is null
					? DeclaredComponents(manifest)
					: await ReadComponents(source, provider, stream, effectiveKey, manifest, cancellationToken);
			}
			catch (BackupCryptoException e)
			{
				return Result.Fail<BackupInspection, BackupError>(MapCryptoError(e.Result), e.Message);
			}
			catch (BackupStoreException e)
			{
				return Result.Fail<BackupInspection, BackupError>(e.Error,
					e.Error == BackupError.InsufficientDiskSpace ? null : e.Message);
			}

			var name = source.FilePath is not null
				? Path.GetFileName(source.FilePath)
				: DisplayName(source.StorageId ?? string.Empty);
			var descriptor = new BackupDescriptor(manifest.BackupId,
				source.ProviderId ?? string.Empty,
				source.StorageId ?? name,
				name,
				manifest.CreatedAt,
				manifest.Trigger,
				manifest.MacroDeckVersion,
				manifest.FormatVersion,
				manifest.Encryption.Version,
				manifest.ContentBytes ?? stream.Length,
				provider?.Capabilities.IsRemote ?? false,
				!recoveryKeyRequired,
				false,
				manifest.Note,
				[.. manifest.Components]);

			return Result.Ok<BackupInspection, BackupError>(new BackupInspection(descriptor,
				recoveryKeyRequired,
				components));
		}
	}

	public async Task<Result<BackupDescriptor, BackupError>> Import(
		BackupSourceRef source,
		CancellationToken cancellationToken = default)
	{
		var opened = await OpenSource(source, cancellationToken);
		if (!opened.Success)
		{
			return Result.Fail<BackupDescriptor, BackupError>(opened.Error!.Value, opened.ErrorMessage);
		}

		var (stream, _) = opened.Data!;
		await using (stream)
		{
			var manifest = _archiveReader.ReadManifest(stream);
			if (manifest is null)
			{
				return Result.Fail<BackupDescriptor, BackupError>(BackupError.InvalidArchive);
			}

			if (manifest.FormatVersion > BackupArchiveManifest.CurrentFormatVersion)
			{
				return Result.Fail<BackupDescriptor, BackupError>(BackupError.UnsupportedVersion);
			}

			var existing = await _catalog.Find(manifest.BackupId, cancellationToken);
			if (existing is not null)
			{
				return Result.Ok<BackupDescriptor, BackupError>(existing);
			}

			var provider = _storageRegistry.Primary;
			var length = stream.Length;
			var storageId
				= $"imported-{manifest.CreatedAt:yyyyMMddTHHmmssZ}-{manifest.BackupId:N}{BackupFileNames.Extension}";

			var writeResult = await provider.Write(new BackupStorageWriteRequest(storageId,
					length,
					async (destination, ct) =>
					{
						stream.Position = 0;
						await stream.CopyToAsync(destination, ct);
					}),
				cancellationToken);

			if (!writeResult.Success)
			{
				return Result.Fail<BackupDescriptor, BackupError>(writeResult.Error!.Value, writeResult.ErrorMessage);
			}

			MarkImported(manifest.BackupId);
			await _catalog.Invalidate();

			var localKeyId = await LocalRecoveryKey.ResolveId(_scopeFactory, cancellationToken);
			var descriptor = new BackupDescriptor(manifest.BackupId,
				provider.ProviderId,
				writeResult.Data!.StorageId,
				writeResult.Data.Name,
				manifest.CreatedAt,
				manifest.Trigger,
				manifest.MacroDeckVersion,
				manifest.FormatVersion,
				manifest.Encryption.Version,
				writeResult.Data.SizeBytes,
				provider.Capabilities.IsRemote,
				localKeyId is not null && string.Equals(manifest.RecoveryKeyId, localKeyId, StringComparison.Ordinal),
				true,
				manifest.Note,
				[.. manifest.Components]);

			await PublishListChanged("imported", cancellationToken);

			return Result.Ok<BackupDescriptor, BackupError>(descriptor);
		}
	}

	public async Task<Result<BackupError>> Delete(Guid backupId, CancellationToken cancellationToken = default)
	{
		var descriptor = await _catalog.Find(backupId, cancellationToken);
		if (descriptor is null)
		{
			return Result.Fail(BackupError.NotFound, "The backup was not found.");
		}

		var provider = _storageRegistry.Find(descriptor.ProviderId);
		if (provider is null)
		{
			return Result.Fail(BackupError.ProviderUnavailable, "The storage provider is not available.");
		}

		var deleteResult = await provider.Delete(descriptor.StorageId, cancellationToken);
		if (!deleteResult.Success)
		{
			return deleteResult;
		}

		_health.Clear(backupId);
		DeletePreparedExport(backupId);

		if (BackupContentStore.IsSnapshot(descriptor.StorageId))
		{
			await TryCleanupStores(provider);
		}

		await _catalog.Invalidate();
		await PublishListChanged("deleted", cancellationToken);

		return Result.Ok<BackupError>();
	}

	public Task<long> GetStorageBytes(CancellationToken cancellationToken = default)
	{
		return _catalog.StorageBytes(cancellationToken);
	}

	private async Task TryCleanupStores(IBackupStorageProvider provider)
	{
		var leaseResult = _gate.TryAcquire(BackupOperationKind.Delete, BackupTrigger.Manual);
		if (!leaseResult.Success)
		{
			return;
		}

		using var lease = leaseResult.Data!;
		var (_, key) = await LocalRecoveryKey.Resolve(_scopeFactory, CancellationToken.None);
		await CleanupStores(provider, key);
	}

	private async Task CleanupStores(IBackupStorageProvider provider, byte[]? recoveryKey)
	{
		// A staged restore was prepared against the backups as they are, so nothing is removed under it.
		if (_gate.RestorePending)
		{
			return;
		}

		try
		{
			await _store.Cleanup(provider, recoveryKey, CancellationToken.None);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or BackupStoreException)
		{
			_logger.Warning(e, "The backup stores were not cleaned up");
		}

		await _catalog.Invalidate();
	}

	private async Task<Result<IBackupOperationLease, BackupError>> AcquireCreateLease(
		BackupTrigger trigger,
		CancellationToken cancellationToken)
	{
		// The two triggers that block something destructive wait up to a minute for the lease; every
		// other trigger only takes it if it is immediately free, since a caller that is not blocked on
		// the result can safely be represented by whatever backup is already running instead of queuing.
		return trigger is BackupTrigger.BeforeHostUpdate or BackupTrigger.BeforeRestore
			? await _gate.Acquire(BackupOperationKind.Create, trigger, _waitingTriggerTimeout, cancellationToken)
			: _gate.TryAcquire(BackupOperationKind.Create, trigger);
	}

	private async Task<string?> UserFacingReason(BackupError error)
	{
		try
		{
			return await ActiveLocalization.Resolve(_scopeFactory, BackupDtoMapper.DefaultMessage(error));
		}
		catch (Exception e)
		{
			// The language is read from the database whose copy just failed, and the failure must still be reported.
			_logger.Warning(e, "The reason of a failed backup could not be localized");

			return null;
		}
	}

	private Result<BackupDescriptor, BackupError> Fail(
		Guid operationId,
		BackupTrigger trigger,
		Guid backupId,
		BackupError error,
		string? errorMessage)
	{
		ReportStatus(operationId,
			BackupOperationStage.Failed,
			trigger,
			backupId,
			error: error,
			errorMessage: errorMessage);
		return Result.Fail<BackupDescriptor, BackupError>(error, errorMessage);
	}

	private void ReportProgress(
		CreateRun run,
		BackupOperationStage stage,
		double fraction,
		long processed,
		long total)
	{
		ReportStatus(run.OperationId,
			stage,
			run.Trigger,
			run.BackupId,
			ToPercent(fraction),
			Math.Min(processed, total),
			total,
			fraction);
	}

	private static int ToPercent(double fraction)
	{
		return Math.Min(99, (int)Math.Floor(fraction * 100));
	}

	private void ReportStatus(
		Guid operationId,
		BackupOperationStage stage,
		BackupTrigger trigger,
		Guid? backupId,
		int? percentComplete = null,
		long? bytesProcessed = null,
		long? totalBytes = null,
		double? fraction = null,
		BackupError? error = null,
		string? errorMessage = null,
		BackupOperationKind kind = BackupOperationKind.Create)
	{
		_progress.Report(new BackupOperationStatus(operationId,
			kind,
			stage,
			trigger,
			percentComplete,
			bytesProcessed,
			totalBytes,
			backupId,
			error,
			errorMessage,
			_time.GetUtcNow()) { ProgressFraction = fraction });
	}

	private sealed class ByteCounter : IProgress<long>
	{
		private readonly Action<long> _advanced;
		private long _processed;

		public ByteCounter(Action<long> advanced)
		{
			_advanced = advanced;
		}

		public void Report(long value)
		{
			_processed += value;
			_advanced(_processed);
		}
	}

	private sealed class ByteStep : IProgress<long>
	{
		private readonly Action<long> _advanced;

		public ByteStep(Action<long> advanced)
		{
			_advanced = advanced;
		}

		public void Report(long value)
		{
			_advanced(value);
		}
	}

	private async Task<Result<ResolvedSource, BackupError>> OpenSource(
		BackupSourceRef source,
		CancellationToken cancellationToken)
	{
		if (!string.IsNullOrWhiteSpace(source.FilePath))
		{
			if (!File.Exists(source.FilePath))
			{
				return Result.Fail<ResolvedSource, BackupError>(BackupError.NotFound, "The file was not found.");
			}

			try
			{
				Stream stream = new FileStream(source.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
				return Result.Ok<ResolvedSource, BackupError>(new ResolvedSource(stream, null));
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				return Result.Fail<ResolvedSource, BackupError>(BackupError.StorageFailure, e.Message);
			}
		}

		if (!string.IsNullOrWhiteSpace(source.ProviderId) && !string.IsNullOrWhiteSpace(source.StorageId))
		{
			var provider = _storageRegistry.Find(source.ProviderId);
			if (provider is null)
			{
				return Result.Fail<ResolvedSource, BackupError>(BackupError.ProviderUnavailable,
					"The storage provider is not available.");
			}

			var opened = await provider.OpenRead(source.StorageId, cancellationToken);
			if (!opened.Success)
			{
				return Result.Fail<ResolvedSource, BackupError>(opened.Error!.Value, opened.ErrorMessage);
			}

			return Result.Ok<ResolvedSource, BackupError>(new ResolvedSource(opened.Data!, provider));
		}

		return Result.Fail<ResolvedSource, BackupError>(BackupError.ValidationError,
			"A backup source must specify a file path or a provider and storage id.");
	}

	private async Task<IReadOnlyList<BackupComponentGroupInfo>> ReadComponents(
		BackupSourceRef source,
		IBackupStorageProvider? provider,
		Stream archive,
		byte[] key,
		BackupArchiveManifest manifest,
		CancellationToken cancellationToken)
	{
		var index = provider is not null
			&& source.StorageId is { } storageId
			&& BackupContentStore.IsSnapshot(storageId)
				? await ReadSnapshotIndex(provider, storageId, key, cancellationToken)
				: await ReadArchiveIndex(archive, key, cancellationToken);
		if (index is null)
		{
			return DeclaredComponents(manifest);
		}

		var byId = index.Components.ToDictionary(component => component.Id);

		return
		[
			.. manifest.Components.Select(id => byId.TryGetValue(id, out var component)
				? new BackupComponentGroupInfo(id,
					component.EntryCount,
					component.ByteSize,
					BackupComponentGroups.Definition(id).Requires)
				: new BackupComponentGroupInfo(id, 0, 0, BackupComponentGroups.Definition(id).Requires))
		];
	}

	private async Task<BackupContentIndex> ReadSnapshotIndex(
		IBackupStorageProvider provider,
		string storageId,
		byte[] key,
		CancellationToken cancellationToken)
	{
		var storeId = BackupContentStore.StoreIdOf(storageId);
		var location = storeId is null
			? null
			: await BackupContentStore.Find(provider, storeId.Value, cancellationToken);
		if (location?.Document is null)
		{
			throw new BackupStoreException(BackupError.IntegrityFailure,
				"The store this backup belongs to cannot be read.");
		}

		using var store = BackupContentStore.Open(location, key)
			?? throw new BackupStoreException(BackupError.RecoveryKeyInvalid,
				"The backup could not be opened with this recovery key.");

		return await _store.ReadIndex(store, storageId, cancellationToken);
	}

	private async Task<BackupContentIndex?> ReadArchiveIndex(
		Stream archive,
		byte[] key,
		CancellationToken cancellationToken)
	{
		Directory.CreateDirectory(_paths.RestoreStagingDirectory);
		if (!VolumeSpace.Holds(AvailableFreeSpace(_paths.RestoreStagingDirectory), archive.Length))
		{
			throw new BackupStoreException(BackupError.InsufficientDiskSpace,
				"Not enough free space is available to open the backup.");
		}

		var tempPath = Path.Combine(_paths.RestoreStagingDirectory, Guid.NewGuid().ToString("N") + ".tmp");

		try
		{
			await _archiveReader.DecryptPayload(archive, key, tempPath, cancellationToken: cancellationToken);

			using var payload = new FileStream(tempPath, FileMode.Open, FileAccess.Read, FileShare.Read);
			using var zip = new ZipArchive(payload, ZipArchiveMode.Read);
			var read = await BackupContentIndexReader.Read(zip, cancellationToken);

			return read.Success ? read.Data : null;
		}
		finally
		{
			TryDeleteFile(tempPath);
		}
	}

	private void MarkImported(Guid backupId)
	{
		var path = ImportedBackupRegistry.ResolvePath(_paths);
		var document = _importedStore.Read<ImportedBackupsDocument>(path, false);
		if (document is null && (File.Exists(path) || File.Exists(path + DurableJsonFile.BackupSuffix)))
		{
			_logger.Warning("The imported backups file {Path} could not be read; backup {BackupId} is not marked "
				+ "as imported",
				path,
				backupId);
			return;
		}

		document ??= new ImportedBackupsDocument();
		if (document.BackupIds.Contains(backupId))
		{
			return;
		}

		document.BackupIds.Add(backupId);
		_importedStore.Write(path, document);
	}

	private async Task PublishListChanged(string reason, CancellationToken cancellationToken)
	{
		await using var scope = _scopeFactory.CreateAsyncScope();
		var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
		await publisher.Publish(new BackupListChangedNotification(reason), cancellationToken);
	}

	private async Task PublishIncomplete(Guid backupId, int skippedFiles)
	{
		_logger.Warning("Backup {BackupId} was stored without {SkippedFiles} file(s) that could not be read",
			backupId,
			skippedFiles);
		await using var scope = _scopeFactory.CreateAsyncScope();
		var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
		await publisher.Publish(new BackupCompletedIncompleteNotification(backupId, skippedFiles),
			CancellationToken.None);
	}

	private static BackupArchiveManifest BuildManifest(
		Guid backupId,
		CreateBackupRequest request,
		Guid installationId,
		ReadOnlyMemory<byte> recoveryKey,
		string schemaVersion,
		DateTimeOffset createdAt)
	{
		return new BackupArchiveManifest
		{
			BackupId = backupId,
			MacroDeckVersion = HostVersion.Current,
			CreatedAt = createdAt,
			Trigger = request.Trigger,
			InstallationId = installationId,
			RecoveryKeyId = BackupKeyDerivation.DeriveKeyId(recoveryKey.Span),
			Note = request.Note,
			HostPlatform = RuntimeInformation.RuntimeIdentifier,
			DatabaseSchemaVersion = schemaVersion,
			Components = [.. BackupComponentGroups.AllIds]
		};
	}

	private static IReadOnlyList<BackupComponentGroupInfo> DeclaredComponents(BackupArchiveManifest manifest)
	{
		return
		[
			.. manifest.Components.Select(id =>
				new BackupComponentGroupInfo(id, 0, 0, BackupComponentGroups.Definition(id).Requires))
		];
	}

	private static BackupError MapCryptoError(BackupDecryptResult result)
	{
		return result switch
		{
			BackupDecryptResult.WrongKey => BackupError.RecoveryKeyInvalid,
			BackupDecryptResult.Corrupt or BackupDecryptResult.Truncated => BackupError.IntegrityFailure,
			BackupDecryptResult.UnsupportedAlgorithm => BackupError.UnsupportedEncryption,
			BackupDecryptResult.TooLarge => BackupError.TooLarge,
			_ => BackupError.InvalidArchive
		};
	}

	private static string DisplayName(string storageId)
	{
		var name = storageId[(storageId.LastIndexOf('/') + 1)..];

		return name.EndsWith(BackupFileNames.SnapshotExtension, StringComparison.OrdinalIgnoreCase)
			? name[..^BackupFileNames.SnapshotExtension.Length]
			: name;
	}

	private static long FileLength(string path)
	{
		var info = new FileInfo(path);

		return info.Exists ? info.Length : 0;
	}

	private static void TryDeleteFile(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
		}
	}

	private static void TryDeleteDirectory(string path)
	{
		try
		{
			if (Directory.Exists(path))
			{
				Directory.Delete(path, true);
			}
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
		}
	}

	private sealed record ResolvedSource(Stream Stream, IBackupStorageProvider? Provider);
}
