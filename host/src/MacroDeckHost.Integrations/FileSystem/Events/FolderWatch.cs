using MacroDeckHost.Integrations.FileSystem.Native;
using Serilog;

namespace MacroDeckHost.Integrations.FileSystem.Events;

internal enum WatchState
{
	Watching,
	Missing,
	Failed
}

internal sealed class FolderWatch : IDisposable
{
	public static readonly TimeSpan QuietWindow = TimeSpan.FromMilliseconds(500);
	public static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(2);
	public static readonly TimeSpan FirstRetry = TimeSpan.FromSeconds(30);
	public static readonly TimeSpan MaxRetry = TimeSpan.FromMinutes(5);
	public static readonly TimeSpan MissingPoll = TimeSpan.FromSeconds(2);

	private static readonly TimeSpan _bornBeforeWrite = TimeSpan.FromSeconds(2);
	private static readonly TimeSpan _justBorn = TimeSpan.FromSeconds(2);
	private static readonly TimeSpan _recentWrite = TimeSpan.FromSeconds(10);

	private readonly OwnChanges _own;
	private readonly TimeProvider _time;
	private readonly ILogger _logger;
	private readonly Action<FolderWatch, IReadOnlyList<FileChange>> _flushed;
	private readonly Action<FolderWatch> _overflowed;
	private readonly Lock _lock = new();
	private readonly ChangeCoalescer _coalescer = new();
	private readonly ITimer _flushTimer;
	private readonly ITimer _retryTimer;

	private FileSystemWatcher? _watcher;
	private string _canonicalPath;
	private DateTimeOffset? _firstPending;
	private TimeSpan _backoff = FirstRetry;
	private bool _disposed;

