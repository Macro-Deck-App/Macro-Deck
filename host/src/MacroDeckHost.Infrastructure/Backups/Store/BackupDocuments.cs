using System.Text.Json;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Persistence;
using SecureSnapshot;
using SecureSnapshot.Archives;

namespace MacroDeckHost.Infrastructure.Backups.Store;

internal static class BackupDocuments
{
	private const string ComponentField = "component";
	private const string ComponentsField = "components";
	private const string ContentBytesField = "contentBytes";
	private const string SchemaVersionField = "schemaVersion";

	private static readonly JsonSerializerOptions _json = PersistenceJsonOptions.Default;

	private static readonly string[] _libraryFields =
		["formatVersion", "backupId", "createdAt", "recoveryKeyId", "encryption"];

	private static readonly Dictionary<BackupComponentGroup, Dictionary<string, JsonElement>> _componentProperties
		= BackupComponentGroups.AllIds.ToDictionary(id => id,
			id => new Dictionary<string, JsonElement> { [ComponentField] = Element(id) });

	public static BackupManifest ToLibrary(BackupArchiveManifest manifest)
	{
		var fields = Element(manifest)
			.EnumerateObject()
			.Where(field => !_libraryFields.Contains(field.Name))
			.ToDictionary(field => field.Name, field => field.Value);

		return new BackupManifest
		{
			BackupId = manifest.BackupId,
			CreatedAt = manifest.CreatedAt,
			Properties = fields
		};
	}

	public static async Task<BackupArchiveManifest?> ReadManifest(
		Stream container,
		CancellationToken cancellationToken)
	{
		return await BackupArchive.ReadManifestAsync(container, cancellationToken) is { } manifest
			? FromLibrary(manifest)
			: null;
	}

	public static BackupArchiveManifest? FromLibrary(BackupManifest manifest)
	{
		// A newer format may use null where this one does not. It is refused for its version instead.
		var isNewer = manifest.FormatVersion > BackupArchiveManifest.CurrentFormatVersion;
		try
		{
			var read = Element(manifest)
				.Deserialize<BackupArchiveManifest>(isNewer ? _json : PersistenceJsonOptions.RejectNulls);

			// An enum value written as a number is accepted whatever the number is.
			return read is not null
				&& (isNewer || Enum.IsDefined(read.Trigger) && read.Components.All(Enum.IsDefined))
					? read
					: null;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public static SnapshotSource DatabaseSource(
		string schemaVersion,
		Func<CancellationToken, ValueTask<Stream>> open)
	{
		return new SnapshotSource(BackupFileNames.DatabaseEntry, open)
		{
			IsRequired = true,
			Properties = new Dictionary<string, JsonElement> { [SchemaVersionField] = Element(schemaVersion) }
		};
	}

	public static SnapshotSource FileSource(
		string path,
		BackupComponentGroup component,
		Func<CancellationToken, ValueTask<Stream>> open,
		bool isRequired = false)
	{
		return new SnapshotSource(path, open)
		{
			IsRequired = isRequired,
			Properties = _componentProperties[component]
		};
	}

	public static void CompleteIndex(ContentIndex index)
	{
		index.Properties = new Dictionary<string, JsonElement>
		{
			[ComponentsField] = Element(index.Entries
				.Where(entry => entry.Path != BackupFileNames.DatabaseEntry)
				.GroupBy(ComponentOf)
				.Select(group => new BackupComponentEntry
				{
					Id = group.Key,
					EntryCount = group.Count(),
					ByteSize = group.Sum(entry => entry.Size),
					Tables = [.. BackupComponentGroups.Definition(group.Key).Tables]
				})
				.ToList())
		};
	}

	public static void SetContentBytes(BackupManifest manifest, long contentBytes)
	{
		manifest.Properties![ContentBytesField] = Element(contentBytes);
	}

	public static BackupContentIndex? FromLibrary(ContentIndex index)
	{
		try
		{
			var components = index.Properties?.TryGetValue(ComponentsField, out var element) == true
				? element.Deserialize<List<BackupComponentEntry>>(PersistenceJsonOptions.RejectNulls)
				: [];
			if (components is null
				|| components.Contains(null!)
				|| components.DistinctBy(component => component.Id).Count() != components.Count)
			{
				return null;
			}

			var result = new BackupContentIndex
			{
				Components = components,
				Skipped =
				[
					.. index.Skipped.Select(skipped => new BackupSkippedEntry
					{
						Path = skipped.Path,
						Reason = skipped.Reason
					})
				]
			};

			foreach (var entry in index.Entries)
			{
				if (entry.Path == BackupFileNames.DatabaseEntry)
				{
					result.Database = new BackupDatabaseInfo
					{
						Size = entry.Size,
						Sha256 = entry.Sha256,
						SchemaVersion = Property(entry, SchemaVersionField)?.Deserialize<string>(_json)
							?? string.Empty,
						ContentId = entry.ContentId,
						StoredLength = entry.StoredLength
					};
					continue;
				}

				result.Entries.Add(new BackupContentEntry
				{
					Path = entry.Path,
					Size = entry.Size,
					Sha256 = entry.Sha256,
					Component = ComponentOf(entry),
					ContentId = entry.ContentId,
					StoredLength = entry.StoredLength
				});
			}

			return result;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static BackupComponentGroup ComponentOf(ContentEntry entry)
	{
		return Property(entry, ComponentField)?.Deserialize<BackupComponentGroup>(_json) ?? default;
	}

	private static JsonElement? Property(ContentEntry entry, string name)
	{
		return entry.Properties?.TryGetValue(name, out var value) == true ? value : null;
	}

	private static JsonElement Element<T>(T value)
	{
		return JsonSerializer.SerializeToElement(value, _json);
	}
}
