using System.IO.Compression;
using System.Text.Json;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Persistence;

namespace MacroDeckHost.Tests.UnitTests.Backups.Reference;

internal static class BackupContentIndexReader
{
	// Files, skipped files and the component groups with their tables. No backup lists more than this.
	private const int MaxListItems = 2 * BackupArchiveLimits.MaxInnerEntries + 1024;

	public static async Task<Result<BackupContentIndex, BackupError>> Read(
		ZipArchive payload,
		CancellationToken cancellationToken)
	{
		var entry = payload.GetEntry(ReferenceFormat.ContentIndexEntry);
		if (entry is null)
		{
			return Result.Fail<BackupContentIndex, BackupError>(BackupError.InvalidArchive,
				"The archive content index is missing.");
		}

		if (entry.Length > BackupArchiveLimits.MaxContentIndexBytes)
		{
			return Result.Fail<BackupContentIndex, BackupError>(BackupError.TooLarge,
				"The archive content index is too large.");
		}

		using var buffer = new MemoryStream();
		await using (var source = entry.Open())
		{
			if (!await CopyBounded(source, buffer, BackupArchiveLimits.MaxContentIndexBytes, cancellationToken))
			{
				return Result.Fail<BackupContentIndex, BackupError>(BackupError.TooLarge,
					"The archive content index is too large.");
			}
		}

		BackupContentIndex? index;
		try
		{
			var json = buffer.GetBuffer().AsSpan(0, (int)buffer.Length);
			if (ListsMoreThan(json, MaxListItems))
			{
				return Result.Fail<BackupContentIndex, BackupError>(BackupError.TooLarge,
					"The archive content index lists more than a backup can hold.");
			}

			index = JsonSerializer.Deserialize<BackupContentIndex>(json, PersistenceJsonOptions.RejectNulls);
		}
		catch (JsonException)
		{
			index = null;
		}

		if (index is null || !IsComplete(index))
		{
			return Result.Fail<BackupContentIndex, BackupError>(BackupError.InvalidArchive,
				"The archive content index could not be read.");
		}

		if (index.Entries.Count > BackupArchiveLimits.MaxInnerEntries)
		{
			return Result.Fail<BackupContentIndex, BackupError>(BackupError.TooLarge,
				"The archive content index lists more files than a backup can hold.");
		}

		return Result.Ok<BackupContentIndex, BackupError>(index);
	}

	// Counted on the raw text, because millions of empty objects fit into the size limit and each of them
	// would become an object in memory before anyone could look at the length of the list.
	private static bool ListsMoreThan(ReadOnlySpan<byte> json, int limit)
	{
		var reader = new Utf8JsonReader(json, new JsonReaderOptions { AllowTrailingCommas = true });
		var items = 0;
		var isMember = false;

		while (reader.Read())
		{
			if (reader.TokenType is JsonTokenType.EndObject or JsonTokenType.EndArray)
			{
				continue;
			}

			if (reader.TokenType != JsonTokenType.PropertyName && !isMember && ++items > limit)
			{
				return true;
			}

			isMember = reader.TokenType == JsonTokenType.PropertyName;
		}

		return false;
	}

	private static bool IsComplete(BackupContentIndex index)
	{
		return !index.Entries.Contains(null!)
			&& !index.Skipped.Contains(null!)
			&& !index.Components.Contains(null!)
			&& index.Components.DistinctBy(component => component.Id).Count() == index.Components.Count;
	}

	public static async Task<bool> CopyBounded(
		Stream source,
		Stream destination,
		long limit,
		CancellationToken cancellationToken)
	{
		var buffer = new byte[81_920];
		var total = 0L;

		while (true)
		{
			var read = await source.ReadAsync(buffer, cancellationToken);
			if (read == 0)
			{
				return true;
			}

			total += read;
			if (total > limit)
			{
				return false;
			}

			await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
		}
	}
}
