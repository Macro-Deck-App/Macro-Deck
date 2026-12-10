using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Domain.Enums;
using Mediator;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Infrastructure.Backups;

public sealed class BackupProgressReporter : IBackupProgressReporter
{
	private const double SettledFraction = 0.05;
	private const double MinimumPace = 0.25;
	private const double MaximumPace = 4;

	private static readonly TimeSpan _minimumInterval = TimeSpan.FromMilliseconds(250);
	private static readonly TimeSpan _sampleInterval = TimeSpan.FromSeconds(1);
	private static readonly TimeSpan _rateWindow = TimeSpan.FromSeconds(10);
	private static readonly TimeSpan _minimumObservation = TimeSpan.FromSeconds(5);

	private readonly IServiceScopeFactory _scopeFactory;
	private readonly TimeProvider _time;
	private readonly IBackupTimingHistory _history;
	private readonly Lock _sync = new();
	private readonly List<RateSample> _samples = [];
	private readonly List<BackupStageTiming> _timings = [];

	private BackupOperationStatus _current;
	private DateTimeOffset _lastPublished = DateTimeOffset.MinValue;
	private RateSample _stageStart;
	private double _lastFraction;
	private long? _totalBytes;
	private BackupTimingProfile? _profile;
	private int? _eta;
	private Task _publishTail = Task.CompletedTask;

	public BackupProgressReporter(IServiceScopeFactory scopeFactory, TimeProvider time, IBackupTimingHistory history)
	{
		_scopeFactory = scopeFactory;
		_time = time;
		_history = history;
		_current = BackupOperationStatus.Idle(time.GetUtcNow());
	}

	public BackupOperationStatus Current
	{
		get
		{
			lock (_sync)
			{
				return _current;
			}
		}
	}

	public void Report(BackupOperationStatus status)
	{
		BackupTimingProfile? finished;
		lock (_sync)
		{
			var stageChanged = _current.Stage != status.Stage || _current.OperationId != status.OperationId;
			var now = _time.GetUtcNow();
			finished = TrackTimings(status, stageChanged, now);
			status = status with { EtaSeconds = EstimateEta(status, stageChanged, now) };
			_current = status;

			if (stageChanged || now - _lastPublished >= _minimumInterval)
			{
				_lastPublished = now;

				// Fire and forget on purpose: a backup must not stall or fail because a UI client is slow. The
				// chain keeps events in report order, so a late sample never lands after its terminal stage.
				_publishTail = _publishTail.ContinueWith(_ => Publish(status), TaskScheduler.Default).Unwrap();
			}
		}

		if (finished is not null)
		{
			_history.Record(finished);
		}
	}

	private static bool IsTerminal(BackupOperationStage stage)
	{
		return stage is BackupOperationStage.Completed or BackupOperationStage.Failed;
	}

	private BackupTimingProfile? TrackTimings(BackupOperationStatus status, bool stageChanged, DateTimeOffset now)
	{
		if (_current.OperationId != status.OperationId)
		{
			_timings.Clear();
			_samples.Clear();
			_totalBytes = null;
			_profile = _history.Latest();
		}

		if (stageChanged && _samples.Count > 0 && _lastFraction > _stageStart.Fraction)
		{
			_timings.Add(new BackupStageTiming(_current.Stage,
				_stageStart.Fraction,
				_lastFraction,
				(now - _stageStart.At).TotalSeconds));
		}

		_totalBytes = status.TotalBytes ?? _totalBytes;
		return stageChanged && status.Stage is BackupOperationStage.Completed && _timings.Count > 0
			? new BackupTimingProfile(_totalBytes ?? 0, [.. _timings])
			: null;
	}

	private int? EstimateEta(BackupOperationStatus status, bool stageChanged, DateTimeOffset now)
	{
		if (IsTerminal(status.Stage) || status.ProgressFraction is not { } fraction)
		{
			_samples.Clear();
			_eta = null;
			return null;
		}

		_lastFraction = fraction;
		if (stageChanged || _samples.Count == 0)
		{
			_stageStart = new RateSample(now, fraction);
			_samples.Clear();
			_samples.Add(_stageStart);
			_eta = EstimateFromHistory(status.Stage, fraction, now, null);
			return _eta;
		}

		if (now - _samples[^1].At < _sampleInterval)
		{
			return _eta;
		}

		_samples.Add(new RateSample(now, fraction));
		while (_samples.Count > 2 && now - _samples[1].At >= _rateWindow)
		{
			_samples.RemoveAt(0);
		}

		var observed = now - _stageStart.At;
		var settled = fraction - _stageStart.Fraction >= SettledFraction;
		var oldest = _samples[0];
		double? perSecond = null;
		if (observed < _minimumObservation || !settled)
		{
			_eta = null;
		}
		else if (fraction > oldest.Fraction)
		{
			perSecond = (fraction - oldest.Fraction) / (now - oldest.At).TotalSeconds;
			_eta = (int)Math.Ceiling(Math.Max(0, 1 - fraction) / perSecond.Value);
		}
		else
		{
			return _eta;
		}

		_eta = EstimateFromHistory(status.Stage, fraction, now, perSecond) ?? _eta;
		return _eta;
	}

	private int? EstimateFromHistory(BackupOperationStage stage, double fraction, DateTimeOffset now, double? perSecond)
	{
		if (_profile is null)
		{
			return null;
		}

		var index = _profile.Stages.ToList().FindIndex(timing => timing.Stage == stage);
		if (index < 0)
		{
			return null;
		}

		var timing = _profile.Stages[index];
		var span = timing.ToFraction - timing.FromFraction;
		if (span <= 0 || timing.Seconds <= 0)
		{
			return null;
		}

		var scale = _totalBytes > 0 && _profile.TotalBytes > 0 ? (double)_totalBytes.Value / _profile.TotalBytes : 1;
		var expected = scale * timing.Seconds;
		var done = Math.Clamp((fraction - timing.FromFraction) / span, 0, 1);
		var remaining = expected * (1 - done);
		var pace = 1.0;
		if (perSecond is { } rate)
		{
			var measured = Math.Max(0, timing.ToFraction - fraction) / rate;
			remaining = (1 - done) * remaining + done * measured;
			var elapsed = (now - _stageStart.At).TotalSeconds;
			pace = Math.Clamp((elapsed + remaining) / expected, MinimumPace, MaximumPace);
		}

		var later = scale * _profile.Stages.Skip(index + 1).Sum(next => next.Seconds);
		return (int)Math.Ceiling(remaining + pace * later);
	}

	private async Task Publish(BackupOperationStatus status)
	{
		try
		{
			await using var scope = _scopeFactory.CreateAsyncScope();
			var mediator = scope.ServiceProvider.GetRequiredService<IPublisher>();
			await mediator.Publish(new BackupOperationProgressNotification(status));
		}
		catch (Exception e) when (e is not OperationCanceledException)
		{
		}
	}

	private readonly record struct RateSample(DateTimeOffset At, double Fraction);
}
