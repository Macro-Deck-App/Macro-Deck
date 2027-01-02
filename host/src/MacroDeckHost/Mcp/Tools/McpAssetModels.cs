using System.Text.Json;
using System.Text.Json.Serialization;
using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Mcp.Tools;

public sealed record McpIconReference(string Type, string Reference);

public sealed record McpIconPackItem(
	string Id,
	string Name,
	string? Description,
	string? Author,
	string? Version,
	bool ReadOnly,
	bool IsDefault,
	int IconCount);

public sealed record McpIconItem(
	string Id,
	string IconPackId,
	string Name,
	bool ReadOnly,
	string State,
	string? Error,
	bool IsAnimated,
	int? Width,
	int? Height,
	McpIconReference Reference);

public sealed record McpThemeItem(
	string Id,
	string Name,
	string Author,
	string Version,
	string? Description,
	bool BuiltIn,
	bool InUse,
	[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	string? StorePackageId = null,
	[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	JsonElement? Document = null,
	[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	ResolvedTheme? Resolved = null);

public sealed record McpThemeCatalog(
	IReadOnlyCollection<string> Colors,
	IReadOnlyDictionary<string, string> DerivedColors,
	IReadOnlyCollection<string> Accent,
	IReadOnlyCollection<string> Elevations,
	IReadOnlyDictionary<string, ThemeMetricRange> Metrics,
	IReadOnlyDictionary<string, IReadOnlyList<string>> Layout,
	IReadOnlyCollection<string> Icons,
	IReadOnlyList<string> ImageSlots,
	IReadOnlyList<string> ImageFits,
	IReadOnlyList<string> Modes,
	IReadOnlyList<string> BaseThemes,
	JsonElement Example)
{
	private const string ExampleDocument = """
										   {
										     "description": "A blue theme",
										     "author": "Me",
										     "version": "1.0.0",
										     "extends": "macro-deck-3",
										     "modes": ["dark", "light"],
										     "layout": { "navigation": "rail", "buttons": "raised" },
										     "typography": { "fontFamilies": ["Inter"] },
										     "accent": { "default": "#2F6FEC", "muted": { "color": "#2F6FEC", "opacity": 0.2 } },
										     "metrics": { "radius.medium": 10 },
										     "variants": {
										       "dark": {
										         "colors": { "background.primary": "#101418", "text.primary": "#FFFFFF" },
										         "elevation": {
										           "small": [{ "x": 0, "y": 1, "blur": 3, "spread": 0, "color": { "color": "#000000", "opacity": 0.3 } }]
										         }
										       },
										       "light": { "colors": { "background.primary": "#F6F8FB" } }
										     }
										   }
										   """;

	public static McpThemeCatalog Current { get; } = new(ThemeTokens.Colors,
		ThemeTokens.Derived,
		ThemeTokens.Accent,
		ThemeTokens.Elevations,
		ThemeTokens.Metrics,
		ThemeLayoutTraits.All,
		ThemeIcons.Names,
		ThemeImages.Slots,
		ThemeImages.Fits,
		ThemeModes.All,
		BuiltInThemes.Ids,
		JsonSerializer.Deserialize<JsonElement>(ExampleDocument));
}
