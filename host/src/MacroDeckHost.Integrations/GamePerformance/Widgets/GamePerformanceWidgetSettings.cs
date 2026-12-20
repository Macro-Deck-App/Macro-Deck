using System.Text.Json;
using MacroDeckHost.Integrations.Ui;

namespace MacroDeckHost.Integrations.GamePerformance.Widgets;

internal sealed record GamePerformanceWidgetOptions
{
	public IReadOnlyList<string> Metrics { get; init; } = GamePerformanceWidgetType.DefaultMetrics;

	public int HistorySeconds { get; init; } = GamePerformanceWidgetType.DefaultHistorySeconds;

	public bool ShowGame { get; init; } = true;

	public bool Equals(GamePerformanceWidgetOptions? other)
	{
		return other is not null
			&& Metrics.SequenceEqual(other.Metrics)
			&& HistorySeconds == other.HistorySeconds
			&& ShowGame == other.ShowGame;
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(Metrics.Count, HistorySeconds, ShowGame);
	}
}

internal static class GamePerformanceWidgetSettings
{
	public static GamePerformanceWidgetOptions Parse(JsonElement data)
	{
		var history = ReadInt(data, GamePerformanceWidgetType.HistorySecondsKey);
		return new GamePerformanceWidgetOptions
		{
			Metrics = ReadMetrics(data) is { Count: > 0 } metrics ? metrics : GamePerformanceWidgetType.DefaultMetrics,
			HistorySeconds = history is { } seconds && GamePerformanceWidgetType.HistorySecondsOptions.Contains(seconds)
				? seconds
				: GamePerformanceWidgetType.DefaultHistorySeconds,
			ShowGame = ReadBool(data, GamePerformanceWidgetType.ShowGameKey) ?? true
		};
	}

	public static string? BackgroundColor(JsonElement data)
	{
		return WidgetBackgroundColor.Normalize(ReadString(data, GamePerformanceWidgetType.BackgroundColorKey));
	}

	private static List<string>? ReadMetrics(JsonElement data)
	{
		if (data.ValueKind != JsonValueKind.Object
			|| !data.TryGetProperty(GamePerformanceWidgetType.MetricsKey, out var list)
			|| list.ValueKind != JsonValueKind.Array)
		{
			return null;
		}

		return
		[
			.. list.EnumerateArray()
				.Where(item => item.ValueKind == JsonValueKind.String)
				.Select(item => item.GetString()!)
				.Where(id => GamePerformanceMetric.All.Contains(id, StringComparer.Ordinal))
				.Distinct(StringComparer.Ordinal)
		];
	}

	private static int? ReadInt(JsonElement data, string name)
	{
		return data.ValueKind == JsonValueKind.Object
			&& data.TryGetProperty(name, out var value)
			&& value.ValueKind == JsonValueKind.Number
			&& value.TryGetInt32(out var number)
				? number
				: ReadString(data, name) is { } text && int.TryParse(text, out var parsed)
					? parsed
					: null;
	}

	private static string? ReadString(JsonElement data, string name)
	{
		return data.ValueKind == JsonValueKind.Object
			&& data.TryGetProperty(name, out var value)
			&& value.ValueKind == JsonValueKind.String
				? value.GetString()
				: null;
	}

	private static bool? ReadBool(JsonElement data, string name)
	{
		return data.ValueKind == JsonValueKind.Object
			&& data.TryGetProperty(name, out var value)
			&& value.ValueKind is JsonValueKind.True or JsonValueKind.False
				? value.GetBoolean()
				: null;
	}
}
