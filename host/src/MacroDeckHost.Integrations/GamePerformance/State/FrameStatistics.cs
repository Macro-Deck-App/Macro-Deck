namespace MacroDeckHost.Integrations.GamePerformance.State;

internal sealed record FrameMeasurement(
	double Fps,
	double? FrameTimeMilliseconds,
	double? FrameTimeMaxMilliseconds,
	double? Low1PercentFps,
	double? Low01PercentFps,
	long TotalFrames,
	long LastTimestamp);

internal static class FrameStatistics
{
	public const int Low1PercentFrames = 1000;

	public const int Low01PercentFrames = 10000;

	public static readonly TimeSpan Window = TimeSpan.FromSeconds(1);

	public static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(2.5);

	private const double MaxFrameMilliseconds = 1000;
	private const int MinFramesFor1Percent = 100;
	private const int MinFramesFor01Percent = 1000;

	public static FrameMeasurement Measure(long[] timestamps, long totalFrames, long now, long frequency)
	{
		ArgumentNullException.ThrowIfNull(timestamps);

		Array.Sort(timestamps);
		var last = timestamps.Length > 0 ? timestamps[^1] : 0;
		if (timestamps.Length < 2 || now - last > Ticks(StaleAfter, frequency))
		{
			return new FrameMeasurement(0, null, null, null, null, totalFrames, last);
		}

		var windowStart = last - Ticks(Window, frequency);
		var frames = new List<double>(timestamps.Length - 1);
		var recentSum = 0d;
		var recentMax = 0d;
		var recentCount = 0;
		for (var index = 1; index < timestamps.Length; index++)
		{
			var milliseconds = (timestamps[index] - timestamps[index - 1]) * 1000d / frequency;
			if (milliseconds is <= 0 or > MaxFrameMilliseconds)
			{
				continue;
			}

			frames.Add(milliseconds);
			if (timestamps[index] > windowStart)
			{
				recentSum += milliseconds;
				recentMax = Math.Max(recentMax, milliseconds);
				recentCount++;
			}
		}

		if (recentCount == 0)
		{
			return new FrameMeasurement(0, null, null, null, null, totalFrames, last);
		}

		var mean = recentSum / recentCount;
		return new FrameMeasurement(1000 / mean,
			mean,
			recentMax,
			Low(frames, Low1PercentFrames, MinFramesFor1Percent, 0.99),
			Low(frames, Low01PercentFrames, MinFramesFor01Percent, 0.999),
			totalFrames,
			last);
	}

	private static double? Low(List<double> frames, int window, int minimum, double percentile)
	{
		var count = Math.Min(window, frames.Count);
		if (count < minimum)
		{
			return null;
		}

		var recent = frames.GetRange(frames.Count - count, count);
		recent.Sort();
		var rank = (int)Math.Ceiling(percentile * count) - 1;
		return 1000 / recent[Math.Clamp(rank, 0, count - 1)];
	}

	private static long Ticks(TimeSpan span, long frequency)
	{
		return (long)(span.TotalSeconds * frequency);
	}
}
