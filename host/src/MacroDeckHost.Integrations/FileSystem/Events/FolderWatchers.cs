using MacroDeck.Sdk.Events;
using MacroDeckHost.Integrations.FileSystem.Native;
using MacroDeckHost.Integrations.FileSystem.State;
using Serilog;

namespace MacroDeckHost.Integrations.FileSystem.Events;

internal sealed record WatchProblem(string Folder, WatchState State);

internal sealed class FolderWatchers : IDisposable
{
	private readonly OwnChanges _own;
	private readonly TimeProvider _time;
	private readonly ILogger _logger;
	private readonly FileSystemActivity _activity;
	private readonly Action _eventRecorded;
	private readonly Lock _lock = new();
	private readonly Dictionary<string, FolderWatch> _watches;

	private IEventPublisher? _events;

	public FolderWatchers(
		OwnChanges own,
		TimeProvider time,
		ILogger logger,
		FileSystemActivity activity,
		Action eventRecorded)
	{
		_own = own;
		_time = time;
		_logger = logger;
		_activity = activity;
		_eventRecorded = eventRecorded;
		_watches = new Dictionary<string, FolderWatch>(StringComparer.FromComparison(FileSystemPaths.Comparison));
	}

	public IReadOnlyList<WatchProblem> Problems
	{
		get
		{
			lock (_lock)
			{
				return
				[
					.. _watches.Values.Where(watch => watch.State != WatchState.Watching)
						.Select(watch => new WatchProblem(watch.Path, watch.State))
				];
			}
		}
	}

	internal IReadOnlyList<FolderWatch> Watches
	{
		get
		{
			lock (_lock)
			{
				return [.. _watches.Values];
			}
		}
	}

	public void Attach(IEventPublisher events)
	{
		Detach();
		_events = events;
		events.BindingsChanged += Refresh;
		Refresh();
	}

	public void Detach()
	{
		if (_events is { } events)
		{
			events.BindingsChanged -= Refresh;
		}

		_events = null;
		Apply([]);
	}

	public void Dispose()
	{
		Detach();
	}

	public void Refresh()
	{
		Apply(_events is { } events ? WatchSubscription.From(events.GetBindings()) : []);
	}

	private void Apply(IReadOnlyList<WatchSubscription> subscriptions)
	{
		var wanted = new Dictionary<string, (string Path, bool Recursive, List<WatchSubscription> Subscriptions)>(
			StringComparer.FromComparison(FileSystemPaths.Comparison));
		foreach (var subscription in subscriptions)
		{
			if (FileSystemPaths.TryResolveFolder(subscription.Folder) is not { } path)
			{
				continue;
			}

			var key = Key(path, subscription.Recursive);
			if (!wanted.TryGetValue(key, out var entry))
			{
				entry = (path, subscription.Recursive, []);
				wanted[key] = entry;
			}

			entry.Subscriptions.Add(subscription);
		}

		var removed = new List<FolderWatch>();
		var added = new List<FolderWatch>();
		lock (_lock)
		{
			foreach (var key in _watches.Keys.Where(key => !wanted.ContainsKey(key)).ToList())
			{
				removed.Add(_watches[key]);
				_watches.Remove(key);
			}

			foreach (var (key, entry) in wanted)
			{
				if (!_watches.TryGetValue(key, out var watch))
				{
					watch = new FolderWatch(entry.Path,
						entry.Recursive,
						_own,
						_time,
						_logger,
						Publish,
						PublishOverflow);
					_watches[key] = watch;
					added.Add(watch);
				}

				watch.Subscriptions = entry.Subscriptions;
			}
		}

		foreach (var watch in removed)
		{
			watch.Dispose();
		}

		foreach (var watch in added)
		{
			watch.Start();
		}
	}

