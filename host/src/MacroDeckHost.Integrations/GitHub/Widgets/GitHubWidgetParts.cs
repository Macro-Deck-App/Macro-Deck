using System.Globalization;
using System.Text;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubTier(string Key, double? MinWidth, double? MinHeight, Func<UiElement> Content);

internal sealed record GitHubRow(
	string Key,
	string? Leading,
	string Title,
	string? Detail,
	string? Color,
	Uri? Url);

internal static class GitHubWidgetParts
{
	public static UiResponsive Tiered(string key, Func<UiElement> small, params GitHubTier[] tiers)
	{
		return new UiResponsive
		{
			Key = key,
			Fill = true,
			Default = Tier("small", small),
			Variants =
			[
				.. tiers.Select(tier => new UiResponsiveVariant
				{
					MinWidth = tier.MinWidth,
					MinHeight = tier.MinHeight,
					Content = Tier(tier.Key, tier.Content)
				})
			]
		};
	}

	public static UiStack Counter(
		string key,
		Func<string> value,
		Func<UiText> label,
		Func<string?> color,
		Func<UiEventOutcome>? press = null)
	{
		return new UiStack
		{
			Key = key,
			Direction = UiComponentDirections.Vertical,
			Justify = UiComponentJustify.Center,
			Align = UiComponentAlignments.Center,
			Fill = true,
			Events = press is null ? [] : [UiEventHandler.On(UiComponentEvents.Press, _ => press())],
			Children =
			[
				new UiTextRun
				{
					Key = "value",
					Text = UiText.From(value),
					Size = GitHubWidgetStyle.CountText,
					MinSize = GitHubWidgetStyle.TitleText,
					Weight = UiComponentTextWeights.Bold,
					Color = UiValue.From(() => color() ?? string.Empty),
					Align = UiComponentAlignments.Center,
					MaxLines = 1
				},
				new UiTextRun
				{
					Key = "label",
					Text = UiText.Optional(label),
					Size = GitHubWidgetStyle.SmallText,
					Role = UiComponentTextRoles.Muted,
					Align = UiComponentAlignments.Center,
					MaxLines = 1
				}
			]
		};
	}

	public static UiStack Rows(
		string key,
		Func<IReadOnlyList<GitHubRow>> rows,
		int maximum,
		Func<UiText> empty,
		Func<Uri?, UiEventOutcome> open)
	{
		return new UiStack
		{
			Key = key,
			Direction = UiComponentDirections.Vertical,
			Gap = GitHubWidgetStyle.RowGap,
			Fill = true,
			Children =
			[
				new UiWhen
				{
					Key = "emptyGate",
					Condition = () => rows().Count == 0,
					Content = () => new UiTextRun
					{
						Key = "empty",
						Text = UiText.Optional(empty),
						Size = GitHubWidgetStyle.Text,
						Role = UiComponentTextRoles.Muted,
						MaxLines = 2
					}
				},
				new UiRepeat<GitHubRow>
				{
					Key = "items",
					Items = UiValue.From<IReadOnlyList<GitHubRow>>(() => [.. rows().Take(maximum)]),
					KeySelector = row => NodeKey(row.Key),
					Template = (row, _) => Row(NodeKey(row.Key), rows, open)
				}
			]
		};
	}

	public static UiRangeBar Bar(string key, Func<double> fraction, Func<string> color)
	{
		return new UiRangeBar
		{
			Key = key,
			Thickness = UiSize.FromBasis(0.03, 0.35),
			Start = 0d,
			End = UiValue.From(() => Math.Clamp(fraction(), 0, 1)),
			StartColor = UiValue.From(color),
			EndColor = UiValue.From(color)
		};
	}

	public static UiModifier Cell(string key, Func<string> color)
	{
		return new UiModifier
		{
			Key = key,
			Radius = GitHubWidgetStyle.CellGap,
			Fill = true,
			Child = new UiShape
			{
				Key = "shape",
				Shape = UiComponentShapes.RoundedRectangle,
				CornerRadius = GitHubWidgetStyle.CellGap,
				Color = UiValue.From(color)
			}
		};
	}

	public static string NodeKey(string value)
	{
		var key = new StringBuilder("k");
		foreach (var character in value)
		{
			if (char.IsAsciiLetterOrDigit(character) || character == '-')
			{
				key.Append(character);
			}
			else
			{
				key.Append('_').Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
			}
		}

		return key.ToString();
	}

	// A responsive variant may not set Fill itself, so a filling part sits in a plain stack that the variant spans.
	private static UiStack Tier(string key, Func<UiElement> content)
	{
		return new UiStack { Key = key, Direction = UiComponentDirections.Vertical, Children = [content()] };
	}

	private static UiStack Row(string key, Func<IReadOnlyList<GitHubRow>> rows, Func<Uri?, UiEventOutcome> open)
	{
		GitHubRow? Find()
		{
			return rows().FirstOrDefault(row => string.Equals(NodeKey(row.Key), key, StringComparison.Ordinal));
		}

		return new UiStack
		{
			Key = key,
			Direction = UiComponentDirections.Horizontal,
			Align = UiComponentAlignments.Center,
			Gap = GitHubWidgetStyle.Gap,
			Events = [UiEventHandler.On(UiComponentEvents.Press, _ => open(Find()?.Url))],
			Children =
			[
				GitHubWidgetFrame.Dot("dot", () => Find()?.Color),
				new UiTextRun
				{
					Key = "leading",
					Text = UiText.From(() => Find()?.Leading),
					Size = GitHubWidgetStyle.SmallText,
					Weight = UiComponentTextWeights.Medium,
					Role = UiComponentTextRoles.Muted,
					MaxLines = 1,
					Digits = UiValue.From(() => GitHubWidgetStyle.Reserve(Find()?.Leading))
				},
				new UiStack
				{
					Key = "content",
					Direction = UiComponentDirections.Vertical,
					Fill = true,
					Children =
					[
						new UiTextRun
						{
							Key = "title",
							Text = UiText.From(() => Find()?.Title),
							Size = GitHubWidgetStyle.Text,
							MinSize = GitHubWidgetStyle.SmallText,
							Role = UiComponentTextRoles.Primary,
							MaxLines = 1
						},
						new UiWhen
						{
							Key = "detailGate",
							Condition = () => Find()?.Detail is { Length: > 0 },
							Content = () => new UiTextRun
							{
								Key = "detail",
								Text = UiText.From(() => Find()?.Detail),
								Size = GitHubWidgetStyle.SmallText,
								Role = UiComponentTextRoles.Muted,
								MaxLines = 1
							}
						}
					]
				}
			]
		};
	}
}
