using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Ui.Model.Resources;
using MacroDeckHost.Integrations.GamePerformance.State;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.GamePerformance.Widget;

namespace MacroDeckHost.Integrations.GamePerformance.Widgets;

internal sealed record GamePerformanceViewState
{
	public bool HasGame { get; init; }

	public LocalizedText Title { get; init; }

	public UiResource? Icon { get; init; }

	public IReadOnlyDictionary<string, LocalizedText> Values { get; init; } = new Dictionary<string, LocalizedText>();

	public IReadOnlyList<double> FpsPoints { get; init; } = [];

	public IReadOnlyList<double> FrameTimePoints { get; init; } = [];

	public bool HasFpsChart => FpsPoints.Count >= 2;

	public bool HasFrameTimeChart => FrameTimePoints.Count >= 2;

	public LocalizedText Value(string metric)
	{
		return Values.TryGetValue(metric, out var value) ? value : Strings.NoValue();
	}

	public bool Equals(GamePerformanceViewState? other)
	{
		return other is not null
			&& HasGame == other.HasGame
			&& Title.Equals(other.Title)
			&& Icon == other.Icon
			&& Values.Count == other.Values.Count
			&& Values.All(entry => other.Values.TryGetValue(entry.Key, out var value) && value.Equals(entry.Value))
			&& FpsPoints.SequenceEqual(other.FpsPoints)
			&& FrameTimePoints.SequenceEqual(other.FrameTimePoints);
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(HasGame, Title, Icon, Values.Count, FpsPoints.Count, FrameTimePoints.Count);
	}
}

internal static class GamePerformanceViewStateResolver
{
	private const double Gigabyte = 1024d * 1024 * 1024;
	private const double Megabyte = 1024d * 1024;

	public static GamePerformanceViewState Resolve(
		GamePerformanceWidgetOptions options,
		GamePerformanceSnapshot snapshot,
		UiResource? icon,
		IReadOnlyList<double?> fpsHistory,
		IReadOnlyList<double?> frameTimeHistory)
	{
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(snapshot);

		if (!snapshot.IsRunning)
		{
			return new GamePerformanceViewState { Title = Strings.NoGame() };
		}

		var values = new Dictionary<string, LocalizedText>(StringComparer.Ordinal);
		foreach (var metric in options.Metrics)
		{
			if (Format(metric, snapshot) is { } text)
			{
				values[metric] = text;
			}
		}

		return new GamePerformanceViewState
		{
			HasGame = true,
			Title = options.ShowGame && snapshot.GameName is { } name ? name : Strings.Name(),
			Icon = options.ShowGame ? icon : null,
			Values = values,
			FpsPoints = Normalize(fpsHistory, options.HistorySeconds),
			FrameTimePoints = Normalize(frameTimeHistory, options.HistorySeconds)
		};
	}

	internal static IReadOnlyList<double> Normalize(IReadOnlyList<double?> samples, int capacity)
	{
		double[] values = [.. samples.TakeLast(capacity).OfType<double>()];
		if (values.Length < 2)
		{
			return [];
		}

		var high = values.Max();
		return [.. values.Select(sample => high > 0 ? Math.Round(Math.Clamp(sample / high, 0, 1), 4) : 0)];
	}

	internal static LocalizedText TileLabel(string metric)
	{
		return metric == GamePerformanceMetric.Fps ? Strings.Metric.Current() : Label(metric);
	}

	internal static LocalizedText Label(string metric)
	{
		return metric switch
		{
			GamePerformanceMetric.Fps => Strings.Metric.Fps(),
			GamePerformanceMetric.FpsAverage => Strings.Metric.FpsAverage(),
			GamePerformanceMetric.Low1Percent => Strings.Metric.Low1Percent(),
			GamePerformanceMetric.Low01Percent => Strings.Metric.Low01Percent(),
			GamePerformanceMetric.FrameTime => Strings.Metric.FrameTime(),
			GamePerformanceMetric.Cpu => Strings.Metric.Cpu(),
			GamePerformanceMetric.Gpu => Strings.Metric.Gpu(),
			GamePerformanceMetric.Ram => Strings.Metric.Ram(),
			GamePerformanceMetric.Vram => Strings.Metric.Vram(),
			_ => Strings.Metric.Session()
		};
	}

	private static LocalizedText? Format(string metric, GamePerformanceSnapshot snapshot)
	{
		return metric switch
		{
			GamePerformanceMetric.Fps => Fps(snapshot.Fps),
			GamePerformanceMetric.FpsAverage => Fps(snapshot.FpsAverage),
			GamePerformanceMetric.Low1Percent => Fps(snapshot.Low1PercentFps),
			GamePerformanceMetric.Low01Percent => Fps(snapshot.Low01PercentFps),
			GamePerformanceMetric.FrameTime => snapshot.FrameTimeMilliseconds is { } frameTime
				? Strings.Milliseconds(Number(frameTime, "0.0"))
				: null,
			GamePerformanceMetric.Cpu => Percent(snapshot.CpuPercent),
			GamePerformanceMetric.Gpu => Percent(snapshot.GpuPercent),
			GamePerformanceMetric.Ram => Size(snapshot.RamBytes),
			GamePerformanceMetric.Vram => Size(snapshot.VramBytes),
			GamePerformanceMetric.Session => snapshot.SessionSeconds is { } seconds ? Duration(seconds) : null,
			_ => null
		};
	}

	private static LocalizedText? Fps(double? value)
	{
		return value is { } fps ? Strings.Fps(Number(fps, "0")) : null;
	}

	private static LocalizedText? Percent(double? value)
	{
		return value is { } percent ? Strings.Percent(Number(percent, "0")) : null;
	}

	private static LocalizedText? Size(long? bytes)
	{
		return bytes switch
		{
			null => null,
			>= (long)Gigabyte => Strings.Gigabytes(Number(bytes.Value / Gigabyte, "0.0")),
			_ => Strings.Megabytes(Number(bytes.Value / Megabyte, "0"))
		};
	}

	private static LocalizedText Duration(double seconds)
	{
		var span = TimeSpan.FromSeconds(Math.Max(0, seconds));
		var hours = (int)span.TotalHours;
		return hours > 0
			? string.Create(CultureInfo.InvariantCulture, $"{hours}:{span.Minutes:00}:{span.Seconds:00}")
			: string.Create(CultureInfo.InvariantCulture, $"{span.Minutes}:{span.Seconds:00}");
	}

	private static string Number(double value, string format)
	{
		return value.ToString(format, CultureInfo.CurrentCulture);
	}
}
