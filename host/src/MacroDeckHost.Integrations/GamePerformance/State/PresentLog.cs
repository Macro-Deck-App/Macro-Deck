namespace MacroDeckHost.Integrations.GamePerformance.State;

internal enum PresentApi
{
	Runtime,
	Kernel
}

internal sealed class PresentLog
{
	public const int FrameCapacity = 10000;

	private const int MaxProcesses = 64;

	private readonly Lock _sync = new();
	private readonly Dictionary<int, ProcessPresents> _processes = [];

	public PresentLog(long timestampFrequency)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(timestampFrequency);
		TimestampFrequency = timestampFrequency;
	}

	public long TimestampFrequency { get; }

	public void Record(int processId, long timestamp, PresentApi api, int eventId)
	{
		lock (_sync)
		{
			if (!_processes.TryGetValue(processId, out var presents))
			{
				if (_processes.Count >= MaxProcesses)
				{
					var stalest = _processes.MinBy(entry => entry.Value.LastTimestamp).Key;
					_processes.Remove(stalest);
				}

				presents = new ProcessPresents();
				_processes[processId] = presents;
			}

			presents.Record(timestamp, api, eventId);
		}
	}

	public long? LastPresent(int processId)
	{
		lock (_sync)
		{
			return _processes.TryGetValue(processId, out var presents) ? presents.LastTimestamp : null;
		}
	}

	public long TotalFrames(int processId)
	{
		lock (_sync)
		{
			return _processes.TryGetValue(processId, out var presents) ? presents.Total : 0;
		}
	}

	public void Forget(int processId)
	{
		lock (_sync)
		{
			_processes.Remove(processId);
		}
	}

	public FrameMeasurement? Measure(int processId, long now)
	{
		long[] timestamps;
		long total;
		lock (_sync)
		{
			if (!_processes.TryGetValue(processId, out var presents) || presents.Count == 0)
			{
				return null;
			}

			timestamps = presents.Copy();
			total = presents.Total;
		}

		return FrameStatistics.Measure(timestamps, total, now, TimestampFrequency);
	}

	private sealed class ProcessPresents
	{
		private readonly long[] _timestamps = new long[FrameCapacity + 1];

		private int _next;
		private bool _runtime;
		private int _kernelEventId;

		public int Count { get; private set; }

		public long Total { get; private set; }

		public long LastTimestamp { get; private set; }

		// A present through DXGI or D3D9 also shows up as a kernel present, so a process counts
		// one or the other, never both, and only one kernel event kind.
		public void Record(long timestamp, PresentApi api, int eventId)
		{
			if (api == PresentApi.Runtime && !_runtime)
			{
				_runtime = true;
				Count = 0;
				_next = 0;
				Total = 0;
			}
			else if (api == PresentApi.Kernel)
			{
				if (_runtime)
				{
					return;
				}

				if (_kernelEventId == 0)
				{
					_kernelEventId = eventId;
				}
				else if (_kernelEventId != eventId)
				{
					return;
				}
			}

			_timestamps[_next] = timestamp;
			_next = (_next + 1) % _timestamps.Length;
			Count = Math.Min(Count + 1, _timestamps.Length);
			Total++;
			LastTimestamp = Math.Max(LastTimestamp, timestamp);
		}

		public long[] Copy()
		{
			var copy = new long[Count];
			var start = (_next - Count + _timestamps.Length) % _timestamps.Length;
			for (var index = 0; index < Count; index++)
			{
				copy[index] = _timestamps[(start + index) % _timestamps.Length];
			}

			return copy;
		}
	}
}
