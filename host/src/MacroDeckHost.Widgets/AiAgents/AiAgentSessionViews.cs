using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Localization;
using static MacroDeckHost.Widgets.AiAgents.AiAgentWidgetParts;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.AiAgents;

namespace MacroDeckHost.Widgets.AiAgents;

internal static class AiAgentOverviewView
{
	private const double RowHeight = 27;

	private const double RowGap = 6;

	public static UiElement Build(
		UiState<AiAgentOverviewState> state,
		AiAgentOverviewSettings settings,
		UiResource icon,
		int cornerRadius,
		Action<AiAgentRow>? open)
	{
		ArgumentNullException.ThrowIfNull(state);
		ArgumentNullException.ThrowIfNull(settings);

		return new UiStack
		{
			Key = "overview",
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
						Default = Layout(state, icon, open, false),
						Variants =
						[
							new UiResponsiveVariant { MinWidth = 1.5, Content = Layout(state, icon, open, true) }
						]
					}
				}
			]
		};
	}

	private static UiStack Layout(
		UiState<AiAgentOverviewState> state,
		UiResource icon,
		Action<AiAgentRow>? open,
		bool wide)
	{
		return new UiStack
		{
			Key = wide ? "wide" : "narrow",
			Direction = UiComponentDirections.Vertical,
			Gap = Px(7),
			Children =
			[
				Header(state, icon, wide),
				Rows<AiAgentRow>("rows",
					wide ? [6, 4, 3, 2, 1] : [4, 3, 2, 1],
					RowHeight,
					RowGap,
					() => state.Value.Rows,
					row => row.Key,
					row => Row(row, open, wide)),
				new UiWhen
				{
					Key = "moreGate",
					Condition = () => state.Value.HasMoreRequests,
					Content = () => new UiTextRun
					{
						Key = "more",
						Text = Strings.MoreRequests(),
						Size = Px(9.5),
						Color = AiAgentText.AttentionColor,
						Wrap = true,
						MaxLines = 2
					}
				}
			]
		};
	}

	private static UiStack Header(UiState<AiAgentOverviewState> state, UiResource icon, bool wide)
	{
		return new UiStack
		{
			Key = "header",
			Direction = UiComponentDirections.Horizontal,
			Align = UiComponentAlignments.Center,
			MainSize = Px(16),
			Gap = Px(5),
			Children =
			[
				new UiImage { Key = "icon", Source = icon, Size = Px(14), MainSize = Px(14) },
				new UiTextRun
				{
					Key = "title",
					Text = AppStrings.Integrations.AiAgents.Name(),
					Size = Px(wide ? 13 : 11),
					Weight = UiComponentTextWeights.Bold,
					Role = UiComponentTextRoles.Primary,
					MaxLines = 1,
					Fill = true
				},
				new UiWhen
				{
					Key = "badgeGate",
					Condition = () => state.Value.Requests > 0,
					Content = () => new UiModifier
					{
						Key = "badgeFace",
						Radius = Px(8),
						AccessibilityLabel = UiText.Optional(() => Strings.OpenRequests(state.Value.Requests)),
						Child = new UiStack
						{
							Key = "badge",
							Direction = UiComponentDirections.Horizontal,
							Justify = UiComponentJustify.Center,
							Align = UiComponentAlignments.Center,
							Background = AiAgentText.AttentionColor,
							MainSize = Px(22),
							Children =
							[
								new UiTextRun
								{
									Key = "count",
									Text = UiText.From(() => state.Value.Requests.ToString(
										System.Globalization.CultureInfo.InvariantCulture)),
									Size = Px(10.5),
									Weight = UiComponentTextWeights.SemiBold,
									Color = OnAccentColor,
									Align = UiComponentAlignments.Center,
									MaxLines = 1,
									Shadow = false
								}
							]
						}
					}
				}
			]
		};
	}

	private static UiStack Row(AiAgentRow row, Action<AiAgentRow>? open, bool wide)
	{
		return new UiStack
		{
			Key = row.Key,
			Direction = UiComponentDirections.Horizontal,
			Align = UiComponentAlignments.Center,
			MainSize = Px(RowHeight),
			Gap = Px(6),
			Events = open is null ? [] : [UiEventHandler.On(UiComponentEvents.Press, () => open(row))],
			Children =
			[
				new UiShape
				{
					Key = "dot",
					Shape = UiComponentShapes.Circle,
					Color = row.Color,
					MainSize = Px(7)
				},
				.. row.Icon is { } icon
					? [new UiImage { Key = "icon", Source = icon, Size = Px(14), MainSize = Px(14) }]
					: Array.Empty<UiElement>(),
				new UiStack
				{
					Key = "text",
					Direction = UiComponentDirections.Vertical,
					Justify = UiComponentJustify.Center,
					Fill = true,
					Gap = Px(2),
					Children =
					[
						new UiTextRun
						{
							Key = "title",
							Text = row.Title,
							Size = Px(wide ? 12.5 : 11.5),
							Weight = UiComponentTextWeights.SemiBold,
							Role = UiComponentTextRoles.Primary,
							MaxLines = 1
						},
						new UiTextRun
						{
							Key = "detail",
							Text = row.Detail,
							Size = Px(wide ? 10.5 : 9.5),
							Role = UiComponentTextRoles.Secondary,
							Color = row.Requests > 0
								? UiValue.Of(AiAgentText.AttentionColor)
								: UiValue.None<string>(),
							MaxLines = 1
						}
					]
				},
				.. wide && !row.Time.IsEmpty
					?
					[
						new UiTextRun
						{
							Key = "time",
							Text = row.Time.Text,
							Size = Px(10),
							Role = UiComponentTextRoles.Secondary,
							Align = UiComponentAlignments.End,
							MaxLines = 1,
							Digits = row.Time.Digits
						}
					]
					: Array.Empty<UiElement>()
			]
		};
	}
}

