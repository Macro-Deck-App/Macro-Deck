using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Runtime;
using static MacroDeckHost.Widgets.AiAgents.AiAgentWidgetParts;

namespace MacroDeckHost.Widgets.AiAgents;

internal static class AiAgentUsageView
{
	private const double NarrowHeight = 24;

	private const double WideHeight = 37;

	public static UiElement Build(
		UiState<AiAgentUsageState> state,
		AiAgentUsageSettings settings,
		UiResource icon,
		int cornerRadius)
	{
		ArgumentNullException.ThrowIfNull(state);
		ArgumentNullException.ThrowIfNull(settings);

		return new UiStack
		{
			Key = "usage",
			Direction = UiComponentDirections.Vertical,
			Padding = WidgetSafeArea.For(cornerRadius),
			Background = settings.BackgroundColor is { } background ? UiValue.Of(background) : UiValue.None<string>(),
			Children =
			[
				new UiWhen
				{
					Key = "noticeGate",
					Condition = () => state.Value.Rows.Count == 0,
					Content = () => Notice(icon, () => state.Value.Notice)
				},
				new UiWhen
				{
					Key = "rowsGate",
					Condition = () => state.Value.Rows.Count > 0,
					Content = () => new UiResponsive
					{
						Key = "layout",
						Fill = true,
						Default = Layout(state, false),
						Variants = [new UiResponsiveVariant { MinWidth = 1.5, Content = Layout(state, true) }]
					}
				}
			]
		};
	}

	private static UiStack Layout(UiState<AiAgentUsageState> state, bool wide)
	{
		return new UiStack
		{
			Key = wide ? "wide" : "narrow",
			Direction = UiComponentDirections.Vertical,
			Children =
			[
				Rows<AiAgentLimitRow>("rows",
					wide ? [6, 4, 3, 2, 1] : [4, 3, 2, 1],
					wide ? WideHeight : NarrowHeight,
					8,
					() => state.Value.Rows,
					row => row.Key,
					row => Row(row, wide))
			]
		};
	}

	private static UiStack Row(AiAgentLimitRow row, bool wide)
	{
		var percent = wide ? row.Percent : row.ShortPercent;
		var amount = Text("value", percent.IsEmpty ? row.Amount : percent, wide ? 11.5 : 10);

		return new UiStack
		{
			Key = row.Key,
			Direction = UiComponentDirections.Vertical,
			MainSize = Px(wide ? WideHeight : NarrowHeight),
			Gap = Px(3),
			Children =
			[
				new UiStack
				{
					Key = "line",
					Direction = UiComponentDirections.Horizontal,
					Justify = UiComponentJustify.SpaceBetween,
					Align = UiComponentAlignments.End,
					MainSize = Px(wide ? 14 : 13),
					Gap = Px(5),
					Children =
					[
						new UiTextRun
						{
							Key = "name",
							Text = row.Name,
							Size = Px(wide ? 12 : 10.5),
							Weight = UiComponentTextWeights.SemiBold,
							Role = UiComponentTextRoles.Primary,
							MaxLines = 1
						},
						.. !wide && row.Source.Length > 0
							? [Text("source", row.Source, 9.5)]
							: Array.Empty<UiElement>(),
						amount
					]
				},
				.. row.Level is { } level ? [Bar("bar", level, row.Color, 5)] : Array.Empty<UiElement>(),
				.. wide
					?
					[
						new UiStack
						{
							Key = "details",
							Direction = UiComponentDirections.Horizontal,
							Justify = UiComponentJustify.SpaceBetween,
							MainSize = Px(12),
							Gap = Px(5),
							Children =
							[
								Text("left",
									row.Source.Length > 0 ? row.Source :
									row.Percent.IsEmpty ? default : row.Amount,
									9.5),
								.. row.Updated.IsEmpty
									? Array.Empty<UiElement>()
									: [Text("updated", row.Updated, 9.5)],
								Text("resets", row.Resets, 9.5)
							]
						}
					]
					: Array.Empty<UiElement>()
			]
		};
	}

	public static UiTextRun Text(string key, LocalizedText text, double size)
	{
		return new UiTextRun
		{
			Key = key,
			Text = text,
			Size = Px(size),
			Role = UiComponentTextRoles.Secondary,
			MaxLines = 1
		};
	}

	public static UiRangeBar Bar(string key, UiValue<double> level, UiValue<string> color, double thickness)
	{
		return new UiRangeBar
		{
			Key = key,
			Thickness = Px(thickness),
			MainSize = Px(thickness),
			Start = 0d,
			End = level,
			StartColor = color,
			EndColor = color
		};
	}
}

