using System.Text.Json;
using System.Text.Json.Serialization;
using MacroDeck.Sdk.Storage;
using MacroDeckHost.Integrations.FileSystem.Actions;
using MacroDeckHost.Integrations.FileSystem.Native;
using Serilog;

namespace MacroDeckHost.Integrations.FileSystem.State;

internal sealed class MonitoredFolderStore : IDisposable
{
	public const string IndexKey = "monitored-folders";
	public const int MaxFolders = 50;
	public const int MaxNameLength = 100;
	public const int MinIntervalMinutes = 1;
	public const int MaxIntervalMinutes = 1440;
	public const int DefaultIntervalMinutes = 5;

	private const int IndexVersion = 1;

	private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
	{
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
	};

	private readonly IIntegrationStorage _storage;
	private readonly ILogger _logger;
	private readonly SemaphoreSlim _gate = new(1, 1);

	private IReadOnlyList<MonitoredFolder> _folders = [];

	public MonitoredFolderStore(IIntegrationStorage storage, ILogger logger)
	{
		_storage = storage;
		_logger = logger;
	}

	public event Action<MonitoredFolderChange>? Changed;

	public bool IsReadOnly { get; private set; }

	public IReadOnlyList<MonitoredFolder> Folders => _folders;

	public void Dispose()
	{
		_gate.Dispose();
	}

	public MonitoredFolder? Find(Guid id)
	{
		return _folders.FirstOrDefault(folder => folder.Id == id);
	}

	public async Task LoadAsync(CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			var result = await _storage.ReadAsync(IndexKey, IsValidIndex, cancellationToken).ConfigureAwait(false);
			switch (result.Status)
			{
				case IntegrationStorageReadStatus.Found:
					_folders = [.. Deserialize(result.Content!).Folders!.Select(ToFolder)];
					IsReadOnly = false;
					break;
				case IntegrationStorageReadStatus.Missing:
					_folders = [];
					IsReadOnly = false;
					break;
				default:
					_logger.Warning("The monitored folder list could not be read; it stays read-only");
					_folders = [];
					IsReadOnly = true;
					break;
			}
		}
		finally
		{
			_gate.Release();
		}

