using MacroDeck.Localization;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.GamePerformance.State;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.GamePerformance.Variables;

namespace MacroDeckHost.Integrations.GamePerformance.Variables;

internal static class GamePerformanceVariables
{
	public const string IsRunning = "game_performance_is_running";
	public const string GameName = "game_performance_game_name";
	public const string Fps = "game_performance_fps";
	public const string FpsAverage = "game_performance_fps_average";
	public const string Low1Percent = "game_performance_fps_low_1_percent";
	public const string Low01Percent = "game_performance_fps_low_0_1_percent";
	public const string FrameTime = "game_performance_frame_time_ms";
	public const string FrameTimeMax = "game_performance_frame_time_max_ms";
	public const string CpuUsage = "game_performance_cpu_usage_percent";
	public const string GpuUsage = "game_performance_gpu_usage_percent";
	public const string RamUsed = "game_performance_ram_used";
	public const string VramUsed = "game_performance_vram_used";
	public const string SessionDuration = "game_performance_session_duration";

	private const string FpsUnit = "FPS";
	private const string MillisecondUnit = "ms";
	private const string PercentUnit = "%";

	private static readonly TimeSpan _refreshInterval = TimeSpan.FromSeconds(1);

	private static readonly Slot[] _slots =
	[
		new(IsRunning,
			VariableType.Boolean,
			null,
			null,
			VariableSemanticKinds.None,
			Strings.IsRunning,
			snapshot => snapshot.IsRunning),
		new(GameName,
			VariableType.Text,
			null,
			null,
			VariableSemanticKinds.None,
			Strings.GameName,
			snapshot => snapshot.GameName),
		new(Fps,
			VariableType.Numeric,
			0,
			FpsUnit,
			VariableSemanticKinds.None,
			Strings.Fps,
			snapshot => snapshot.Fps),
		new(FpsAverage,
			VariableType.Numeric,
			0,
			FpsUnit,
			VariableSemanticKinds.None,
			Strings.FpsAverage,
			snapshot => snapshot.FpsAverage),
		new(Low1Percent,
			VariableType.Numeric,
			0,
			FpsUnit,
			VariableSemanticKinds.None,
			Strings.Low1Percent,
			snapshot => snapshot.Low1PercentFps),
		new(Low01Percent,
			VariableType.Numeric,
			0,
			FpsUnit,
			VariableSemanticKinds.None,
			Strings.Low01Percent,
			snapshot => snapshot.Low01PercentFps),
		new(FrameTime,
			VariableType.Numeric,
			1,
			MillisecondUnit,
			VariableSemanticKinds.None,
			Strings.FrameTime,
			snapshot => snapshot.FrameTimeMilliseconds),
		new(FrameTimeMax,
			VariableType.Numeric,
			1,
			MillisecondUnit,
			VariableSemanticKinds.None,
			Strings.FrameTimeMax,
			snapshot => snapshot.FrameTimeMaxMilliseconds),
		new(CpuUsage,
			VariableType.Numeric,
			0,
			PercentUnit,
			VariableSemanticKinds.Percentage,
			Strings.CpuUsage,
			snapshot => snapshot.CpuPercent),
		new(GpuUsage,
			VariableType.Numeric,
			0,
			PercentUnit,
			VariableSemanticKinds.Percentage,
			Strings.GpuUsage,
			snapshot => snapshot.GpuPercent),
		new(RamUsed,
			VariableType.Numeric,
			0,
			null,
			VariableSemanticKinds.Bytes,
			Strings.RamUsed,
			snapshot => snapshot.RamBytes),
		new(VramUsed,
			VariableType.Numeric,
			0,
			null,
			VariableSemanticKinds.Bytes,
			Strings.VramUsed,
			snapshot => snapshot.VramBytes),
		new(SessionDuration,
			VariableType.Numeric,
			0,
			null,
			VariableSemanticKinds.Duration,
			Strings.SessionDuration,
			snapshot => snapshot.SessionSeconds)
	];

	private static readonly Dictionary<string, Slot> _byId = _slots.ToDictionary(slot
			=> VariableDefinitionId.FromName(slot.Name)!,
		StringComparer.Ordinal);

	public static IReadOnlyList<VariableDefinition> All
		=>
		[
			.. _slots.Select(slot => VariableDefinition.Eager(slot.Name,
					slot.Type,
					slot.DecimalPlaces,
					_refreshInterval)
				with
				{
					DisplayName = slot.Label(),
					Unit = slot.Unit,
					SemanticKind = slot.SemanticKind
				})
		];

	public static VariableReading Read(GamePerformanceSnapshot snapshot, string localId)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		if (!_byId.TryGetValue(localId, out var slot))
		{
			return VariableReading.Unavailable;
		}

		return slot.Read(snapshot) switch
		{
			null => VariableReading.Unavailable,
			double value => VariableReading.Of(Math.Round(value, slot.DecimalPlaces ?? 0)),
			var value => VariableReading.Of(value)
		};
	}

	private sealed record Slot(
		string Name,
		VariableType Type,
		int? DecimalPlaces,
		string? Unit,
		string SemanticKind,
		Func<LocalizedString> Label,
		Func<GamePerformanceSnapshot, object?> Read);
}
