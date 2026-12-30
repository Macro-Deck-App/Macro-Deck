using System.Globalization;
using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Infrastructure.Rendering;

internal static class ThemeRenderTokens
{
	private static readonly IReadOnlyDictionary<string, string> _colors = new Dictionary<string, string>
	{
		["background.primary"] = "--color-bg-primary",
		["background.secondary"] = "--color-bg-secondary",
		["background.tertiary"] = "--color-bg-tertiary",
		["background.elevated"] = "--color-bg-elevated",
		["background.tile"] = "--color-bg-tile",
		["border.default"] = "--color-border",
		["border.light"] = "--color-border-light",
		["text.primary"] = "--color-text-primary",
		["text.secondary"] = "--color-text-secondary",
		["text.muted"] = "--color-text-muted"
	};

	private static readonly IReadOnlyDictionary<string, string> _pixels = new Dictionary<string, string>
	{
		["space.2"] = "--space-2",
		["space.3"] = "--space-3",
		["space.4"] = "--space-4",
		["text.small"] = "--text-sm",
		["text.base"] = "--text-base"
	};

	public static IReadOnlyDictionary<string, string> Of(ResolvedTheme theme, string mode)
	{
		var variant = theme.Variants[mode];
		var tokens = _colors.ToDictionary(pair => pair.Value, pair => ColorText(variant.Colors[pair.Key]));
		foreach (var (metric, token) in _pixels)
		{
			tokens[token] = $"{NumberText(theme.Metrics[metric])}px";
		}

		tokens["--leading-normal"] = NumberText(theme.Metrics["lineHeight.normal"]);
		return tokens;
	}

	private static string ColorText(ThemeColor color)
	{
		if (color.Opacity >= 1)
		{
			return color.Color;
		}

		var channels = Convert.FromHexString(color.Color.AsSpan(1));
		return $"rgba({channels[0]}, {channels[1]}, {channels[2]}, {NumberText(color.Opacity)})";
	}

	private static string NumberText(double value)
	{
		return value.ToString("0.####", CultureInfo.InvariantCulture);
	}
}
