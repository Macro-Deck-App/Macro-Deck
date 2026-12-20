using MacroDeckHost.Integrations.GamePerformance.State;

namespace MacroDeckHost.Integrations.GamePerformance.Widgets;

internal static class GamePerformanceWidgetSample
{
	private static readonly double?[] _fps = [142, 144, 139, 141, 120, 138, 144, 143, 140, 137, 144, 142];
	private static readonly double?[] _frameTime = [8.1, 7.9, 8.4, 9.2, 14.8, 8.6, 7.8, 8.0, 8.3, 9.0, 8.2, 8.1];

	public static GamePerformanceViewState Build(GamePerformanceWidgetOptions options)
	{
		var snapshot = new GamePerformanceSnapshot
		{
			IsRunning = true,
			Fps = 142,
			FpsAverage = 138,
			Low1PercentFps = 96,
			Low01PercentFps = 71,
			FrameTimeMilliseconds = 7.0,
			FrameTimeMaxMilliseconds = 9.2,
			CpuPercent = 34,
			GpuPercent = 87,
			RamBytes = 6L * 1024 * 1024 * 1024,
			VramBytes = 7L * 1024 * 1024 * 1024,
			SessionSeconds = 2843
		};

		return GamePerformanceViewStateResolver.Resolve(options with { ShowGame = false },
			snapshot,
			null,
			_fps,
			_frameTime);
	}
}