internal static class AiAgentUsageLimitView
{
	public static UiElement Build(
		UiState<AiAgentUsageLimitState> state,
		AiAgentUsageLimitSettings settings,
		UiResource icon,
		int cornerRadius)
	{
		ArgumentNullException.ThrowIfNull(state);
		ArgumentNullException.ThrowIfNull(settings);

		return new UiStack
		{
			Key = "usageLimit",
			Direction = UiComponentDirections.Vertical,
			Padding = WidgetSafeArea.For(cornerRadius),
			Background = settings.BackgroundColor is { } background ? UiValue.Of(background) : UiValue.None<string>(),
			Children =
			[
				new UiWhen
				{
					Key = "noticeGate",
					Condition = () => state.Value.Row is null,
					Content = () => Notice(icon, () => state.Value.Notice)
				},
				new UiWhen
				{
					Key = "ringGate",
					Condition = () => !settings.IsBar && state.Value.Row?.Level is not null,
					Content = () => Ring(state)
				},
				new UiWhen
				{
					Key = "barGate",
					Condition = () => state.Value.Row is { } row && (settings.IsBar || row.Level is null),
					Content = () => BarLayout(state)
				}
			]
		};
	}

	private static UiStack Ring(UiState<AiAgentUsageLimitState> state)
	{
		return new UiStack
		{
			Key = "ringLayout",
			Direction = UiComponentDirections.Vertical,
			Fill = true,
			Gap = Px(5),
			Children =
			[
				new UiLayer
				{
					Key = "ringBox",
					Fill = true,
					Children =
					[
						new UiGauge
						{
							Key = "ring",
							Fill = true,
							Thickness = 0.045,
							StartAngle = 0d,
							EndAngle = 360d,
							Level = UiValue.From(() => state.Value.Row?.Level ?? 0),
							LevelColor = UiValue.From(() => state.Value.Row?.Color ?? AiAgentText.AccentColor),
							Fallback = AiAgentUsageView.Bar("ringFallback",
								UiValue.From(() => state.Value.Row?.Level ?? 0),
								AiAgentText.AccentColor,
								5)
						},
						new UiStack
						{
							Key = "centre",
							Direction = UiComponentDirections.Vertical,
							Justify = UiComponentJustify.Center,
							Align = UiComponentAlignments.Center,
							Children =
							[
								Value(state,
									UiValue.From(() => Px(SourceOf(state).IsEmpty ? 17 : 13)),
									UiComponentAlignments.Center),
								Caption("caption", () => state.Value.Row?.Caption ?? default, 9)
							]
						}
					]
				},
				Caption("name", () => state.Value.Row?.Name ?? default, 11),
				SourceGate(state, 9, UiComponentAlignments.Center),
				Caption("resets", () => state.Value.Row?.Resets ?? default, 9)
			]
		};
	}

	private static UiStack BarLayout(UiState<AiAgentUsageLimitState> state)
	{
		return new UiStack
		{
			Key = "barLayout",
			Direction = UiComponentDirections.Vertical,
			Justify = UiComponentJustify.Center,
			Fill = true,
			Gap = Px(5),
			Children =
			[
				Line("name", () => state.Value.Row?.Name ?? default, 11.5),
				SourceGate(state, 10, UiComponentAlignments.Start),
				Value(state, UiValue.Of(Px(20)), UiComponentAlignments.Start),
				new UiWhen
				{
					Key = "levelGate",
					Condition = () => state.Value.Row?.Level is not null,
					Content = () => AiAgentUsageView.Bar("bar",
						UiValue.From(() => state.Value.Row?.Level ?? 0),
						UiValue.From(() => state.Value.Row?.Color ?? AiAgentText.AccentColor),
						7)
				},
				Line("detail",
					() => state.Value.Row is not { } row ? default
						: row.Percent.IsEmpty ? row.Unit
						: row.Amount.IsEmpty ? row.Caption
						: row.Amount,
					10),
				Line("resets", () => state.Value.Row?.Resets ?? default, 10)
			]
		};
	}

	private static UiTextRun Value(UiState<AiAgentUsageLimitState> state, UiValue<UiLength> size, string align)
	{
		return new UiTextRun
		{
			Key = "value",
			Text = UiText.Optional(() => state.Value.Row is not { } row
				? default
				: row.ShortPercent.IsEmpty
					? row.Number
					: row.ShortPercent),
			Size = size,
			Weight = UiComponentTextWeights.Bold,
			Role = UiComponentTextRoles.Primary,
			Align = align,
			MaxLines = 1
		};
	}

	private static UiWhen SourceGate(UiState<AiAgentUsageLimitState> state, double size, string align)
	{
		return new UiWhen
		{
			Key = "sourceGate",
			Condition = () => !SourceOf(state).IsEmpty,
			Content = () => Line("source", () => SourceOf(state), size) with { Align = align }
		};
	}

	private static LocalizedText SourceOf(UiState<AiAgentUsageLimitState> state)
	{
		return state.Value.Row is not { } row ? default : row.Updated.IsEmpty ? row.Source : row.Updated;
	}

	private static UiTextRun Caption(string key, Func<LocalizedText> text, double size)
	{
		return Line(key, text, size) with { Align = UiComponentAlignments.Center };
	}

	private static UiTextRun Line(string key, Func<LocalizedText> text, double size)
	{
		return new UiTextRun
		{
			Key = key,
			Text = UiText.Optional(() => text()),
			Size = Px(size),
			Role = UiComponentTextRoles.Secondary,
			MaxLines = 1
		};
	}
}