	private void Publish(FolderWatch watch, IReadOnlyList<FileChange> changes)
	{
		if (_events is not { } events)
		{
			return;
		}

		var matches = watch.Subscriptions.Select(subscription => (Subscription: subscription,
				Changes: changes.Where(change => Matches(subscription.Names, change)).ToList()))
			.ToList();
		var bound = BoundEvents(events, watch);
		if (changes.LastOrDefault(change => matches.Any(match => match.Changes.Contains(change)
				&& (bound.Contains((match.Subscription, EventId(change.Kind)))
					|| bound.Contains((match.Subscription, FileSystemEventIds.FolderChanged))))) is { } last)
		{
			Record(EventKind(last.Kind), last.Path, last.Kind == ChangeKind.Renamed ? last.OldPath : null);
		}

		foreach (var (subscription, matched) in matches)
		{
			foreach (var change in matched)
			{
				events.Publish(EventId(change.Kind), Payload(subscription, change));
			}

			if (matched.Count > 0)
			{
				events.Publish(FileSystemEventIds.FolderChanged,
					new Dictionary<string, object?>(Echo(subscription), StringComparer.Ordinal)
					{
						[FileSystemEventPayload.ChangeCount] = matched.Count
					});
			}
		}
	}

	private void PublishOverflow(FolderWatch watch)
	{
		if (_events is not { } events)
		{
			return;
		}

		var bound = BoundEvents(events, watch);
		if (watch.Subscriptions.Any(subscription => bound.Contains((subscription, FileSystemEventIds.FolderChanged))))
		{
			Record(EventKinds.FolderChanged, watch.Path, null);
		}

		foreach (var subscription in watch.Subscriptions)
		{
			events.Publish(FileSystemEventIds.FolderChanged,
				new Dictionary<string, object?>(Echo(subscription), StringComparer.Ordinal)
				{
					[FileSystemEventPayload.ChangeCount] = 0
				});
		}
	}

	private static bool Matches(NameFilter filter, FileChange change)
	{
		return filter.Matches(Path.GetFileName(change.Path))
			|| change.OldPath is { } old && filter.Matches(Path.GetFileName(old));
	}

	private static HashSet<(WatchSubscription, string)> BoundEvents(IEventPublisher events, FolderWatch watch)
	{
		var bound = new HashSet<(WatchSubscription, string)>();
		foreach (var binding in events.GetBindings())
		{
			if (WatchSubscription.FromBinding(binding) is { } subscription
				&& watch.Subscriptions.Contains(subscription))
			{
				bound.Add((subscription, binding.EventId));
			}
		}

		return bound;
	}

	// Recorded before the events are published, so an automation triggered by one already reads it.
	private void Record(string kind, string path, string? oldPath)
	{
		_activity.RecordEvent(kind, path, oldPath);
		try
		{
			_eventRecorded();
		}
		catch (Exception exception)
		{
			_logger.Debug(exception, "The last file system event could not be published");
		}
	}

	private static string EventKind(ChangeKind kind)
	{
		return kind switch
		{
			ChangeKind.Created => EventKinds.Created,
			ChangeKind.Modified => EventKinds.Modified,
			ChangeKind.Deleted => EventKinds.Deleted,
			_ => EventKinds.Renamed
		};
	}

	private static Dictionary<string, object?> Payload(WatchSubscription subscription, FileChange change)
	{
		var payload = Echo(subscription);
		payload[FileSystemEventPayload.Path] = change.Path;
		payload[FileSystemEventPayload.Name] = Path.GetFileName(change.Path);
		if (change.Kind != ChangeKind.Deleted && change.Kind != ChangeKind.Modified)
		{
			payload[FileSystemEventPayload.IsFolder] = change.IsFolder ?? false;
		}

		if (change is { Kind: ChangeKind.Renamed, OldPath: { } oldPath })
		{
			payload[FileSystemEventPayload.OldPath] = oldPath;
			payload[FileSystemEventPayload.OldName] = Path.GetFileName(oldPath);
		}

		return payload;
	}

	private static Dictionary<string, object?> Echo(WatchSubscription subscription)
	{
		return new Dictionary<string, object?>(StringComparer.Ordinal)
		{
			[FileSystemEventPayload.Folder] = subscription.Folder,
			[FileSystemEventPayload.Filter] = subscription.Filter,
			[FileSystemEventPayload.Recursive] = subscription.Recursive
		};
	}

	private static string EventId(ChangeKind kind)
	{
		return kind switch
		{
			ChangeKind.Created => FileSystemEventIds.FileCreated,
			ChangeKind.Modified => FileSystemEventIds.FileModified,
			ChangeKind.Deleted => FileSystemEventIds.FileDeleted,
			_ => FileSystemEventIds.FileRenamed
		};
	}

	private static string Key(string path, bool recursive)
	{
		return (recursive ? "r|" : "n|") + FileSystemPaths.Normalize(path);
	}
}
