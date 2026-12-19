using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.GamePerformance.Widget;

namespace MacroDeckHost.Integrations.GamePerformance.Widgets;

internal static class GamePerformanceWidgetView
{
	public const string Root = "gamePerformance";

	public const double ExtendedMinCells = 2;

	private const string FpsColor = "#68bc71";
	private const string FrameTimeColor = "#e0a33b";
	private const double PanelPlotTop = 0.45;

	private static readonly UiLength _titleText = UiLength.Capped(0.11, 13);
	private static readonly UiLength _valueText = UiLength.Capped(0.22, 26);
	private static readonly UiLength _tileValueText = UiLength.Capped(0.13, 16);
	private static readonly UiLength _text = UiLength.Capped(0.095, 11.5);
	private static readonly UiLength _smallText = UiLength.Capped(0.08, 9.5);
	private static readonly UiLength _icon = UiLength.Capped(0.13, 16);
	private static readonly UiLength _gap = UiLength.Capped(0.035, 4);

	public static UiElement Build(
		UiState<GamePerformanceViewState> state,
		GamePerformanceWidgetOptions options,
		int cornerRadius = UiWidgetSafeArea.DefaultCornerRadius,
		string? backgroundColor = null)
	{
		ArgumentNullException.ThrowIfNull(state);
		ArgumentNullException.ThrowIfNull(options);

		var padding = UiWidgetSafeArea.For(cornerRadius);
		var compact = Compact(state, options, padding);
		var responsive = new UiResponsive
		{
			Key = Root,
			Default = compact,
			Variants =
			[
				new UiResponsiveVariant
				{
					MinWidth = ExtendedMinCells,
					MinHeight = ExtendedMinCells,
					Content = Extended(state, options, padding)
				}
			]
		};

		return backgroundColor is { } background
			? new UiStack
			{
				Key = "gamePerformanceBackground", Background = background, Children = [responsive with { Fill = true }]
			}
			: responsive;
	}

	private static UiLayer Compact(
		UiState<GamePerformanceViewState> state,
		GamePerformanceWidgetOptions options,
		UiSize padding)
	{
		var primary = options.Metrics[0];
		var content = new UiStack
		{
			Key = "compactContent",
			Direction = UiComponentDirections.Vertical,
			Padding = padding,
			Gap = _gap,
			Children =
			[
				Header(state, "compactHeader"),
				new UiTextRun
				{
					Key = "primaryValue",
					Text = UiText.Optional(() => state.Value.HasGame ? state.Value.Value(primary) : Strings.NoValue()),
					Size = _valueText,
					MinSize = _text,
					Weight = UiComponentTextWeights.SemiBold,
					Role = UiComponentTextRoles.Primary,
					MaxLines = 1
				},
				.. PrimaryLabel(primary)
			]
		};

		return new UiLayer
		{
			Key = "compact",
			Fallback = content,
			Children =
			[
				Chart("compactChart", state, FpsColor, true, 0.62),
				content
			]
		};
	}

	private static IEnumerable<UiTextRun> PrimaryLabel(string primary)
	{
		if (primary == GamePerformanceMetric.Fps)
		{
			return [];
		}

		return
		[
			new UiTextRun
			{
				Key = "primaryLabel",
				Text = GamePerformanceViewStateResolver.Label(primary),
				Size = _smallText,
				Role = UiComponentTextRoles.Muted,
				MaxLines = 1
			}
		];
	}

	private static UiStack Extended(
		UiState<GamePerformanceViewState> state,
		GamePerformanceWidgetOptions options,
		UiSize padding)
	{
		return new UiStack
		{
			Key = "extended",
			Direction = UiComponentDirections.Vertical,
			Children =
			[
				new UiStack
				{
					Key = "summary",
					Direction = UiComponentDirections.Vertical,
					Padding = padding,
					Gap = _gap,
					Children =
					[
						Header(state, "extendedHeader"),
						new UiStack
						{
							Key = "metrics",
							Direction = UiComponentDirections.Vertical,
							Gap = _gap,
							Children = [.. MetricRows(state, options.Metrics)]
						}
					]
				},
				new UiStack
				{
					Key = "charts",
					Direction = UiComponentDirections.Vertical,
					Gap = _gap,
					Fill = true,
					Children =
					[
						ChartPanel("fpsPanel", state, Strings.Metric.Fps(), FpsColor, true, padding),
						ChartPanel("frameTimePanel",
							state,
							Strings.Metric.FrameTimeMax(),
							FrameTimeColor,
							false,
							padding)
					]
				}
			]
		};
	}

