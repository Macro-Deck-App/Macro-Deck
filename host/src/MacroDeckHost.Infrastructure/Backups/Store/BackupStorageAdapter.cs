using System.Runtime.CompilerServices;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Backups.Storage;
using MacroDeckHost.Domain.Enums;
using SecureSnapshot.Storage;

namespace MacroDeckHost.Infrastructure.Backups.Store;

internal sealed class BackupStorageAdapter : IStorageProvider
{
	private readonly IBackupStorageProvider _provider;

	public BackupStorageAdapter(IBackupStorageProvider provider)
	{
		_provider = provider;
	}

	public string? OnlyStore { get; init; }

	public Action<string>? ContentWritten { get; init; }

	public Action<string>? ContentOpened { get; init; }

	public Action<BackupStoreException>? DeleteFailed { get; init; }

	public async IAsyncEnumerable<StorageObject> ListAsync(
		string prefix,
		[EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		await foreach (var stored in _provider.List(prefix, cancellationToken))
		{
			yield return ToLibrary(stored);
		}
	}

	public async IAsyncEnumerable<string> ListPrefixesAsync(
		string prefix,
		[EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		await foreach (var found in _provider.ListPrefixes(prefix, cancellationToken))
		{
			if (OnlyStore is null || found == OnlyStore)
			{
				yield return found;
			}
		}
	}

	public async Task<Stream?> OpenReadAsync(string storageId, CancellationToken cancellationToken = default)
	{
		if (ContentIdOf(storageId) is { } contentId)
		{
			ContentOpened?.Invoke(contentId);
		}

		var opened = await _provider.OpenRead(storageId, cancellationToken);
		if (opened.Success)
		{
			return opened.Data!;
		}

		return opened.Error == BackupError.NotFound
			? null
			: throw Failure(opened.Error, opened.ErrorMessage);
	}

	public async Task<StorageObject> WriteAsync(
		StorageWriteRequest request,
		CancellationToken cancellationToken = default)
	{
		var written = await _provider.Write(new BackupStorageWriteRequest(request.StorageId,
				request.ExpectedLength,
				request.WriteContent,
				request.StagedFilePath),
			cancellationToken);
		if (!written.Success)
		{
			throw Failure(written.Error, written.ErrorMessage);
		}

		if (ContentIdOf(request.StorageId) is { } contentId)
		{
			ContentWritten?.Invoke(contentId);
		}

		return ToLibrary(written.Data!);
	}

	public async Task DeleteAsync(string storageId, CancellationToken cancellationToken = default)
	{
		var deleted = await _provider.Delete(storageId, cancellationToken);
		if (deleted.Success || deleted.Error == BackupError.NotFound)
		{
			return;
		}

		var failure = Failure(deleted.Error, deleted.ErrorMessage);
		if (DeleteFailed is null)
		{
			throw failure;
		}

		DeleteFailed(failure);
	}

	private static string? ContentIdOf(string storageId)
	{
		var name = storageId.LastIndexOf('/') + 1;

		return storageId.AsSpan(0, name).EndsWith("/" + BackupFileNames.StoreObjectsFolder, StringComparison.Ordinal)
			? storageId[name..]
			: null;
	}

	private static StorageObject ToLibrary(BackupStorageObject stored)
	{
		return new StorageObject(stored.StorageId, stored.SizeBytes, stored.CreatedAt);
	}

	private static BackupStoreException Failure(BackupError? error, string? message)
	{
		return new BackupStoreException(error ?? BackupError.StorageFailure, message ?? "The backup storage failed.");
	}
}
