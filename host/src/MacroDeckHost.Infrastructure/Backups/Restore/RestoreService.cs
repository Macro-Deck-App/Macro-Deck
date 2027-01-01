using System.Security.Cryptography;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Lifecycle;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups.Crypto;
using MacroDeckHost.Infrastructure.Backups.Store;
using MacroDeckHost.Application.Security.KeyRing;
using MacroDeckHost.Infrastructure.Security.KeyRing.Escrow;
using MacroDeckHost.Infrastructure.Persistence;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Backups.Restore;

public sealed class RestoreService : IRestoreService, IDisposable
{
	private static readonly TimeSpan _leaseTimeout = TimeSpan.FromSeconds(60);
	private const double DecryptShare = 0.5;

	private readonly IBackupOperationGate _gate;
	private readonly IBackupOperationCancellation _cancellation;
	private readonly IBackupProgressReporter _progress;
	private readonly IBackupCatalog _catalog;
	private readonly BackupContentSources _sources;
	private readonly IBackupService _backupService;
	private readonly IApplicationRestartService _restart;
	private readonly IMacroDeckPaths _paths;
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly TimeProvider _time;
	private readonly DurableJsonFile _pendingStore;
	private readonly IKeyRingProtectionService _keyRing;
	private readonly ILogger _logger;
	private readonly Lock _pendingSync = new();
	private readonly SemaphoreSlim _pendingGate = new(1, 1);

	private PendingRestoreInfo? _cachedPending;
	private bool _pendingLoaded;

	public RestoreService(
		IBackupOperationGate gate,
		IBackupOperationCancellation cancellation,
		IBackupProgressReporter progress,
		IBackupCatalog catalog,
		BackupContentSources sources,
		IBackupService backupService,
		IApplicationRestartService restart,
		IMacroDeckPaths paths,
		IServiceScopeFactory scopeFactory,
		TimeProvider time,
		IKeyRingProtectionService keyRing,
		ILogger logger)
	{
		_keyRing = keyRing;
		_logger = logger.ForContext<RestoreService>();
		_gate = gate;
		_cancellation = cancellation;
		_progress = progress;
		_catalog = catalog;
		_sources = sources;
		_backupService = backupService;
		_restart = restart;
		_paths = paths;
		_scopeFactory = scopeFactory;
		_time = time;
		_pendingStore = new DurableJsonFile("pending restore",
			PersistenceJsonOptions.RejectNulls,
			logger.ForContext<RestoreService>());
	}

	internal Func<string, long> AvailableFreeSpace { get; set; } = VolumeSpace.Available;

	public PendingRestoreInfo? Pending
	{
		get
		{
			lock (_pendingSync)
			{
				if (_pendingLoaded)
				{
					return _cachedPending;
				}

				_cachedPending = ReadPendingFromDisk();
				_pendingLoaded = true;

				return _cachedPending;
			}
		}
	}

