using System.Globalization;

namespace MacroDeckHost.Integrations.GamePerformance.Widgets;

public static class GamePerformanceWidgetType
{
	public const string OwnerId = GamePerformanceIntegration.IntegrationId;

	public const string LocalId = "game-performance";

	public const string QualifiedId = OwnerId + "::" + LocalId;

	public const string MetricsKey = "metrics";

	public const string HistorySecondsKey = "historySeconds";

	public const string ShowGameKey = "showGame";

	public const string BackgroundColorKey = "backgroundColor";

	public const int DefaultHistorySeconds = 60;

	public static IReadOnlyList<int> HistorySecondsOptions { get; } = [30, 60, 120, 300];

	public static IReadOnlyList<string> HistorySecondsValues { get; } =
		[.. HistorySecondsOptions.Select(seconds => seconds.ToString(CultureInfo.InvariantCulture))];

	public static IReadOnlyList<string> DefaultMetrics { get; } =
	[
		GamePerformanceMetric.Fps, GamePerformanceMetric.Low1Percent, GamePerformanceMetric.Cpu,
		GamePerformanceMetric.Gpu
	];
}

public static class GamePerformanceMetric
{
	public const string Fps = "fps";

	public const string FpsAverage = "fpsAverage";

	public const string Low1Percent = "low1Percent";

	public const string Low01Percent = "low01Percent";

	public const string FrameTime = "frameTime";

	public const string Cpu = "cpu";

	public const string Gpu = "gpu";

	public const string Ram = "ram";

	public const string Vram = "vram";

	public const string Session = "session";

	public static IReadOnlyList<string> All { get; } =
		[Fps, FpsAverage, Low1Percent, Low01Percent, FrameTime, Cpu, Gpu, Ram, Vram, Session];
}
