namespace MacroDeckHost.Integrations.FileSystem.Events;

internal enum ChangeKind
{
	Created,
	Modified,
	Deleted,
	Renamed
}

internal sealed record FileChange(ChangeKind Kind, string Path, string? OldPath, bool? IsFolder);

internal sealed class ChangeCoalescer
{
	private readonly List<string> _order = [];
	private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
	private readonly HashSet<string> _createdButGone = new(StringComparer.Ordinal);

	public bool HasPending => _entries.Count > 0;

	public void Created(string path, bool isFolder)
	{
		var entry = Touch(path, false);
		if (!entry.Vacated)
		{
			entry.ExistedBefore = false;
		}

		entry.Exists = true;
		entry.Origin = null;
		entry.IsFolder = isFolder;
	}

	public void Modified(string path, bool isFolder)
	{
		if (isFolder)
		{
			return;
		}

		var entry = Touch(path, true);
		if (!entry.Exists)
		{
			entry.Exists = true;
			entry.Origin = null;
		}

		entry.IsFolder = false;
	}

	public void Deleted(string path)
	{
		var entry = Touch(path, true);
		entry.Exists = false;
		entry.Origin = null;
		entry.Vacated = true;
	}

	public void CreatedButGone(string path)
	{
		_createdButGone.Add(path);
	}

	public void Renamed(string oldPath, string path, bool isFolder, bool bornJustNow = false)
	{
		var isNew = bornJustNow && !_entries.ContainsKey(oldPath) && _createdButGone.Contains(oldPath);
		var source = Touch(oldPath, !isNew);
		if (isNew)
		{
			source.Exists = true;
		}

		var origin = source.Exists ? source.Origin : oldPath;
		source.Exists = false;
		source.Origin = null;
		source.Vacated = true;

		var target = Touch(path, false);
		target.Exists = true;
		target.Origin = origin;
		target.IsFolder = isFolder;
	}

	public IReadOnlyList<FileChange> Drain()
	{
		var changes = new List<FileChange>();
		var movedAway = new HashSet<string>(StringComparer.Ordinal);
		foreach (var path in _order)
		{
			var entry = _entries[path];
			if (!entry.Exists)
			{
				if (entry.ExistedBefore)
				{
					changes.Add(new FileChange(ChangeKind.Deleted, path, null, null));
				}
			}
			else if (entry.ExistedBefore)
			{
				changes.Add(new FileChange(ChangeKind.Modified, path, null, entry.IsFolder));
			}
			else if (entry.Origin is { } origin)
			{
				movedAway.Add(origin);
				changes.Add(new FileChange(ChangeKind.Renamed, path, origin, entry.IsFolder));
			}
			else
			{
				changes.Add(new FileChange(ChangeKind.Created, path, null, entry.IsFolder));
			}
		}

		_order.Clear();
		_entries.Clear();
		_createdButGone.Clear();
		return [.. changes.Where(change => change.Kind != ChangeKind.Deleted || !movedAway.Contains(change.Path))];
	}

	private Entry Touch(string path, bool existedBefore)
	{
		if (!_entries.TryGetValue(path, out var entry))
		{
			entry = new Entry
			{
				ExistedBefore = existedBefore,
				Exists = existedBefore,
				Origin = existedBefore ? path : null
			};
			_entries[path] = entry;
			_order.Add(path);
		}

		return entry;
	}

	private sealed class Entry
	{
		public bool ExistedBefore { get; set; }

		public bool Exists { get; set; }

		public string? Origin { get; set; }

		public bool? IsFolder { get; set; }

		public bool Vacated { get; set; }
	}
}
