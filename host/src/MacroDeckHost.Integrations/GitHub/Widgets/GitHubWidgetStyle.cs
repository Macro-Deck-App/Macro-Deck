using System.Globalization;
using MacroDeck.Ui.Components;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubWidgetStyle
{
	public const string Accent = "#2f81f7";

	public const string Open = "#3fb950";

	public const string Merged = "#a371f7";

	public const string Closed = "#f85149";

	public const string Pending = "#d29922";

	public const string Neutral = "#8b949e";

	public const string Draft = "#6e7681";

	public static readonly UiLength TitleText = UiLength.Capped(0.12, 14);

	public static readonly UiLength Text = UiLength.Capped(0.095, 11.5);

	public static readonly UiLength SmallText = UiLength.Capped(0.08, 9.5);

	public static readonly UiLength CountText = UiLength.Capped(0.3, 36);

	public static readonly UiLength StatText = UiLength.Capped(0.2, 24);

	public static readonly UiLength Logo = UiLength.Capped(0.16, 19);

	public static readonly UiLength Icon = UiLength.Capped(0.12, 14);

	public static readonly UiLength Dot = UiLength.Capped(0.06, 7);

	public static readonly UiLength Gap = UiLength.Capped(0.035, 4);

	public static readonly UiLength RowGap = UiLength.Capped(0.055, 7);

	public static readonly UiLength Spacing = UiLength.Capped(0.08, 10);

	public static readonly UiLength CellGap = UiLength.Capped(0.012, 2);

	public static readonly UiLength TwoLineHeader = UiLength.Capped(0.25, 29.5);

	// The layout does not measure text along a row, so a trailing time keeps a width that fits its longest translation.
	public static readonly UiLength TimeColumn = UiLength.Capped(0.8, 96);

	public static string AtLeast(long value, bool capped)
	{
		return capped ? Compact(value) + "+" : Compact(value);
	}

	// The layout does not measure text along a row, so a figure beside a filling text reserves its own digits.
	public static double Reserve(string? figure)
	{
		return figure is { Length: > 0 } ? figure.Length + 0.5 : 0;
	}

	public static string Compact(long value)
	{
		var magnitude = Math.Abs(value);
		return magnitude switch
		{
			>= 1_000_000 => (value / 1_000_000d).ToString("0.#", CultureInfo.InvariantCulture) + "M",
			>= 10_000 => (value / 1_000d).ToString("0", CultureInfo.InvariantCulture) + "k",
			>= 1_000 => (value / 1_000d).ToString("0.#", CultureInfo.InvariantCulture) + "k",
			_ => value.ToString(CultureInfo.InvariantCulture)
		};
	}

	public static string LabelColor(string? hex)
	{
		return hex is { Length: 6 } && hex.All(Uri.IsHexDigit) ? "#" + hex.ToLowerInvariant() : Neutral;
	}
}
