using MacroDeckHost.Integrations.GamePerformance.Configuration;
using MacroDeckHost.Integrations.GamePerformance.Native;

namespace MacroDeckHost.Integrations.GamePerformance.State;

internal sealed class GameTracker
{
	public static readonly TimeSpan UsageInterval = TimeSpan.FromSeconds(1);

	public const double WindowedMinimumFps = 20;

	private static readonly string[] _neverGames = ["dwm", "explorer"];

	private readonly PresentLog _log;
	private readonly IGameProcesses _processes;
	private readonly IProcessMetrics _metrics;
	private readonly TimeProvider _time;
	private readonly Lock _sync = new();

	private GamePerformanceSettings _settings = GamePerformanceSettings.Automatic;
	private TrackedGame? _game;
	private ProcessUsage _usage = ProcessUsage.None;
	private long? _usageRead;

	public GameTracker(PresentLog log, IGameProcesses processes, IProcessMetrics metrics, TimeProvider time)
	{
		_log = log;
		_processes = processes;
		_metrics = metrics;
		_time = time;
	}

	public void Configure(GamePerformanceSettings settings)
	{
		lock (_sync)
		{
			if (_settings != settings)
			{
				_settings = settings;
				_game = null;
			}
		}
	}

	public GamePerformanceSnapshot Tick()
	{
		lock (_sync)
		{
			var now = _time.GetTimestamp();
			if (_game is { } running && !_processes.IsRunning(running.Process))
			{
				_log.Forget(running.Process.ProcessId);
				_game = null;
			}

			if (_settings.ProcessName is { } processName)
			{
				if (_game is null && _processes.FindByName(processName) is { } found)
				{
					Adopt(found, now);
				}
			}
			else if (_processes.ForegroundProcessId() is { } foreground
				&& foreground != _game?.Process.ProcessId
				&& Candidate(foreground, now) is { } candidate)
			{
				Adopt(candidate, now);
			}

			return _game is { } game ? Measure(game, now) : GamePerformanceSnapshot.NoGame;
		}
	}

	private GameProcess? Candidate(int processId, long now)
	{
		if (processId == _processes.OwnProcessId
			|| _log.LastPresent(processId) is not { } last
			|| _time.GetElapsedTime(last, now) > FrameStatistics.StaleAfter
			|| !_processes.IsFullscreen(processId) && !DrawsLikeAGame(processId, now))
		{
			return null;
		}

		return _processes.Describe(processId) is { } process
			&& !_neverGames.Contains(process.ProcessName, StringComparer.OrdinalIgnoreCase)
			&& !_settings.Excludes(process.ProcessName)
				? process
				: null;
	}

	private bool DrawsLikeAGame(int processId, long now)
	{
		return _settings.IncludeWindowed && _log.Measure(processId, now)?.Fps >= WindowedMinimumFps;
	}

	private void Adopt(GameProcess process, long now)
	{
		_game = new TrackedGame(process, now, _log.TotalFrames(process.ProcessId));
		_usage = ProcessUsage.None;
		_usageRead = null;
	}

	private GamePerformanceSnapshot Measure(TrackedGame game, long now)
	{
		var processId = game.Process.ProcessId;
		if (_usageRead is not { } read || _time.GetElapsedTime(read, now) >= UsageInterval)
		{
			_usage = _metrics.Read(processId);
			_usageRead = now;
		}

		var frames = _log.Measure(processId, now);
		return new GamePerformanceSnapshot
		{
			IsRunning = true,
			ProcessId = processId,
			GameName = game.Process.DisplayName,
			ExecutablePath = game.Process.ExecutablePath,
			Fps = frames?.Fps,
			FpsAverage = frames is null ? null : Average(game, frames),
			Low1PercentFps = frames?.Low1PercentFps,
			Low01PercentFps = frames?.Low01PercentFps,
			FrameTimeMilliseconds = frames?.FrameTimeMilliseconds,
			FrameTimeMaxMilliseconds = frames?.FrameTimeMaxMilliseconds,
			CpuPercent = _usage.CpuPercent,
			GpuPercent = _usage.GpuPercent,
			RamBytes = _usage.RamBytes,
			VramBytes = _usage.VramBytes,
			SessionSeconds = Math.Floor(_time.GetElapsedTime(game.Started, now).TotalSeconds)
		};
	}

	private double? Average(TrackedGame game, FrameMeasurement frames)
	{
		if (frames.TotalFrames < game.FramesAtStart)
		{
			game.FramesAtStart = 0;
		}

		var counted = frames.TotalFrames - game.FramesAtStart;
		var seconds = _time.GetElapsedTime(game.Started, frames.LastTimestamp).TotalSeconds;
		return counted > 1 && seconds > 0 ? counted / seconds : null;
	}

	private sealed class TrackedGame(GameProcess process, long started, long framesAtStart)
	{
		public GameProcess Process { get; } = process;

		public long Started { get; } = started;

		public long FramesAtStart { get; set; } = framesAtStart;
	}
}
