namespace MacroDeckHost.Tests.UnitTests.YtmDesktop;

internal sealed class RecordingTimeProvider : TimeProvider
{
	private readonly Lock _lock = new();

	private readonly TaskCompletionSource<RecordingTimer> _firstTimer
		= new(TaskCreationOptions.RunContinuationsAsynchronously);

	private bool _anyDisposed;
	private int _armedAfterDispose;

	public Task<RecordingTimer> FirstTimer => _firstTimer.Task;

	public int ArmedAfterDispose
	{
		get
		{
			lock (_lock)
			{
				return _armedAfterDispose;
			}
		}
	}

	public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
	{
		var timer = new RecordingTimer(this, callback, state);
		lock (_lock)
		{
			if (_anyDisposed)
			{
				_armedAfterDispose++;
			}
		}

		_firstTimer.TrySetResult(timer);
		return timer;
	}

	private void OnChanged(RecordingTimer timer)
	{
		lock (_lock)
		{
			if (timer.IsDisposed)
			{
				_armedAfterDispose++;
			}
		}
	}

	private void OnDisposed()
	{
		lock (_lock)
		{
			_anyDisposed = true;
		}
	}

	internal sealed class RecordingTimer : ITimer
	{
		private readonly RecordingTimeProvider _owner;
		private readonly TimerCallback _callback;
		private readonly object? _state;

		public RecordingTimer(RecordingTimeProvider owner, TimerCallback callback, object? state)
		{
			_owner = owner;
			_callback = callback;
			_state = state;
		}

		public bool IsDisposed { get; private set; }

		public void Fire()
		{
			_callback(_state);
		}

		public bool Change(TimeSpan dueTime, TimeSpan period)
		{
			_owner.OnChanged(this);
			return !IsDisposed;
		}

		public void Dispose()
		{
			IsDisposed = true;
			_owner.OnDisposed();
		}

		public ValueTask DisposeAsync()
		{
			Dispose();
			return ValueTask.CompletedTask;
		}
	}
}