		Raise(MonitoredFolderChangeKind.Loaded, null);
	}

	public async Task<MonitoredFolder> AddAsync(
		string name,
		string path,
		int intervalMinutes,
		CancellationToken cancellationToken = default)
	{
		var trimmed = ValidName(name);
		var resolved = ValidPath(path);
		ValidInterval(intervalMinutes);

		MonitoredFolder added;
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			EnsureWritable();
			if (_folders.Count >= MaxFolders)
			{
				throw new MonitoredFolderException(MonitoredFolderError.TooMany);
			}

			EnsureUniqueName(trimmed, null);
			var id = Guid.NewGuid();
			added = new MonitoredFolder
			{
				Id = id,
				Name = trimmed,
				Path = resolved,
				IntervalMinutes = intervalMinutes,
				Slug = FolderSlugs.Create(trimmed, id, _folders.Select(folder => folder.Slug))
			};
			await WriteIndexAsync([.. _folders, added], cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_gate.Release();
		}

		Raise(MonitoredFolderChangeKind.Added, added.Id);
		return added;
	}

	public async Task<MonitoredFolder> UpdateAsync(
		Guid id,
		string name,
		string path,
		int intervalMinutes,
		CancellationToken cancellationToken = default)
	{
		var trimmed = ValidName(name);
		var resolved = ValidPath(path);
		ValidInterval(intervalMinutes);

		MonitoredFolder updated;
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			EnsureWritable();
			var folder = Find(id) ?? throw new MonitoredFolderException(MonitoredFolderError.NotFound);
			EnsureUniqueName(trimmed, id);
			updated = folder with { Name = trimmed, Path = resolved, IntervalMinutes = intervalMinutes };
			await WriteIndexAsync([.. _folders.Select(entry => entry.Id == id ? updated : entry)], cancellationToken)
				.ConfigureAwait(false);
		}
		finally
		{
			_gate.Release();
		}

		Raise(MonitoredFolderChangeKind.Updated, id);
		return updated;
	}

	public async Task RemoveAsync(Guid id, CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			EnsureWritable();
			if (Find(id) is null)
			{
				throw new MonitoredFolderException(MonitoredFolderError.NotFound);
			}

			await WriteIndexAsync([.. _folders.Where(folder => folder.Id != id)], cancellationToken)
				.ConfigureAwait(false);
		}
		finally
		{
			_gate.Release();
		}

		Raise(MonitoredFolderChangeKind.Removed, id);
	}

	internal static bool IsValidIndex(string content)
	{
		try
		{
			var document = Deserialize(content);
			var ids = new HashSet<Guid>();
			var slugs = new HashSet<string>(StringComparer.Ordinal);
			return document.Folders!.Count <= MaxFolders
				&& document.Folders.All(entry => entry.Id != Guid.Empty
					&& ids.Add(entry.Id)
					&& !string.IsNullOrWhiteSpace(entry.Name)
					&& !string.IsNullOrWhiteSpace(entry.Path)
					&& entry.IntervalMinutes is >= MinIntervalMinutes and <= MaxIntervalMinutes
					&& FolderSlugs.IsValid(entry.Slug)
					&& slugs.Add(entry.Slug!));
		}
		catch (JsonException)
		{
			return false;
		}
	}

	private static IndexDocument Deserialize(string content)
	{
		return JsonSerializer.Deserialize<IndexDocument>(content, _json) is { Folders: not null } document
			? document
			: throw new JsonException("The monitored folder index has no folder list.");
	}

	private static string ValidName(string name)
	{
		var trimmed = name.Trim();
		if (trimmed.Length is 0 or > MaxNameLength || trimmed.Any(char.IsControl))
		{
			throw new MonitoredFolderException(MonitoredFolderError.InvalidName);
		}

		return trimmed;
	}

	private static string ValidPath(string path)
	{
		try
		{
			return FileSystemPaths.ResolveFolder(path);
		}
		catch (FileSystemActionException exception)
		{
			throw new MonitoredFolderException(MonitoredFolderError.InvalidPath, exception.Result.ErrorMessage);
		}
	}

	private static void ValidInterval(int minutes)
	{
		if (minutes is < MinIntervalMinutes or > MaxIntervalMinutes)
		{
			throw new MonitoredFolderException(MonitoredFolderError.InvalidInterval);
		}
	}

	private static MonitoredFolder ToFolder(IndexEntry entry)
	{
		return new MonitoredFolder
		{
			Id = entry.Id,
			Name = entry.Name!,
			Path = entry.Path!,
			IntervalMinutes = entry.IntervalMinutes,
			Slug = entry.Slug!
		};
	}

	private static IndexEntry ToEntry(MonitoredFolder folder)
	{
		return new IndexEntry
		{
			Id = folder.Id,
			Name = folder.Name,
			Path = folder.Path,
			IntervalMinutes = folder.IntervalMinutes,
			Slug = folder.Slug
		};
	}

	private void EnsureUniqueName(string name, Guid? except)
	{
		if (_folders.Any(folder => folder.Id != except
			&& string.Equals(folder.Name, name, StringComparison.OrdinalIgnoreCase)))
		{
			throw new MonitoredFolderException(MonitoredFolderError.DuplicateName);
		}
	}

	private void EnsureWritable()
	{
		if (IsReadOnly)
		{
			throw new MonitoredFolderException(MonitoredFolderError.ReadOnly);
		}
	}

	private async Task WriteIndexAsync(IReadOnlyList<MonitoredFolder> folders, CancellationToken cancellationToken)
	{
		var document = new IndexDocument { Version = IndexVersion, Folders = [.. folders.Select(ToEntry)] };
		await _storage.WriteAsync(IndexKey, JsonSerializer.Serialize(document, _json), cancellationToken)
			.ConfigureAwait(false);
		_folders = folders;
	}

	private void Raise(MonitoredFolderChangeKind kind, Guid? id)
	{
		try
		{
			Changed?.Invoke(new MonitoredFolderChange(kind, id));
		}
		catch (Exception exception)
		{
			_logger.Warning(exception, "A monitored folder listener failed");
		}
	}

	private sealed record IndexDocument
	{
		public int Version { get; init; }

		public List<IndexEntry>? Folders { get; init; }
	}

	private sealed record IndexEntry
	{
		public Guid Id { get; init; }

		public string? Name { get; init; }

		public string? Path { get; init; }

		public int IntervalMinutes { get; init; }

		public string? Slug { get; init; }
	}
}
