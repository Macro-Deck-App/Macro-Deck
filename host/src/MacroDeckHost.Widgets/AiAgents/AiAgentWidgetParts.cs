using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Resources;

namespace MacroDeckHost.Widgets.AiAgents;

internal static class AiAgentWidgetParts
{
	public const string OnAccentColor = "#ffffff";

	private const double FullSizeBasis = 96;

	private const double FitSlack = 0.5;

	public static UiLength Px(double px)
	{
		return UiLength.Capped(px / FullSizeBasis, px);
	}

	// One plain stack per row count instead of a layer: in a layer the later rows cover the earlier ones
	// and take their presses.
	public static UiResponsive Rows<TRow>(
		string key,
		IReadOnlyList<int> counts,
		double rowHeight,
		double gap,
		Func<IReadOnlyList<TRow>> rows,
		Func<TRow, string> keyOf,
		Func<TRow, UiElement> build)
	{
		return new UiResponsive
		{
			Key = key,
			Fill = true,
			Default = Rows(1),
			Variants =
			[
				.. counts.Where(count => count > 1)
					.Select(count => new UiResponsiveVariant
					{
						MinHeight = (count * rowHeight + (count - 1) * gap - FitSlack) / UiLength.Cell,
						Content = Rows(count)
					})
			]
		};

		UiStack Rows(int count)
		{
			return new UiStack
			{
				Key = "r" + count,
				Direction = UiComponentDirections.Vertical,
				Gap = Px(gap),
				Children =
				[
					new UiRepeat<TRow>
					{
						Key = "items",
						Items = UiValue.From<IReadOnlyList<TRow>>(() => [.. rows().Take(count)]),
						KeySelector = keyOf,
						Template = (row, _) => build(row)
					}
				]
			};
		}
	}

	public static UiStack Notice(UiResource icon, Func<LocalizedText> text)
	{
		return new UiStack
		{
			Key = "notice",
			Direction = UiComponentDirections.Vertical,
			Justify = UiComponentJustify.Center,
			Align = UiComponentAlignments.Center,
			Fill = true,
			Gap = Px(6),
			Children =
			[
				new UiImage { Key = "icon", Source = icon, Size = UiSize.Capped(0.24, 40) },
				new UiTextRun
				{
					Key = "text",
					Text = UiText.Optional(() => text()),
					Size = Px(12),
					Weight = UiComponentTextWeights.Medium,
					Role = UiComponentTextRoles.Secondary,
					Align = UiComponentAlignments.Center,
					Wrap = true,
					MaxLines = 3
				}
			]
		};
	}
}
