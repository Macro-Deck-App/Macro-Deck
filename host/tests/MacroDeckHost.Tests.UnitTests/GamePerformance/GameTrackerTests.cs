using MacroDeckHost.Integrations.GamePerformance.Configuration;
using MacroDeckHost.Integrations.GamePerformance.State;

namespace MacroDeckHost.Tests.UnitTests.GamePerformance;

[TestFixture]
internal sealed class GameTrackerTests
{
	private GameClock _time = null!;
	private PresentLog _log = null!;
	private FakeGameProcesses _processes = null!;
	private FakeProcessMetrics _metrics = null!;
	private GameTracker _tracker = null!;

	[SetUp]
	public void SetUp()
	{
		_time = new GameClock();
		_log = new PresentLog(_time.TimestampFrequency);
		_processes = new FakeGameProcesses();
		_metrics = new FakeProcessMetrics();
		_tracker = new GameTracker(_log, _processes, _metrics, _time);
	}

	[TearDown]
	public void TearDown()
	{
		_processes.Dispose();
		_metrics.Dispose();
	}

	[Test]
	public void A_fullscreen_game_in_the_foreground_is_detected()
	{
		_processes.Start(100, "shooter");
		_processes.Foreground = 100;
		Present(100, 120);

		var snapshot = _tracker.Tick();

		Assert.Multiple(() =>
		{
			Assert.That(snapshot.IsRunning, Is.True);
			Assert.That(snapshot.GameName, Is.EqualTo("shooter Game"));
			Assert.That(snapshot.Fps, Is.EqualTo(100).Within(1));
			Assert.That(snapshot.CpuPercent, Is.EqualTo(25));
		});
	}

	[Test]
	public void A_windowed_app_that_draws_frames_is_not_a_game()
	{
		_processes.Start(200, "browser", false);
		_processes.Foreground = 200;
		Present(200, 120);

		Assert.That(_tracker.Tick().IsRunning, Is.False);
	}

	[Test]
	public void With_windowed_detection_a_windowed_game_is_detected()
	{
		_tracker.Configure(GamePerformanceSettings.Automatic with { IncludeWindowed = true });
		_processes.Start(200, "javaw", false);
		_processes.Foreground = 200;
		Present(200, 120);

		Assert.That(_tracker.Tick().ProcessId, Is.EqualTo(200));
	}

	[Test]
	public void With_windowed_detection_an_app_that_only_redraws_now_and_then_is_not_a_game()
	{
		_tracker.Configure(GamePerformanceSettings.Automatic with { IncludeWindowed = true });
		_processes.Start(200, "editor", false);
		_processes.Foreground = 200;
		Present(200, 10, TimeSpan.FromMilliseconds(200));

		Assert.That(_tracker.Tick().IsRunning, Is.False);
	}

	[Test]
	public void An_ignored_program_is_not_a_game_even_in_fullscreen()
	{
		_tracker.Configure(GamePerformanceSettings.Automatic with { ExcludedPrograms = ["launcher"] });
		_processes.Start(200, "Launcher");
		_processes.Foreground = 200;
		Present(200, 120);

		Assert.That(_tracker.Tick().IsRunning, Is.False);
	}

	[Test]
	public void Macro_Deck_itself_is_never_a_game()
	{
		_processes.Start(_processes.OwnProcessId, "MacroDeck");
		_processes.Foreground = _processes.OwnProcessId;
		Present(_processes.OwnProcessId, 120);

		Assert.That(_tracker.Tick().IsRunning, Is.False);
	}

	[Test]
	public void The_game_stays_tracked_while_another_window_has_focus()
	{
		_processes.Start(100, "shooter");
		_processes.Foreground = 100;
		Present(100, 120);
		_tracker.Tick();

		_processes.Start(200, "browser", false);
		_processes.Foreground = 200;
		Present(200, 60);
		var snapshot = _tracker.Tick();

		Assert.Multiple(() =>
		{
			Assert.That(snapshot.IsRunning, Is.True);
			Assert.That(snapshot.ProcessId, Is.EqualTo(100));
		});
	}

	[Test]
	public void The_session_ends_when_the_game_exits()
	{
		_processes.Start(100, "shooter");
		_processes.Foreground = 100;
		Present(100, 120);
		_tracker.Tick();

		_processes.Exit(100);
		_processes.Foreground = null;

		Assert.That(_tracker.Tick(), Is.EqualTo(GamePerformanceSnapshot.NoGame));
	}

	[Test]
	public void A_chosen_process_is_watched_without_focus_or_fullscreen()
	{
		_tracker.Configure(GamePerformanceSettings.Automatic with { ProcessName = "strategy" });
		_processes.Start(300, "strategy", false);
		_processes.Foreground = null;

		var snapshot = _tracker.Tick();

		Assert.Multiple(() =>
		{
			Assert.That(snapshot.IsRunning, Is.True);
			Assert.That(snapshot.ProcessId, Is.EqualTo(300));
			Assert.That(snapshot.Fps, Is.Null, "no frame was recorded");
			Assert.That(snapshot.RamBytes, Is.EqualTo(_metrics.Usage.RamBytes));
		});
	}

	[Test]
	public void The_session_duration_counts_from_detection()
	{
		_processes.Start(100, "shooter");
		_processes.Foreground = 100;
		Present(100, 120);
		_tracker.Tick();

		Present(100, 9000);

		Assert.That(_tracker.Tick().SessionSeconds, Is.EqualTo(90));
	}

	[Test]
	public void Resource_usage_is_read_at_most_once_per_second()
	{
		_processes.Start(100, "shooter");
		_processes.Foreground = 100;
		Present(100, 120);

		_tracker.Tick();
		_time.Advance(TimeSpan.FromMilliseconds(500));
		_tracker.Tick();
		_time.Advance(TimeSpan.FromMilliseconds(600));
		_tracker.Tick();

		Assert.That(_metrics.Reads, Is.EqualTo(2));
	}

	private void Present(int processId, int frames, TimeSpan? interval = null)
	{
		for (var frame = 0; frame < frames; frame++)
		{
			_time.Advance(interval ?? TimeSpan.FromMilliseconds(10));
			_log.Record(processId, _time.GetTimestamp(), PresentApi.Runtime, 42);
		}
	}
}
