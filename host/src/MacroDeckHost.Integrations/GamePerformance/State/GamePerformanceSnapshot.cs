namespace MacroDeckHost.Integrations.GamePerformance.State;

internal sealed record GamePerformanceSnapshot
{
	public static readonly GamePerformanceSnapshot NoGame = new();

	public bool IsRunning { get; init; }

	public int ProcessId { get; init; }

	public string? GameName { get; init; }

	public string? ExecutablePath { get; init; }

	public double? Fps { get; init; }

	public double? FpsAverage { get; init; }

	public double? Low1PercentFps { get; init; }

	public double? Low01PercentFps { get; init; }

	public double? FrameTimeMilliseconds { get; init; }

	public double? FrameTimeMaxMilliseconds { get; init; }

	public double? CpuPercent { get; init; }

	public double? GpuPercent { get; init; }

	public long? RamBytes { get; init; }

	public long? VramBytes { get; init; }

	public double? SessionSeconds { get; init; }
}