	public async Task<Result<PreparedRestore, BackupError>> Prepare(
		PrepareRestoreRequest request,
		bool proceedWithoutSafetyBackup = false,
		CancellationToken cancellationToken = default)
	{
		if (_pendingStore.Read<PendingRestoreDocument>(MarkerPath(), false) is { } pending
			&& StagedRestoreApplier.HasBegun(pending))
		{
			return Result.Fail<PreparedRestore, BackupError>(BackupError.RestorePending);
		}

		var leaseResult = await _gate.Acquire(BackupOperationKind.Restore,
			BackupTrigger.BeforeRestore,
			_leaseTimeout,
			cancellationToken);
		if (!leaseResult.Success)
		{
			return Result.Fail<PreparedRestore, BackupError>(leaseResult.Error!.Value, leaseResult.ErrorMessage);
		}

		var lease = leaseResult.Data!;
		var leaseHeld = true;

		void ReleaseLease()
		{
			if (leaseHeld)
			{
				lease.Dispose();
				leaseHeld = false;
			}
		}

		var operationId = lease.OperationId;
		using var cancellation = _cancellation.Begin(operationId, cancellationToken);
		var token = cancellation.Token;
		var restoreId = Guid.NewGuid();
		string? stagingDirectory = null;
		byte[]? archiveKek = null;
		var succeeded = false;

		try
		{
			ReportStatus(operationId, BackupOperationStage.Preparing, request.BackupId);

			var descriptor = await _catalog.Find(request.BackupId, token);
			if (descriptor is null)
			{
				return Fail(operationId, request.BackupId, BackupError.NotFound, "The backup was not found.");
			}

			stagingDirectory = Path.Combine(_paths.RestoreStagingDirectory, restoreId.ToString("N"));
			var applyDirectory = Path.Combine(stagingDirectory, "apply");
			Directory.CreateDirectory(applyDirectory);

			ReportStatus(operationId, BackupOperationStage.Validating, request.BackupId);

			var isSnapshot = BackupContentStore.IsSnapshot(descriptor.StorageId);
			if (!isSnapshot && !HasSpaceFor(descriptor.SizeBytes))
			{
				return FailForSpace(operationId, request.BackupId);
			}

			var decryptShare = isSnapshot ? 0 : DecryptShare;
			var decrypted = 0L;
			var opened = await _sources.Open(descriptor,
				request.RecoveryKey,
				stagingDirectory,
				new Progress(read =>
				{
					decrypted += read;
					ReportProgress(operationId,
						request.BackupId,
						decryptShare * Share(decrypted, descriptor.SizeBytes),
						decrypted,
						descriptor.SizeBytes);
				}),
				token);
			if (!opened.Success)
			{
				return opened.Error is BackupError.InvalidArchive or BackupError.TooLarge
					? Refuse(operationId, request.BackupId, opened.Error.Value, opened.ErrorMessage)
					: Fail(operationId, request.BackupId, opened.Error!.Value, opened.ErrorMessage);
			}

			var selection = BackupComponentSelection.Expand(request.Components,
				BackupComponentGroups.AllIds.Except(request.Components).ToList());
			var effective = selection.Effective.ToHashSet();

			List<PendingRestoreFile> files;
			List<string> tables =
			[
				.. selection.Effective
					.SelectMany(group => BackupComponentGroups.Definition(group).Tables)
					.Distinct()
			];
			string? databasePath;

			await using (var source = opened.Data!)
			{
				var selected = source.Index.Entries.Where(entry => effective.Contains(entry.Component)).ToList();
				var total = selected.Sum(source.LengthOf) + (tables.Count > 0 ? source.DatabaseLength : 0);
				var extracted = 0L;

				var targets = ResolveTargets(selected, stagingDirectory);
				if (!targets.Success)
				{
					return Refuse(operationId, request.BackupId, targets.Error!.Value, targets.ErrorMessage);
				}

				// The safety backup removes its database copy before the tables are swapped, so only the larger
				// of the two is needed on top. What it stores for good is checked when it is created.
				var afterwards = Math.Max(proceedWithoutSafetyBackup ? 0 : FileLength(_paths.DatabasePath),
					tables.Count > 0 ? BytesToApply(source.DatabaseLength) : 0);
				if (!HasSpaceFor(total + afterwards))
				{
					return FailForSpace(operationId, request.BackupId);
				}

				void Extracted(long read)
				{
					extracted += read;
					ReportProgress(operationId,
						request.BackupId,
						decryptShare + (1 - decryptShare) * Share(extracted, total),
						extracted,
						total);
				}

				var filesResult = await ExtractFiles(source, targets.Data!, applyDirectory, Extracted, token);
				if (!filesResult.Success)
				{
					return filesResult.Error is BackupError.InvalidArchive or BackupError.TooLarge
						? Refuse(operationId, request.BackupId, filesResult.Error.Value, filesResult.ErrorMessage)
						: Fail(operationId, request.BackupId, filesResult.Error!.Value, filesResult.ErrorMessage);
				}

				files = filesResult.Data!;
				archiveKek = OpenArchiveKek(applyDirectory, source.RecoveryKey);

				if (tables.Count > 0)
				{
					var databaseResult = await ExtractDatabase(source, stagingDirectory, Extracted, token);
					if (!databaseResult.Success)
					{
						return databaseResult.Error == BackupError.TooLarge
							? Refuse(operationId, request.BackupId, BackupError.TooLarge, databaseResult.ErrorMessage)
							: Fail(operationId,
								request.BackupId,
								databaseResult.Error!.Value,
								databaseResult.ErrorMessage);
					}

					databasePath = databaseResult.Data;
				}
				else
				{
					databasePath = null;
				}
			}

			if (databasePath is not null)
			{
				// The applier copies rows column-by-column into the current schema, so an archive from an
				// older Macro Deck has to be migrated to the current schema on this staged copy - before
				// anything is applied - or the copy at boot would fail after files were already swapped.
				try
				{
					DatabaseMigrationHelper.Migrate(databasePath);
				}
				catch (DatabaseMigrationException ex) when (ex.FromNewerHost)
				{
					return Refuse(operationId, request.BackupId, BackupError.UnsupportedVersion, ex.Message);
				}
				catch (DatabaseMigrationException ex)
				{
					return Refuse(operationId, request.BackupId, BackupError.IncompatibleVersion, ex.Message);
				}
			}

			ReportStatus(operationId, BackupOperationStage.Restoring, request.BackupId);

			// Marked pending before the lease is released, so nothing else can slip into the gate while the
			// safety backup runs. The gate admits BeforeRestore specifically for this, which is also why the
			// lease has to be released first: the safety backup goes through IBackupService.Create and would
			// otherwise wait on the lease this method still holds.
			_gate.RestorePending = true;
			ReleaseLease();

			Guid? safetyBackupId = null;
			var safetyBackupCreated = false;

			var safetyBackup = await _backupService.Create(new CreateBackupRequest(BackupTrigger.BeforeRestore,
					$"Before restoring backup {request.BackupId:N}",
					true),
				token);

			if (safetyBackup.Success)
			{
				safetyBackupId = safetyBackup.Data!.BackupId;
				safetyBackupCreated = true;
			}
			else if (!proceedWithoutSafetyBackup || safetyBackup.Error == BackupError.Cancelled)
			{
				return Fail(operationId, request.BackupId, safetyBackup.Error!.Value, safetyBackup.ErrorMessage);
			}

			if (!HasSpaceFor(BytesToApply(databasePath)))
			{
				return FailForSpace(operationId, request.BackupId);
			}

			var stagedAt = _time.GetUtcNow();
			var components = selection.Effective.ToList();
			var document = new PendingRestoreDocument
			{
				RestoreId = restoreId,
				BackupId = request.BackupId,
				StagedAt = stagedAt,
				Components = components,
				StagingDirectory = stagingDirectory,
				ApplyDirectory = applyDirectory,
				DatabasePath = databasePath,
				Files = files,
				Tables = tables
			};

			await RememberRecoveryKey();

			var info = new PendingRestoreInfo(restoreId, request.BackupId, stagedAt, components);
			if (!await MakePending(document, info, archiveKek))
			{
				return Fail(operationId, request.BackupId, BackupError.RestoreStagingFailed, null);
			}

			succeeded = true;
			await PublishPendingChanged(info, CancellationToken.None);

			ReportStatus(operationId, BackupOperationStage.Completed, request.BackupId);

			return Result.Ok<PreparedRestore, BackupError>(new PreparedRestore(restoreId,
				request.BackupId,
				selection.Effective,
				selection.AutoSelected,
				selection.Warnings,
				safetyBackupId,
				safetyBackupCreated));
		}
		catch (OperationCanceledException) when (cancellation.IsCancelled || cancellationToken.IsCancellationRequested)
		{
			var cancelled = Fail(operationId, request.BackupId, BackupError.Cancelled, "The restore was cancelled.");
			if (cancellationToken.IsCancellationRequested)
			{
				throw;
			}

			return cancelled;
		}
		catch (BackupCryptoException e)
		{
			return Fail(operationId, request.BackupId, MapCryptoError(e.Result), e.Message);
		}
		catch (BackupStoreException e)
		{
			return Fail(operationId, request.BackupId, e.Error, e.Message);
		}
		catch (InvalidDataException e)
		{
			return Refuse(operationId, request.BackupId, BackupError.InvalidArchive, e.Message);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
		{
			return Fail(operationId, request.BackupId, BackupError.RestoreStagingFailed, e.Message);
		}
		finally
		{
			ReleaseLease();

			if (archiveKek is not null)
			{
				CryptographicOperations.ZeroMemory(archiveKek);
			}

			if (!succeeded)
			{
				// Prepare marks the restore pending before the safety backup runs, so any failure after that
				// point has to clear it again or the host refuses every backup until it is restarted.
				_gate.RestorePending = Pending is not null;

				if (stagingDirectory is not null)
				{
					TryDeleteDirectory(stagingDirectory);
				}
			}
		}
	}

	private async Task RememberRecoveryKey()
	{
		await using var scope = _scopeFactory.CreateAsyncScope();
		await scope.ServiceProvider.GetRequiredService<IBackupRecoveryKeyService>()
			.RememberBeforeRestore(CancellationToken.None);
	}

	// An earlier restore gives way only here, where nothing but these writes can fail. All restores share
	// one keystore entry, so its marker is gone before that entry changes.
	private async Task<bool> MakePending(PendingRestoreDocument document, PendingRestoreInfo info, byte[]? archiveKek)
	{
		await _pendingGate.WaitAsync();
		try
		{
			var earlier = _pendingStore.Read<PendingRestoreDocument>(MarkerPath(), false);
			if (earlier is not null && !await Withdraw(earlier))
			{
				_logger.Warning("The restore {RestoreId} is still pending and could not be withdrawn",
					earlier.RestoreId);

				return false;
			}

			try
			{
				if (archiveKek is not null)
				{
					await _keyRing.StageRestoredKek(archiveKek);
				}

				_pendingStore.Write(MarkerPath(), document);
			}
			catch
			{
				await Withdraw(document);
				if (earlier is not null)
				{
					await PublishPendingChanged(null, CancellationToken.None);
				}

				throw;
			}

			SetCachedPending(info);
			_gate.RestorePending = true;

			return true;
		}
		finally
		{
			_pendingGate.Release();
		}
	}

	// Recovered while the recovery key for the archive is still in hand, otherwise the restored host would
	// start locked and ask for the key that was just typed. Nothing in the staging directory may change.
	private byte[]? OpenArchiveKek(string applyDirectory, byte[] recoveryKey)
	{
		var stagedKeys = Path.Combine(applyDirectory, "keys");
		var (result, kek) = new KekEscrowStore(_logger, _time).TryOpen(stagedKeys, recoveryKey, false);

		return result == KekEscrowResult.Ok ? kek : null;
	}

	private bool HasSpaceFor(long bytes)
	{
		var available = Math.Min(AvailableFreeSpace(_paths.RestoreStagingDirectory),
			AvailableFreeSpace(_paths.DataRootDirectory));

		return VolumeSpace.Holds(available, bytes);
	}

	// The database grows by the restored rows while the old ones stay in it, and until the swap is
	// committed the write-ahead log holds the same pages once more.
	private long BytesToApply(string? databasePath)
	{
		return databasePath is null ? 0 : BytesToApply(FileLength(databasePath));
	}

	private long BytesToApply(long archiveDatabaseLength)
	{
		return FileLength(_paths.DatabasePath) + 2 * archiveDatabaseLength;
	}

	private static long FileLength(string path)
	{
		var info = new FileInfo(path);

		return info.Exists ? info.Length : 0;
	}

	public Task<Result<CommitRestoreResult, BackupError>> Commit(
		Guid restoreId,
		CancellationToken cancellationToken = default)
	{
		var pending = Pending;
		if (pending is null || pending.RestoreId != restoreId)
		{
			return Task.FromResult(Result.Fail<CommitRestoreResult, BackupError>(BackupError.NotFound,
				"No matching pending restore was found."));
		}

		var requested = _restart.Request("restore");
		var availability = _restart.Availability;

		return Task.FromResult(Result.Ok<CommitRestoreResult, BackupError>(new CommitRestoreResult(requested.Success,
			availability.Supported,
			requested.Success ? null : requested.ErrorMessage ?? availability.Reason)));
	}

	public async Task<Result<BackupError>> Cancel(Guid restoreId, CancellationToken cancellationToken = default)
	{
		await _pendingGate.WaitAsync(cancellationToken);
		try
		{
			var document = _pendingStore.Read<PendingRestoreDocument>(MarkerPath(), false);
			if (document is null || document.RestoreId != restoreId)
			{
				return Result.Fail(BackupError.NotFound, "No matching pending restore was found.");
			}

			// Its staging folder can hold the only copy of the original files, which the next start puts back.
			if (StagedRestoreApplier.HasBegun(document))
			{
				return Result.Fail(BackupError.RestorePending);
			}

			if (!await Withdraw(document))
			{
				return Result.Fail(BackupError.RestoreStagingFailed);
			}

			_gate.RestorePending = false;
		}
		finally
		{
			_pendingGate.Release();
		}

		await PublishPendingChanged(null, cancellationToken);

		return Result.Ok<BackupError>();
	}

	public void Dispose()
	{
		_pendingGate.Dispose();
	}

	// Its key is only removed once the marker is gone, a restore that still runs at the next start needs it.
	private async Task<bool> Withdraw(PendingRestoreDocument document)
	{
		_pendingStore.Delete(MarkerPath());
		if (File.Exists(MarkerPath()))
		{
			return false;
		}

		SetCachedPending(null);
		TryDeleteDirectory(document.StagingDirectory);
		await _keyRing.DiscardRestoredKek();

		return true;
	}

	// Two entries that end up as one file would silently lose one of them, so they are refused. On a volume
	// that tells upper and lower case apart they are two files and both are restored.
	private Result<List<RestoreTarget>, BackupError> ResolveTargets(
		List<BackupContentEntry> entries,
		string stagingDirectory)
	{
		var targets = new List<RestoreTarget>(entries.Count);
		var seen = new HashSet<string>(IgnoresCase(stagingDirectory) || IgnoresCase(_paths.DataRootDirectory)
			? StringComparer.OrdinalIgnoreCase
			: StringComparer.Ordinal);

		foreach (var entry in entries)
		{
			var path = BackupArchiveLimits.ResolveRestorePath(_paths.DataRootDirectory, entry.Path, entry.Component);
			if (path is null || !seen.Add(path))
			{
				return Result.Fail<List<RestoreTarget>, BackupError>(BackupError.InvalidArchive,
					$"The archive entry '{entry.Path}' is not a file of its own in the data folder.");
			}

			targets.Add(new RestoreTarget(entry, path));
		}

		return Result.Ok<List<RestoreTarget>, BackupError>(targets);
	}

	private static bool IgnoresCase(string directory)
	{
		var name = $"case-probe-{Guid.NewGuid():N}";
		using var probe = new FileStream(Path.Combine(directory, name),
			FileMode.CreateNew,
			FileAccess.Write,
			FileShare.ReadWrite | FileShare.Delete,
			1,
			FileOptions.DeleteOnClose);

		return File.Exists(Path.Combine(directory, name.ToUpperInvariant()));
	}

	private static async Task<Result<List<PendingRestoreFile>, BackupError>> ExtractFiles(
		IBackupContentSource source,
		List<RestoreTarget> targets,
		string applyDirectory,
		Action<long> extracted,
		CancellationToken cancellationToken)
	{
		var files = new List<PendingRestoreFile>();

		foreach (var (entry, path) in targets)
		{
			cancellationToken.ThrowIfCancellationRequested();

			var targetPath = BackupArchiveLimits.ResolveInside(applyDirectory, path);
			if (targetPath is null)
			{
				return Result.Fail<List<PendingRestoreFile>, BackupError>(BackupError.InvalidArchive,
					$"The archive entry '{entry.Path}' points outside the restore folder.");
			}

			// The name comparison cannot know every rule of the volume, for example how it treats accents.
			if (File.Exists(targetPath))
			{
				return Result.Fail<List<PendingRestoreFile>, BackupError>(BackupError.InvalidArchive,
					$"The archive entry '{entry.Path}' falls on a file another entry already wrote.");
			}

			Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);

			string? digest;
			await using (var content = await source.OpenEntry(entry, cancellationToken))
			await using (var target = new FileStream(targetPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
				digest = await CopyBounded(content, target, source.LengthOf(entry), extracted, cancellationToken);
			}

			if (digest is null)
			{
				return Result.Fail<List<PendingRestoreFile>, BackupError>(BackupError.TooLarge,
					$"The archive entry '{entry.Path}' expands beyond its recorded size.");
			}

			if (!source.VerifiesContentOnRead
				&& !string.Equals(digest, entry.Sha256, StringComparison.OrdinalIgnoreCase))
			{
				return Result.Fail<List<PendingRestoreFile>, BackupError>(BackupError.IntegrityFailure,
					$"The staged file '{entry.Path}' does not match its recorded checksum.");
			}

			files.Add(new PendingRestoreFile
			{
				RelativePath = path,
				Sha256 = digest,
				Component = entry.Component
			});
		}

		return Result.Ok<List<PendingRestoreFile>, BackupError>(files);
	}

	private static async Task<Result<string, BackupError>> ExtractDatabase(
		IBackupContentSource source,
		string stagingDirectory,
		Action<long> extracted,
		CancellationToken cancellationToken)
	{
		var databasePath = Path.Combine(stagingDirectory, "database.db");

		string? digest;
		await using (var content = await source.OpenDatabase(cancellationToken))
		await using (var target = new FileStream(databasePath, FileMode.Create, FileAccess.Write, FileShare.None))
		{
			digest = await CopyBounded(content, target, source.DatabaseLength, extracted, cancellationToken);
		}

		if (digest is null)
		{
			return Result.Fail<string, BackupError>(BackupError.TooLarge,
				"The archive database expands beyond its recorded size.");
		}

		var expectedHash = source.Index.Database?.Sha256;
		if (!string.IsNullOrEmpty(expectedHash)
			&& !string.Equals(digest, expectedHash, StringComparison.OrdinalIgnoreCase))
		{
			return Result.Fail<string, BackupError>(BackupError.IntegrityFailure,
				"The staged database does not match its recorded checksum.");
		}

		return Result.Ok<string, BackupError>(databasePath);
	}

	private static async Task<string?> CopyBounded(
		Stream source,
		Stream destination,
		long limit,
		Action<long> copied,
		CancellationToken cancellationToken)
	{
		using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		var buffer = new byte[81_920];
		var total = 0L;

		while (true)
		{
			var read = await source.ReadAsync(buffer, cancellationToken);
			if (read == 0)
			{
				return Convert.ToHexStringLower(hash.GetHashAndReset());
			}

			total += read;
			if (total > limit)
			{
				return null;
			}

			hash.AppendData(buffer, 0, read);
			await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
			copied(read);
		}
	}

	private static double Share(long processed, long total)
	{
		return total > 0 ? Math.Clamp((double)processed / total, 0, 1) : 0;
	}

	private async Task PublishPendingChanged(PendingRestoreInfo? pending, CancellationToken cancellationToken)
	{
		await using var scope = _scopeFactory.CreateAsyncScope();
		var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();
		await publisher.Publish(new RestorePendingChangedNotification(pending, _restart.Availability.Supported),
			cancellationToken);
	}

	private void SetCachedPending(PendingRestoreInfo? info)
	{
		lock (_pendingSync)
		{
			_cachedPending = info;
			_pendingLoaded = true;
		}
	}

	private PendingRestoreInfo? ReadPendingFromDisk()
	{
		var document = _pendingStore.Read<PendingRestoreDocument>(MarkerPath(), false);

		return document is null
			? null
			: new PendingRestoreInfo(document.RestoreId, document.BackupId, document.StagedAt, document.Components);
	}

	private string MarkerPath()
	{
		return Path.Combine(_paths.RestoreStagingDirectory, PendingRestoreDocument.FileName);
	}

	private void ReportStatus(
		Guid operationId,
		BackupOperationStage stage,
		Guid? backupId,
		BackupError? error = null,
		string? errorMessage = null)
	{
		_progress.Report(new BackupOperationStatus(operationId,
			BackupOperationKind.Restore,
			stage,
			BackupTrigger.BeforeRestore,
			null,
			null,
			null,
			backupId,
			error,
			errorMessage,
			_time.GetUtcNow()));
	}

	private void ReportProgress(Guid operationId, Guid? backupId, double fraction, long processed, long total)
	{
		_progress.Report(new BackupOperationStatus(operationId,
			BackupOperationKind.Restore,
			BackupOperationStage.Validating,
			BackupTrigger.BeforeRestore,
			Math.Min(99, (int)Math.Floor(fraction * 100)),
			Math.Min(processed, total),
			total,
			backupId,
			null,
			null,
			_time.GetUtcNow()) { ProgressFraction = fraction });
	}

	private sealed class Progress : IProgress<long>
	{
		private readonly Action<long> _advanced;

		public Progress(Action<long> advanced)
		{
			_advanced = advanced;
		}

		public void Report(long value)
		{
			_advanced(value);
		}
	}

	private sealed record RestoreTarget(BackupContentEntry Entry, string Path);

	private Result<PreparedRestore, BackupError> FailForSpace(Guid operationId, Guid backupId)
	{
		return Fail(operationId, backupId, BackupError.InsufficientDiskSpace, null);
	}

	private Result<PreparedRestore, BackupError> Fail(
		Guid operationId,
		Guid? backupId,
		BackupError error,
		string? errorMessage)
	{
		ReportStatus(operationId, BackupOperationStage.Failed, backupId, error, errorMessage);
		return Result.Fail<PreparedRestore, BackupError>(error, errorMessage);
	}

	// The detail quotes archive content an attacker controls, so the user only gets the localized message.
	private Result<PreparedRestore, BackupError> Refuse(
		Guid operationId,
		Guid? backupId,
		BackupError error,
		string? detail)
	{
		_logger.Warning("Refused to restore backup {BackupId}: {Detail}", backupId, detail);

		return Fail(operationId, backupId, error, null);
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
}
