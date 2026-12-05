using MacroDeckHost.Integrations.FileSystem.Native;
using Serilog;

namespace MacroDeckHost.Integrations.FileSystem.State;

internal sealed record FolderMeasurement(string Path, FolderSize Size, DateTimeOffset MeasuredAt);

internal sealed class FolderSizeMonitor : IDisposable
{
	private readonly TimeProvider _time;
	private readonly ILogger _logger;
	private readonly Func<string, CancellationToken, FolderSize> _measure;
	private readonly Lock _lock = new();
	private readonly Dictionary<Guid, Entry> _entries = [];

	private ITimer? _timer;
	private CancellationTokenSource? _stop;
	private bool _running;
	private bool _again;

	public FolderSizeMonitor(TimeProvider time, ILogger logger)
		: this(time, logger, FolderMeasurer.Measure)
	{
	}

	internal FolderSizeMonitor(TimeProvider time, ILogger logger, Func<string, CancellationToken, FolderSize> measure)
	{
		_time = time;
		_logger = logger;
		_measure = measure;
	}

	public event Action<Guid>? Measured;

	public void Start(IReadOnlyList<MonitoredFolder> folders)
	{
		lock (_lock)
		{
			if (_stop is not null)
			{
				return;
			}

			_stop = new CancellationTokenSource();
			_timer = _time.CreateTimer(_ => Pump(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
		}

		Update(folders);
	}

	public void Update(IReadOnlyList<MonitoredFolder> folders)
	{
		lock (_lock)
		{
			var now = _time.GetUtcNow();
			var kept = new Dictionary<Guid, Entry>();
			foreach (var folder in folders)
			{
				if (_entries.TryGetValue(folder.Id, out var entry) && entry.Folder.Path == folder.Path)
				{
					var interval = TimeSpan.FromMinutes(folder.IntervalMinutes);
					entry.Due = entry.Last is { } last ? last.MeasuredAt + interval : entry.Due;
					entry.Folder = folder;
					kept[folder.Id] = entry;
				}
				else
				{
					kept[folder.Id] = new Entry(folder, now);
				}
			}

			_entries.Clear();
			foreach (var (id, entry) in kept)
			{
				_entries[id] = entry;
			}
		}

		Pump();
	}

	public FolderMeasurement? Find(Guid id)
	{
		lock (_lock)
		{
			return _entries.TryGetValue(id, out var entry) ? entry.Last : null;
		}
	}

	public void Stop()
	{
		ITimer? timer;
		CancellationTokenSource? stop;
		lock (_lock)
		{
			timer = _timer;
			stop = _stop;
			_timer = null;
			_stop = null;
			_entries.Clear();
		}

		// A measurement may still hold the token, so the source is cancelled but not disposed.
		stop?.Cancel();
		timer?.Dispose();
	}

	public void Dispose()
	{
		Stop();
	}

	private void Pump()
	{
		CancellationToken token;
		lock (_lock)
		{
			if (_stop is null)
			{
				return;
			}

			if (_running)
			{
				_again = true;
				return;
			}

			_running = true;
			token = _stop.Token;
		}

		_ = Task.Run(() => Run(token), CancellationToken.None);
	}

	private void Run(CancellationToken token)
	{
		while (true)
		{
			MonitoredFolder folder;
			lock (_lock)
			{
				if (token.IsCancellationRequested)
				{
					break;
				}

				var now = _time.GetUtcNow();
				if (_entries.Values.Where(entry => entry.Due <= now).MinBy(entry => entry.Due) is not { } due)
				{
					if (_again)
					{
						_again = false;
						continue;
					}

					ScheduleNext(now);
					_running = false;
					return;
				}

				folder = due.Folder;
			}

			FolderSize size;
			try
			{
				size = _measure(folder.Path, token);
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
				break;
			}
			catch (Exception exception)
			{
				_logger.Warning(exception, "Measuring a monitored folder failed");
				size = FolderSize.Problem(FolderSizeState.Failed);
			}

			lock (_lock)
			{
				if (token.IsCancellationRequested
					|| !_entries.TryGetValue(folder.Id, out var entry)
					|| entry.Folder.Path != folder.Path)
				{
					continue;
				}

				var measuredAt = _time.GetUtcNow();
				entry.Last = new FolderMeasurement(folder.Path, size, measuredAt);
				entry.Due = measuredAt + TimeSpan.FromMinutes(entry.Folder.IntervalMinutes);
			}

			try
			{
				Measured?.Invoke(folder.Id);
			}
			catch (Exception exception)
			{
				_logger.Warning(exception, "A folder size listener failed");
			}
		}

		bool restarted;
		lock (_lock)
		{
			_running = false;
			restarted = _stop is not null;
		}

		// A Start after the Stop that ended this run found it still running, so it is picked up here.
		if (restarted)
		{
			Pump();
		}
	}

	private void ScheduleNext(DateTimeOffset now)
	{
		if (_timer is not { } timer || _entries.Count == 0)
		{
			return;
		}

		var next = _entries.Values.Min(entry => entry.Due);
		var delay = next - now;
		timer.Change(delay < TimeSpan.Zero ? TimeSpan.Zero : delay, Timeout.InfiniteTimeSpan);
	}

	private sealed class Entry
	{
		public Entry(MonitoredFolder folder, DateTimeOffset due)
		{
			Folder = folder;
			Due = due;
		}

		public MonitoredFolder Folder { get; set; }

		public DateTimeOffset Due { get; set; }

		public FolderMeasurement? Last { get; set; }
	}
}
