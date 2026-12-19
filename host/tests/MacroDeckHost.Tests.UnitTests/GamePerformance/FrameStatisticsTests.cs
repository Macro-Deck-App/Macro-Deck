using MacroDeckHost.Integrations.GamePerformance.State;

namespace MacroDeckHost.Tests.UnitTests.GamePerformance;

[TestFixture]
internal sealed class FrameStatisticsTests
{
	private const long Frequency = TimeSpan.TicksPerSecond;

	[Test]
	public void A_steady_frame_rate_reads_as_that_rate()
	{
		var log = new PresentLog(Frequency);
		var now = Present(log, 7, 0, 300, TimeSpan.FromMilliseconds(10));

		var frames = log.Measure(7, now)!;

		Assert.Multiple(() =>
		{
			Assert.That(frames.Fps, Is.EqualTo(100).Within(0.5));
			Assert.That(frames.FrameTimeMilliseconds, Is.EqualTo(10).Within(0.05));
			Assert.That(frames.FrameTimeMaxMilliseconds, Is.EqualTo(10).Within(0.05));
			Assert.That(frames.Low1PercentFps, Is.EqualTo(100).Within(0.5));
			Assert.That(frames.Low01PercentFps, Is.Null, "0.1 % low needs at least 1000 frames");
		});
	}

	[Test]
	public void The_lows_follow_the_slowest_frames()
	{
		var log = new PresentLog(Frequency);
		var now = 0L;
		for (var block = 0; block < 50; block++)
		{
			now = Present(log, 7, now, 19, TimeSpan.FromMilliseconds(10));
			now = Present(log, 7, now, 1, TimeSpan.FromMilliseconds(50));
		}

		var frames = log.Measure(7, now)!;

		Assert.Multiple(() =>
		{
			Assert.That(frames.Low1PercentFps, Is.EqualTo(20).Within(0.5), "5 % of frames take 50 ms");
			Assert.That(frames.Low01PercentFps, Is.Null);
			Assert.That(frames.FrameTimeMaxMilliseconds, Is.EqualTo(50).Within(0.05));
		});
	}

	[Test]
	public void A_game_that_stopped_presenting_reads_zero_fps()
	{
		var log = new PresentLog(Frequency);
		var now = Present(log, 7, 0, 300, TimeSpan.FromMilliseconds(10));

		var frames = log.Measure(7, now + TimeSpan.FromSeconds(3).Ticks)!;

		Assert.Multiple(() =>
		{
			Assert.That(frames.Fps, Is.Zero);
			Assert.That(frames.FrameTimeMilliseconds, Is.Null);
			Assert.That(frames.Low1PercentFps, Is.Null);
		});
	}

	[Test]
	public void A_runtime_present_and_its_kernel_present_count_as_one_frame()
	{
		var log = new PresentLog(Frequency);
		var now = 0L;
		for (var frame = 0; frame < 200; frame++)
		{
			now += TimeSpan.FromMilliseconds(10).Ticks;
			log.Record(7, now, PresentApi.Kernel, 184);
			log.Record(7, now, PresentApi.Runtime, 42);
			log.Record(7, now + 10, PresentApi.Kernel, 184);
		}

		var frames = log.Measure(7, now)!;

		Assert.Multiple(() =>
		{
			Assert.That(frames.Fps, Is.EqualTo(100).Within(0.5));
			Assert.That(log.TotalFrames(7), Is.EqualTo(200));
		});
	}

	[Test]
	public void A_kernel_only_game_counts_one_kind_of_kernel_event()
	{
		var log = new PresentLog(Frequency);
		var now = 0L;
		for (var frame = 0; frame < 200; frame++)
		{
			now += TimeSpan.FromMilliseconds(10).Ticks;
			log.Record(9, now, PresentApi.Kernel, 184);
			log.Record(9, now, PresentApi.Kernel, 171);
		}

		Assert.That(log.Measure(9, now)!.Fps, Is.EqualTo(100).Within(0.5));
	}

	private static long Present(PresentLog log, int processId, long start, int frames, TimeSpan interval)
	{
		var now = start;
		for (var frame = 0; frame < frames; frame++)
		{
			now += interval.Ticks;
			log.Record(processId, now, PresentApi.Runtime, 42);
		}

		return now;
	}
}
