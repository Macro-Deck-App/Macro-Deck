using System.Runtime.CompilerServices;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Backups.Storage;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Enums;

namespace MacroDeckHost.Infrastructure.Backups.Storage;

public sealed class LocalBackupStorageProvider : IBackupStorageProvider
{
	public const string Id = "local";

	private readonly IMacroDeckPaths _paths;

	public LocalBackupStorageProvider(IMacroDeckPaths paths)
	{
		_paths = paths;
	}

	public string ProviderId => Id;

	public string DisplayName => "This computer";

	public BackupStorageCapabilities Capabilities => new(false, true, null);

	public ValueTask<BackupStorageAvailability> GetAvailability(CancellationToken cancellationToken = default)
	{
		try
		{
			Directory.CreateDirectory(_paths.BackupsDirectory);

			return ValueTask.FromResult(new BackupStorageAvailability(true, null));
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			return ValueTask.FromResult(new BackupStorageAvailability(false, e.Message));
		}
	}

	public async IAsyncEnumerable<BackupStorageObject> List(
		string prefix,
		[EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		Directory.CreateDirectory(_paths.BackupsDirectory);

		var directory = ResolveFolder(prefix);
		if (directory is null || !Directory.Exists(directory))
		{
			yield break;
		}

		// Only the final extension is listed in the root. An interrupted archive write leaves a .part
		// file behind, which is therefore never mistaken for a usable backup.
		var pattern = prefix.Length == 0 ? "*" + BackupFileNames.Extension : "*";
		foreach (var path in Directory.EnumerateFiles(directory, pattern))
		{
			cancellationToken.ThrowIfCancellationRequested();

			var info = new FileInfo(path);
			yield return new BackupStorageObject(Id,
				prefix + info.Name,
				info.Name,
				info.Length,
				new DateTimeOffset(info.CreationTimeUtc, TimeSpan.Zero));

			await Task.Yield();
		}
	}

	public async IAsyncEnumerable<string> ListPrefixes(
		string prefix,
		[EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		var directory = ResolveFolder(prefix);
		if (directory is null || !Directory.Exists(directory))
		{
			yield break;
		}

		foreach (var path in Directory.EnumerateDirectories(directory))
		{
			cancellationToken.ThrowIfCancellationRequested();

			yield return prefix + Path.GetFileName(path) + "/";

			await Task.Yield();
		}
	}

	public Task<Result<Stream, BackupError>> OpenRead(string storageId, CancellationToken cancellationToken = default)
	{
		if (!TryResolve(storageId, out var path) || !File.Exists(path))
		{
			return Task.FromResult(Result.Fail<Stream, BackupError>(BackupError.NotFound,
				"The backup is not available."));
		}

		Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

		return Task.FromResult(Result.Ok<Stream, BackupError>(stream));
	}

	public async Task<Result<BackupStorageObject, BackupError>> Write(
		BackupStorageWriteRequest request,
		CancellationToken cancellationToken = default)
	{
		if (!TryResolve(request.StorageId, out var finalPath))
		{
			return Result.Fail<BackupStorageObject, BackupError>(BackupError.ValidationError,
				"The storage id is not valid.");
		}

		var incompletePath = IncompletePath(request.StorageId, finalPath);

		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);

			if (CanAdoptStagedFile(request, finalPath))
			{
				File.Move(request.StagedFilePath!, finalPath, true);
			}
			else
			{
				Directory.CreateDirectory(Path.GetDirectoryName(incompletePath)!);
				await using (var destination = new FileStream(incompletePath,
					FileMode.Create,
					FileAccess.Write,
					FileShare.None))
				{
					await request.WriteContent(destination, cancellationToken);
					await destination.FlushAsync(cancellationToken);
					destination.Flush(true);
				}

				File.Move(incompletePath, finalPath, true);
			}

			var info = new FileInfo(finalPath);
			request.Progress?.Report(new BackupTransferProgress(info.Length, info.Length));

			return Result.Ok<BackupStorageObject, BackupError>(new BackupStorageObject(Id,
				request.StorageId,
				info.Name,
				info.Length,
				new DateTimeOffset(info.CreationTimeUtc, TimeSpan.Zero)));
		}
		catch (OperationCanceledException)
		{
			TryDelete(incompletePath);
			throw;
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			TryDelete(incompletePath);

			return Result.Fail<BackupStorageObject, BackupError>(BackupError.StorageFailure, e.Message);
		}
	}

	public Task<Result<BackupError>> Delete(string storageId, CancellationToken cancellationToken = default)
	{
		if (!TryResolve(storageId, out var path))
		{
			return Task.FromResult(Result.Fail(BackupError.NotFound, "The backup is not available."));
		}

		try
		{
			File.Delete(path);
			RemoveEmptyFolders(Path.GetDirectoryName(path)!);

			return Task.FromResult(Result.Ok<BackupError>());
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			return Task.FromResult(Result.Fail(BackupError.StorageFailure, e.Message));
		}
	}

	// An archive in the root keeps its .part beside it, which the startup sweep removes. An object of the
	// store is completed in the staging folder instead, so nothing partial is ever listed inside a store.
	private string IncompletePath(string storageId, string finalPath)
	{
		return storageId.Contains('/')
			? Path.Combine(_paths.BackupsDirectory, BackupService.StagingDirectoryName, Guid.NewGuid().ToString("N"))
			: finalPath + ".part";
	}

	private void RemoveEmptyFolders(string directory)
	{
		var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_paths.BackupsDirectory));

		while (directory.Length > root.Length
			&& Directory.Exists(directory)
			&& !Directory.EnumerateFileSystemEntries(directory).Any())
		{
			Directory.Delete(directory);
			directory = Path.GetDirectoryName(directory)!;
		}
	}

	private static bool CanAdoptStagedFile(BackupStorageWriteRequest request, string finalPath)
	{
		return request.StagedFilePath is not null
			&& File.Exists(request.StagedFilePath)
			&& string.Equals(Path.GetPathRoot(Path.GetFullPath(request.StagedFilePath)),
				Path.GetPathRoot(Path.GetFullPath(finalPath)),
				StringComparison.OrdinalIgnoreCase);
	}

	private string? ResolveFolder(string prefix)
	{
		if (prefix.Length == 0)
		{
			return _paths.BackupsDirectory;
		}

		return prefix.EndsWith('/') && BackupArchiveLimits.IsSafeEntryPath(prefix[..^1])
			? BackupArchiveLimits.ResolveInside(_paths.BackupsDirectory, prefix[..^1])
			: null;
	}

	private bool TryResolve(string storageId, out string path)
	{
		path = string.Empty;

		if (!BackupArchiveLimits.IsSafeEntryPath(storageId)
			|| !storageId.Contains('/')
			&& !storageId.EndsWith(BackupFileNames.Extension, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}

		var resolved = BackupArchiveLimits.ResolveInside(_paths.BackupsDirectory, storageId);
		if (resolved is null)
		{
			return false;
		}

		path = resolved;

		return true;
	}

	private static void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
		}
	}
}
