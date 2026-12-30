using System.Globalization;

namespace MacroDeckHost.Application.Themes;

public readonly record struct ThemeColor(string Color, double Opacity = 1)
{
	public ThemeColor Darken(double factor)
	{
		var channels = Convert.FromHexString(Color.AsSpan(1))
			.Select(channel => (int)Math.Round(channel * factor, MidpointRounding.AwayFromZero))
			.Select(channel => channel.ToString("x2", CultureInfo.InvariantCulture));
		return this with { Color = $"#{string.Concat(channels)}" };
	}
}

public sealed record ThemeShadowLayer(double X, double Y, double Blur, double Spread, ThemeColor Color);

public sealed record ThemeVariant(
	IReadOnlyDictionary<string, ThemeColor> Colors,
	IReadOnlyDictionary<string, IReadOnlyList<ThemeShadowLayer>> Elevation,
	IReadOnlyDictionary<string, ThemeImage> Images);

public sealed record ThemeTypography(IReadOnlyList<string> FontFamilies);

public sealed record ResolvedTheme(
	int SchemaVersion,
	string Id,
	string Name,
	string Author,
	string Version,
	string Description,
	IReadOnlyList<string> Modes,
	IReadOnlyDictionary<string, string> Layout,
	ThemeTypography Typography,
	IReadOnlyDictionary<string, ThemeColor> Accent,
	IReadOnlyDictionary<string, double> Metrics,
	IReadOnlyDictionary<string, string> Icons,
	IReadOnlyDictionary<string, ThemeVariant> Variants)
{
	public string AccentColor()
	{
		return Accent[ThemeTokens.AccentDefault].Color;
	}

	// A device key has no colour scheme of its own, so following the system means dark.
	public string ModeWithoutSystemScheme(string wanted)
	{
		var mode = string.Equals(wanted, ThemeModes.Light, StringComparison.OrdinalIgnoreCase)
			? ThemeModes.Light
			: ThemeModes.Dark;
		return Variants.ContainsKey(mode) ? mode : Modes[0];
	}
}