internal static class AiAgentSessionView
{
	public static UiElement Build(
		UiState<AiAgentSessionState> state,
		AiAgentSessionSettings settings,
		UiResource icon,
		int cornerRadius,
		Action? open,
		Action? next)
	{
		ArgumentNullException.ThrowIfNull(state);
		ArgumentNullException.ThrowIfNull(settings);

		return new UiStack
		{
			Key = "session",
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
					Key = "sessionGate",
					Condition = () => state.Value.Row is not null,
					Content = () => new UiStack
					{
						Key = "content",
						Direction = UiComponentDirections.Vertical,
						Fill = true,
						Gap = Px(4),
						Children = [Main(state, open), Footer(state, next)]
					}
				}
			]
		};
	}

	private static UiStack Main(UiState<AiAgentSessionState> state, Action? open)
	{
		return new UiStack
		{
			Key = "main",
			Direction = UiComponentDirections.Vertical,
			Fill = true,
			Gap = Px(4),
			Events = open is null ? [] : [UiEventHandler.On(UiComponentEvents.Press, open)],
			Children =
			[
				new UiStack
				{
					Key = "statusRow",
					Direction = UiComponentDirections.Horizontal,
					Align = UiComponentAlignments.Center,
					MainSize = Px(14),
					Gap = Px(5),
					Children =
					[
						new UiShape
						{
							Key = "dot",
							Shape = UiComponentShapes.Circle,
							Color = UiValue.Optional(() => state.Value.Row is { } row
								? UiValue.Of(row.Color)
								: UiValue.None<string>()),
							MainSize = Px(8)
						},
						new UiTextRun
						{
							Key = "status",
							Text = UiText.Optional(() => state.Value.Status),
							Size = Px(10.5),
							Weight = UiComponentTextWeights.Medium,
							Role = UiComponentTextRoles.Secondary,
							MaxLines = 1,
							Fill = true
						}
					]
				},
				new UiTextRun
				{
					Key = "title",
					Text = UiText.Optional(() => state.Value.Row?.Title ?? default),
					Size = Px(14),
					Weight = UiComponentTextWeights.Bold,
					Role = UiComponentTextRoles.Primary,
					Wrap = true,
					MaxLines = 2
				},
				new UiTextRun
				{
					Key = "detail",
					Text = UiText.Optional(() => state.Value.Detail),
					Size = Px(11),
					Role = UiComponentTextRoles.Secondary,
					Color = UiValue.Optional(() => state.Value.Row?.Requests > 0
						? UiValue.Of(AiAgentText.AttentionColor)
						: UiValue.None<string>()),
					Wrap = true,
					MaxLines = 2
				}
			]
		};
	}

	private static UiStack Footer(UiState<AiAgentSessionState> state, Action? next)
	{
		return new UiStack
		{
			Key = "footer",
			Direction = UiComponentDirections.Horizontal,
			Align = UiComponentAlignments.Center,
			MainSize = Px(18),
			Gap = Px(4),
			Children =
			[
				new UiWhen
				{
					Key = "iconGate",
					Condition = () => state.Value.Row?.Icon is not null,
					Content = () => new UiImage
					{
						Key = "icon",
						Source = UiValue.From(() => state.Value.Row!.Icon!),
						Size = Px(12),
						MainSize = Px(12)
					}
				},
				new UiTextRun
				{
					Key = "source",
					Text = UiText.Optional(() => state.Value.Source),
					Size = Px(10),
					Role = UiComponentTextRoles.Secondary,
					MaxLines = 1,
					Fill = true
				},
				new UiWhen
				{
					Key = "stepGate",
					Condition = () => state.Value.Count > 1,
					Content = () => new UiModifier
					{
						Key = "nextState",
						AccessibilityLabel = Strings.NextSession(),
						Child = new UiStack
						{
							Key = "next",
							Direction = UiComponentDirections.Horizontal,
							Justify = UiComponentJustify.End,
							Align = UiComponentAlignments.Center,
							MainSize = Px(38),
							Gap = Px(2),
							Events = next is null ? [] : [UiEventHandler.On(UiComponentEvents.Press, next)],
							Children =
							[
								new UiTextRun
								{
									Key = "position",
									Text = UiText.From(() => $"{state.Value.Index + 1}/{state.Value.Count}"),
									Size = Px(10),
									Role = UiComponentTextRoles.Secondary,
									MaxLines = 1
								},
								new UiIcon
								{
									Key = "chevron",
									Icon = UiIcons.ChevronRight,
									Size = Px(13),
									MainSize = Px(13),
									Role = UiComponentTextRoles.Secondary
								}
							]
						}
					}
				}
			]
		};
	}
}
