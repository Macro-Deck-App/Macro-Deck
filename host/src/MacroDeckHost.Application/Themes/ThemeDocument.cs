namespace MacroDeckHost.Application.Themes;

public sealed record ThemeVariantOverrides(
	IReadOnlyDictionary<string, ThemeColor> Colors,
	IReadOnlyDictionary<string, IReadOnlyList<ThemeShadowLayer>> Elevation,
	IReadOnlyDictionary<string, ThemeImage> Images);

public sealed record ThemeDocument(string Id, string Name)
{
	public string Author { get; init; } = string.Empty;

	public string Version { get; init; } = string.Empty;

	public string Description { get; init; } = string.Empty;

	public string? Preview { get; init; }

	public string? Extends { get; init; }

	public IReadOnlyList<string>? Modes { get; init; }

	public required IReadOnlyDictionary<string, string> Layout { get; init; }

	public IReadOnlyList<string>? FontFamilies { get; init; }

	public required IReadOnlyDictionary<string, ThemeColor> Accent { get; init; }

	public required IReadOnlyDictionary<string, double> Metrics { get; init; }

	public required IReadOnlyDictionary<string, string> Icons { get; init; }

	public required IReadOnlyDictionary<string, ThemeVariantOverrides> Variants { get; init; }
}

public enum ThemeRejection
{
	NotATheme,
	TooLarge,
	InvalidId,
	ReservedId,
	InvalidName,
	InvalidSchemaVersion,
	NewerSchemaVersion,
	InvalidPackage,
	NewerPackageVersion,
	PackageTooLarge,
	AssetsTooLarge
}

public sealed record ThemeReadResult(
	ThemeDocument? Document,
	ThemeRejection? Rejection,
	IReadOnlyList<string> IgnoredPaths)
{
	public static ThemeReadResult Rejected(ThemeRejection rejection)
	{
		return new ThemeReadResult(null, rejection, []);
	}
}
