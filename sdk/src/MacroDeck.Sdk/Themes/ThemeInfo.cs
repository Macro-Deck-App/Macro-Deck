namespace MacroDeck.Sdk.Themes;

/// <summary>The theme in use, with the user's own accent colour and font already applied.</summary>
public sealed record ThemeInfo
{
	/// <summary>The id of the theme, for example <c>macro-deck-3</c>. Prefer the values: a user can edit a theme.</summary>
	public required string Id { get; init; }

	public required string Name { get; init; }

	/// <summary>
	/// The mode set in Macro Deck. A web client can choose its own, and one view can be shown on several devices, so
	/// this is not necessarily the mode a device shows.
	/// </summary>
	public ThemeMode Mode { get; init; }

	/// <summary>The accent colour as <c>#rrggbb</c>.</summary>
	public required string AccentColor { get; init; }

	/// <summary>The font family Macro Deck uses, or an empty string for its default font.</summary>
	public string FontFamily { get; init; } = string.Empty;

	/// <summary>The dark colours, or <c>null</c> when the theme has only a light mode.</summary>
	public ThemePalette? Dark { get; init; }

	/// <summary>The light colours, or <c>null</c> when the theme has only a dark mode.</summary>
	public ThemePalette? Light { get; init; }

	/// <summary>Sizes and weights by <see cref="ThemeMetricNames" />.</summary>
	public IReadOnlyDictionary<string, double> Metrics { get; init; } = new Dictionary<string, double>();

	/// <summary>Layout options by <see cref="ThemeLayoutNames" />.</summary>
	public IReadOnlyDictionary<string, string> Layout { get; init; } = new Dictionary<string, string>();

	/// <summary>
	/// Whether <see cref="Palette" /> is the dark one. <see cref="ThemeMode.System" /> counts as dark, as on a device
	/// key, and a theme with a single mode always uses that one.
	/// </summary>
	public bool IsDark => Light is null || Dark is not null && Mode != ThemeMode.Light;

	/// <summary>The colours of the mode <see cref="IsDark" /> names.</summary>
	public ThemePalette Palette => (IsDark ? Dark : Light) ?? _noColors;

	private static readonly ThemePalette _noColors = new() { Colors = new Dictionary<string, string>() };
}