	public FolderWatch(
		string path,
		bool recursive,
		OwnChanges own,
		TimeProvider time,
		ILogger logger,
		Action<FolderWatch, IReadOnlyList<FileChange>> flushed,
		Action<FolderWatch> overflowed)
	{
		Path = path;
		_canonicalPath = path;
		Recursive = recursive;
		_own = own;
		_time = time;
		_logger = logger;
		_flushed = flushed;
		_overflowed = overflowed;
		_flushTimer = time.CreateTimer(_ => Flush(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
		_retryTimer = time.CreateTimer(_ => Start(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
	}

	public string Path { get; }

	public bool Recursive { get; }

	public WatchState State { get; private set; } = WatchState.Missing;

	public IReadOnlyList<WatchSubscription> Subscriptions { get; set; } = [];

	public void Start()
	{
		lock (_lock)
		{
			if (_disposed || _watcher is not null)
			{
				return;
			}

			if (!Directory.Exists(Path))
			{
				State = WatchState.Missing;
				_retryTimer.Change(MissingPoll, Timeout.InfiniteTimeSpan);
			}
			else
			{
				TryCreateWatcher();
			}
		}
	}

	public void Dispose()
	{
		FileSystemWatcher? watcher;
		lock (_lock)
		{
			_disposed = true;
			watcher = TakeWatcher();
		}

		watcher?.Dispose();
		_flushTimer.Dispose();
		_retryTimer.Dispose();
	}

	private void TryCreateWatcher()
	{
		_canonicalPath = PathIdentity.Canonical(Path);
		var watcher = new FileSystemWatcher(Path)
		{
			IncludeSubdirectories = Recursive,
			NotifyFilter = NotifyFilters.FileName
				| NotifyFilters.DirectoryName
				| NotifyFilters.LastWrite
				| NotifyFilters.Size,
			InternalBufferSize = 64 * 1024
		};
		watcher.Created += (_, change) =>
		{
			if (IsStaleReport(change.FullPath))
			{
				Record(change.FullPath, coalescer => coalescer.CreatedButGone(change.FullPath));
				return;
			}

			if (IsWriteReportedAsCreation(change.FullPath))
			{
				Record(change.FullPath, coalescer => coalescer.Modified(change.FullPath, false));
				return;
			}

			Record(change.FullPath,
				coalescer => coalescer.Created(change.FullPath, Directory.Exists(change.FullPath)));
		};
		watcher.Changed += (_, change) =>
		{
			if (!IsStaleReport(change.FullPath))
			{
				Record(change.FullPath,
					coalescer => coalescer.Modified(change.FullPath, Directory.Exists(change.FullPath)));
			}
		};
		watcher.Deleted += (_, change) => Record(change.FullPath, coalescer => coalescer.Deleted(change.FullPath));
		watcher.Renamed += (_, change) =>
		{
			if (IsOwn(change.OldFullPath))
			{
				return;
			}

			var isFolder = Directory.Exists(change.FullPath);
			var bornJustNow = IsBornJustNow(change.FullPath, isFolder);
			Record(change.FullPath,
				coalescer => coalescer.Renamed(change.OldFullPath, change.FullPath, isFolder, bornJustNow));
		};
		watcher.Error += (_, error) => OnError(error.GetException());

		try
		{
			watcher.EnableRaisingEvents = true;
		}
		catch (Exception exception) when (exception is IOException
			or UnauthorizedAccessException
			or ArgumentException
			or PlatformNotSupportedException)
		{
			watcher.Dispose();
			_logger.Warning("Watching {Folder} failed with {ExceptionType}: {Message}",
				Path,
				exception.GetType().Name,
				exception.Message);
			State = WatchState.Failed;
			ScheduleRetry();
			return;
		}

		_watcher = watcher;
		_backoff = FirstRetry;
		State = WatchState.Watching;
	}

	private bool IsOwn(string path)
	{
		var relative = global::System.IO.Path.GetRelativePath(Path, path);
		var canonical = relative == "." ? _canonicalPath : global::System.IO.Path.Join(_canonicalPath, relative);
		return _own.IsOwn(path, canonical);
	}

	private void Record(string path, Action<ChangeCoalescer> change)
	{
		if (IsOwn(path))
		{
			return;
		}

		lock (_lock)
		{
			if (_disposed)
			{
				return;
			}

			change(_coalescer);
			var now = _time.GetUtcNow();
			_firstPending ??= now;
			var due = _firstPending.Value + MaxDelay - now;
			_flushTimer.Change(due < QuietWindow ? due : QuietWindow, Timeout.InfiniteTimeSpan);
		}
	}

	private static bool IsStaleReport(string path)
	{
		// macOS also reports a deleted or renamed-away path as created and changed. Only the delete or rename is real,
		// unless the renamed file was born just now: then it is a new file saved under a temporary name.
		return OperatingSystem.IsMacOS() && !File.Exists(path) && !Directory.Exists(path);
	}

	private bool IsBornJustNow(string path, bool isFolder)
	{
		var born = isFolder ? Directory.GetCreationTimeUtc(path) : File.GetCreationTimeUtc(path);
		return born >= _time.GetUtcNow().UtcDateTime - _justBorn;
	}

	private bool IsWriteReportedAsCreation(string path)
	{
		// FSEvents keeps the created flag on a path, so macOS reports a write to an old file as a creation too.
		// Such a file was born well before its latest write; a new or moved-in file was not.
		if (!OperatingSystem.IsMacOS())
		{
			return false;
		}

		var file = new FileInfo(path);
		if (!file.Exists)
		{
			return false;
		}

		var written = file.LastWriteTimeUtc;
		return file.CreationTimeUtc < written - _bornBeforeWrite
			&& written >= _time.GetUtcNow().UtcDateTime - _recentWrite;
	}

	private void Flush()
	{
		IReadOnlyList<FileChange> changes;
		lock (_lock)
		{
			_firstPending = null;
			if (_disposed || !_coalescer.HasPending)
			{
				return;
			}

			changes = _coalescer.Drain();
		}

		if (changes.Count > 0)
		{
			_flushed(this, changes);
		}
	}

	private void OnError(Exception exception)
	{
		if (exception is InternalBufferOverflowException)
		{
			_logger.Information("Too many changes in {Folder} at once; some were missed", Path);
			_overflowed(this);
			return;
		}

		_logger.Warning("Watching {Folder} stopped with {ExceptionType}: {Message}",
			Path,
			exception.GetType().Name,
			exception.Message);
		FileSystemWatcher? watcher;
		lock (_lock)
		{
			watcher = TakeWatcher();
			if (!_disposed)
			{
				State = WatchState.Failed;
				ScheduleRetry();
			}
		}

		watcher?.Dispose();
	}

	private void ScheduleRetry()
	{
		_retryTimer.Change(_backoff, Timeout.InfiniteTimeSpan);
		var doubled = _backoff * 2;
		_backoff = doubled < MaxRetry ? doubled : MaxRetry;
	}

	private FileSystemWatcher? TakeWatcher()
	{
		var watcher = _watcher;
		_watcher = null;
		return watcher;
	}
}
