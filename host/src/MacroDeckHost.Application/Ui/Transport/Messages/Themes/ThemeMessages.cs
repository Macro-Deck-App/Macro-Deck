using MacroDeck.Localization;
using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Application.Ui.Transport.Messages.Themes;

public class ThemeModel
{
	private static readonly string[] _previewColors =
	[
		"background.primary",
		"background.navigation",
		"background.header",
		"background.tile",
		"border.default",
		"text.primary",
		"text.muted"
	];

	public string Id { get; set; } = string.Empty;

	public string Name { get; set; } = string.Empty;

	public string Author { get; set; } = string.Empty;

	public string Version { get; set; } = string.Empty;

	public LocalizedText Description { get; set; }

	public bool BuiltIn { get; set; }

	public string? StorePackageId { get; set; }

	public string? Preview { get; set; }

	public Dictionary<string, Dictionary<string, ThemeColor>> PreviewColors { get; set; } = [];

	public static ThemeModel From(ResolvedTheme theme, bool builtIn, string? preview, string? storePackageId = null)
	{
		return new ThemeModel
		{
			Id = theme.Id,
			Name = theme.Name,
			Author = theme.Author,
			Version = theme.Version,
			Description = builtIn ? BuiltInThemes.Description(theme.Id) : theme.Description,
			BuiltIn = builtIn,
			StorePackageId = storePackageId,
			Preview = preview,
			PreviewColors = theme.Variants.ToDictionary(variant => variant.Key,
				variant => _previewColors.ToDictionary(name => name, name => variant.Value.Colors[name])
					.Append(KeyValuePair.Create("accent", theme.Accent[ThemeTokens.AccentDefault]))
					.ToDictionary())
		};
	}
}

public class GetThemesResponse
{
	public List<ThemeModel> Themes { get; set; } = [];
}

public class ImportThemeResponse
{
	public bool Success { get; set; }

	public TransportError? Error { get; set; }

	public ThemeModel? Theme { get; set; }

	public bool Replaced { get; set; }

	public List<string> IgnoredValues { get; set; } = [];
}

public class ImportThemeFromPathRequest
{
	public string Path { get; set; } = string.Empty;
}

public class UploadThemeAssetResponse
{
	public bool Success { get; set; }

	public TransportError? Error { get; set; }

	public string File { get; set; } = string.Empty;
}

public sealed class ThemesChangedEvent;

public class DeleteThemeResponse
{
	public bool Success { get; set; }

	public TransportError? Error { get; set; }
}
