using MacroDeck.Localization;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Application.Themes;

public static class BuiltInThemes
{
	public const string MacroDeck3 = "macro-deck-3";
	public const string MacroDeck2 = "macro-deck-2";
	public const string MacroDeckClassic = "macro-deck-classic";

	private static readonly string[] _ids = [MacroDeck3, MacroDeck2, MacroDeckClassic];

	private static readonly Lazy<IReadOnlyDictionary<string, ThemeDocument>> _documents = new(Load);

	public static IReadOnlyList<string> Ids => _ids;

	public static ResolvedTheme Default { get; } = Resolve(MacroDeck3);

	public static bool IsBuiltIn(string? id)
	{
		return id is not null && _ids.Contains(id, StringComparer.Ordinal);
	}

	public static ResolvedTheme Resolve(string id)
	{
		return Resolve(_documents.Value[id]);
	}

	public static ThemeDocument Document(string id)
	{
		return _documents.Value[id];
	}

	public static LocalizedText Description(string id)
	{
		return id switch
		{
			MacroDeck3 => AppStrings.Library.Themes.MacroDeck3Description(),
			MacroDeck2 => AppStrings.Library.Themes.MacroDeck2Description(),
			MacroDeckClassic => AppStrings.Library.Themes.MacroDeckClassicDescription(),
			_ => string.Empty
		};
	}

	public static ResolvedTheme Resolve(ThemeDocument document)
	{
		var chain = new List<ThemeDocument> { document };
		while (chain[^1].Id != MacroDeck3)
		{
			chain.Add(_documents.Value[chain[^1].Extends ?? MacroDeck3]);
		}

		chain.Reverse();
		return Merge(document, chain);
	}

	private static ResolvedTheme Merge(ThemeDocument document, List<ThemeDocument> baseFirst)
	{
		var accent = new Dictionary<string, ThemeColor>(StringComparer.Ordinal);
		var metrics = new Dictionary<string, double>(StringComparer.Ordinal);
		var layout = new Dictionary<string, string>(StringComparer.Ordinal);
		var icons = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var layer in baseFirst)
		{
			Overlay(accent, WithDerivedAccents(layer.Accent));
			Overlay(metrics, layer.Metrics);
			Overlay(layout, layer.Layout);
			Overlay(icons, layer.Icons);
		}

		var modes = baseFirst.Last(layer => layer.Modes is not null).Modes!;
		return new ResolvedTheme(ThemeDocumentReader.SchemaVersion,
			document.Id,
			document.Name,
			document.Author,
			document.Version,
			document.Description,
			modes,
			layout,
			new ThemeTypography(baseFirst.LastOrDefault(layer => layer.FontFamilies is not null)?.FontFamilies ?? []),
			accent,
			metrics,
			icons,
			modes.ToDictionary(mode => mode, mode => MergeVariant(mode, baseFirst), StringComparer.Ordinal));
	}

	private static IReadOnlyDictionary<string, ThemeColor> WithDerivedAccents(
		IReadOnlyDictionary<string, ThemeColor> accent)
	{
		if (!accent.TryGetValue(ThemeTokens.AccentDefault, out var color))
		{
			return accent;
		}

		var complete = new Dictionary<string, ThemeColor>(accent, StringComparer.Ordinal);
		complete.TryAdd(ThemeTokens.AccentHover, color.Darken(0.8));
		complete.TryAdd(ThemeTokens.AccentMuted, new ThemeColor(color.Color, 0.15));
		return complete;
	}

	private static Dictionary<string, ThemeColor> WithDerivedColors(IReadOnlyDictionary<string, ThemeColor> colors)
	{
		var complete = new Dictionary<string, ThemeColor>(colors, StringComparer.Ordinal);
		foreach (var (role, parent) in ThemeTokens.Derived)
		{
			if (colors.TryGetValue(parent, out var color))
			{
				complete.TryAdd(role, color);
			}
		}

		return complete;
	}

	private static ThemeVariant MergeVariant(string mode, List<ThemeDocument> baseFirst)
	{
		var colors = new Dictionary<string, ThemeColor>(StringComparer.Ordinal);
		var elevation = new Dictionary<string, IReadOnlyList<ThemeShadowLayer>>(StringComparer.Ordinal);
		var images = new Dictionary<string, ThemeImage>(StringComparer.Ordinal);
		foreach (var layer in baseFirst)
		{
			if (layer.Variants.TryGetValue(mode, out var overrides))
			{
				Overlay(colors, WithDerivedColors(overrides.Colors));
				Overlay(elevation, overrides.Elevation);
				Overlay(images, overrides.Images);
			}
		}

		return new ThemeVariant(colors, elevation, images);
	}

	private static void Overlay<TValue>(Dictionary<string, TValue> target, IReadOnlyDictionary<string, TValue> source)
	{
		foreach (var (name, value) in source)
		{
			target[name] = value;
		}
	}

	private static Dictionary<string, ThemeDocument> Load()
	{
		return _ids.Select(Load).ToDictionary(document => document.Id, StringComparer.Ordinal);
	}

	private static ThemeDocument Load(string id)
	{
		using var stream = typeof(BuiltInThemes).Assembly.GetManifestResourceStream($"theme-{id}.json")
			?? throw new InvalidOperationException($"The built-in theme {id} is not embedded.");
		using var buffer = new MemoryStream();
		stream.CopyTo(buffer);
		var result = ThemeDocumentReader.Read(buffer.ToArray());
		return result.Document
			?? throw new InvalidOperationException($"The built-in theme {id} is {result.Rejection}.");
	}
}
