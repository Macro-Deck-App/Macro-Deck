namespace MacroDeckHost.Application.Themes;

public static class ThemeModes
{
	public const string Dark = "dark";
	public const string Light = "light";

	public static IReadOnlyList<string> All { get; } = [Dark, Light];
}

public static class ThemeLayoutTraits
{
	public const string Navigation = "navigation";
	public const string NavigationSelection = "navigationSelection";
	public const string ListSelection = "listSelection";
	public const string Folders = "folders";
	public const string EmptyTiles = "emptyTiles";
	public const string Solid = "solid";

	public static IReadOnlyDictionary<string, IReadOnlyList<string>> All { get; } =
		new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
		{
			[Navigation] = ["collapsible", "rail"],
			[NavigationSelection] = ["tinted", "bar", Solid, "marked"],
			[ListSelection] = ["tinted", Solid, "marked"],
			[Folders] = ["end", "start"],
			[EmptyTiles] = ["subtle", Solid],
			["switches"] = ["classic", "filled", "outlined"],
			["fields"] = ["outlined", "underlined", "glow"],
			["buttons"] = ["flat", "raised"],
			["segments"] = ["accent", "raised"]
		};
}