	private static UiStack Header(UiState<GamePerformanceViewState> state, string key)
	{
		return new UiStack
		{
			Key = key,
			Direction = UiComponentDirections.Horizontal,
			Align = UiComponentAlignments.Center,
			Gap = _gap,
			Children =
			[
				new UiWhen
				{
					Key = "iconGate",
					Condition = () => state.Value.Icon is not null,
					Content = () => new UiImage
					{
						Key = "icon",
						Source = UiValue.Optional(() => Image(state.Value.Icon)),
						Size = _icon,
						MainSize = _icon
					}
				},
				new UiTextRun
				{
					Key = "title",
					Text = UiText.Optional(() => state.Value.Title),
					Size = _titleText,
					MinSize = _text,
					Weight = UiComponentTextWeights.SemiBold,
					Role = UiComponentTextRoles.Primary,
					MaxLines = 1,
					Fill = true
				}
			]
		};
	}

	private static IEnumerable<UiStack> MetricRows(
		UiState<GamePerformanceViewState> state,
		IReadOnlyList<string> metrics)
	{
		var columns = metrics.Count >= 6 ? 3 : 2;
		return metrics.Chunk(columns)
			.Select((row, index) => new UiStack
			{
				Key = "metricRow" + index,
				Direction = UiComponentDirections.Horizontal,
				Gap = _gap,
				Children =
				[
					.. row.Select(metric => Tile(state, metric)),
					.. Enumerable.Range(0, columns - row.Length)
						.Select(filler => new UiStack { Key = "metricFiller" + filler, Fill = true })
				]
			});
	}

	private static UiStack Tile(UiState<GamePerformanceViewState> state, string metric)
	{
		return new UiStack
		{
			Key = "metric-" + metric,
			Direction = UiComponentDirections.Vertical,
			Fill = true,
			Children =
			[
				new UiTextRun
				{
					Key = "label",
					Text = GamePerformanceViewStateResolver.TileLabel(metric),
					Size = _smallText,
					Role = UiComponentTextRoles.Muted,
					MaxLines = 1
				},
				new UiTextRun
				{
					Key = "value",
					Text = UiText.Optional(() => state.Value.Value(metric)),
					Size = _tileValueText,
					MinSize = _smallText,
					Weight = UiComponentTextWeights.SemiBold,
					Role = UiComponentTextRoles.Primary,
					MaxLines = 1
				}
			]
		};
	}

	private static UiLayer ChartPanel(
		string key,
		UiState<GamePerformanceViewState> state,
		LocalizedText caption,
		string color,
		bool fps,
		UiSize padding)
	{
		var label = new UiStack
		{
			Key = key + "Label",
			Direction = UiComponentDirections.Vertical,
			Padding = padding,
			Children =
			[
				new UiTextRun
				{
					Key = key + "Caption",
					Text = caption,
					Size = _smallText,
					Role = UiComponentTextRoles.Muted,
					MaxLines = 1
				}
			]
		};

		return new UiLayer
		{
			Key = key,
			Fill = true,
			Fallback = label,
			Children = [Chart(key + "Chart", state, color, fps, PanelPlotTop), label]
		};
	}

	private static UiWhen Chart(
		string key,
		UiState<GamePerformanceViewState> state,
		string color,
		bool fps,
		double plotTop)
	{
		return new UiWhen
		{
			Key = key + "Gate",
			Condition = () => fps ? state.Value.HasFpsChart : state.Value.HasFrameTimeChart,
			Content = () => new UiChart
			{
				Key = key,
				Points = UiValue.From(() => fps ? state.Value.FpsPoints : state.Value.FrameTimePoints),
				Color = color,
				PlotTop = plotTop,
				Thickness = UiSize.Capped(2d / UiLength.Cell, 2.5),
				Fallback = new UiTextRun { Key = key + "Fallback", Text = UiText.Of(string.Empty) }
			}
		};
	}

	private static UiValue<UiResource> Image(UiResource? resource)
	{
		return resource is null ? UiValue.None<UiResource>() : resource;
	}
}
