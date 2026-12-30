using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MacroDeckHost.Application.Themes;

public static partial class ThemeDocumentReader
{
	public const int SchemaVersion = 1;
	public const int MaxBytes = 256 * 1024;
	public const int MaxNameLength = 100;
	public const int MaxDescriptionLength = 500;
	public const int MaxReportedPaths = 50;

	private const int MaxVersionLength = 64;
	private const int MaxFontFamilies = 8;
	private const int MaxShadowLayers = 8;
	private const int MaxReportedPathLength = 120;
	private const double MaxShadowLength = 200;

	private static readonly HashSet<string> _rootProperties = new(StringComparer.Ordinal)
	{
		"$schema",
		"schemaVersion",
		"id",
		"name",
		"author",
		"version",
		"description",
		"preview",
		"extends",
		"modes",
		"layout",
		"typography",
		"accent",
		"metrics",
		"icons",
		"variants"
	};

	public static ThemeReadResult Read(ReadOnlyMemory<byte> content)
	{
		if (content.Length > MaxBytes)
		{
			return ThemeReadResult.Rejected(ThemeRejection.TooLarge);
		}

		if (content.Span.StartsWith("\uFEFF"u8))
		{
			content = content[3..];
		}

		try
		{
			using var json = JsonDocument.Parse(content);
			return json.RootElement.ValueKind == JsonValueKind.Object
				? ReadRoot(json.RootElement)
				: ThemeReadResult.Rejected(ThemeRejection.NotATheme);
		}
		catch (Exception exception) when (exception is JsonException or InvalidOperationException)
		{
			// A string with a broken surrogate escape parses, and only fails when it is read.
			return ThemeReadResult.Rejected(ThemeRejection.NotATheme);
		}
	}

	private static ThemeReadResult ReadRoot(JsonElement root)
	{
		if (!root.TryGetProperty("schemaVersion", out var versionElement)
			|| versionElement.ValueKind != JsonValueKind.Number
			|| !versionElement.TryGetInt32(out var version)
			|| version < 1)
		{
			return ThemeReadResult.Rejected(ThemeRejection.InvalidSchemaVersion);
		}

		if (version > SchemaVersion)
		{
			return ThemeReadResult.Rejected(ThemeRejection.NewerSchemaVersion);
		}

		if (!TryGetText(root, "id", out var id) || !IdRegex().IsMatch(id) || WindowsDeviceNameRegex().IsMatch(id))
		{
			return ThemeReadResult.Rejected(ThemeRejection.InvalidId);
		}

		if (!TryGetText(root, "name", out var name))
		{
			return ThemeReadResult.Rejected(ThemeRejection.InvalidName);
		}

		var ignored = new IgnoredPaths();
		foreach (var property in root.EnumerateObject().Where(property => !_rootProperties.Contains(property.Name)))
		{
			ignored.Add(property.Name);
		}

		var document = new ThemeDocument(id, name)
		{
			Author = ReadOptionalText(root, "author", ignored) ?? string.Empty,
			Version = ReadVersion(root, ignored),
			Description = ReadDescription(root, ignored),
			Preview = ReadPreview(root, ignored),
			Extends = ReadExtends(root, ignored),
			Modes = ReadModes(root, ignored),
			Layout = ReadLayout(root, ignored),
			FontFamilies = ReadFontFamilies(root, ignored),
			Accent = ReadAccent(root, ignored),
			Metrics = ReadMetrics(root, ignored),
			Icons = ReadIcons(root, ignored),
			Variants = ReadVariants(root, ignored)
		};
		return new ThemeReadResult(document, null, ignored.Paths);
	}

	private static string ReadVersion(JsonElement root, IgnoredPaths ignored)
	{
		if (!root.TryGetProperty("version", out var element))
		{
			return string.Empty;
		}

		if (element.ValueKind == JsonValueKind.String
			&& element.GetString() is { Length: <= MaxVersionLength } version
			&& VersionRegex().IsMatch(version))
		{
			return version;
		}

		ignored.Add("version");
		return string.Empty;
	}

	private static string ReadDescription(JsonElement root, IgnoredPaths ignored)
	{
		if (!root.TryGetProperty("description", out var element))
		{
			return string.Empty;
		}

		var text = element.ValueKind == JsonValueKind.String
			? element.GetString()!.ReplaceLineEndings("\n").Trim()
			: null;
		if (text is { Length: <= MaxDescriptionLength }
			&& !text.Any(letter => letter != '\n' && char.IsControl(letter)))
		{
			return text;
		}

		ignored.Add("description");
		return string.Empty;
	}

	private static Dictionary<string, string> ReadIcons(JsonElement root, IgnoredPaths ignored)
	{
		var icons = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var property in Section(root, "icons", ignored))
		{
			if (ThemeIcons.Names.Contains(property.Name) && TryReadAssetPath(property.Value, out var file))
			{
				icons[property.Name] = file;
			}
			else
			{
				ignored.Add($"icons.{property.Name}");
			}
		}

		return icons;
	}

	private static string? ReadPreview(JsonElement root, IgnoredPaths ignored)
	{
		if (!root.TryGetProperty("preview", out var element))
		{
			return null;
		}

		if (TryReadAssetPath(element, out var file))
		{
			return file;
		}

		ignored.Add("preview");
		return null;
	}

	private static string? ReadExtends(JsonElement root, IgnoredPaths ignored)
	{
		if (!root.TryGetProperty("extends", out var element))
		{
			return null;
		}

		if (element.ValueKind == JsonValueKind.String && BuiltInThemes.IsBuiltIn(element.GetString()))
		{
			return element.GetString();
		}

		ignored.Add("extends");
		return null;
	}

	private static List<string>? ReadModes(JsonElement root, IgnoredPaths ignored)
	{
		if (!root.TryGetProperty("modes", out var element))
		{
			return null;
		}

		if (element.ValueKind != JsonValueKind.Array)
		{
			ignored.Add("modes");
			return null;
		}

		var listed = new HashSet<string>(StringComparer.Ordinal);
		foreach (var (entry, index) in element.EnumerateArray().Select((entry, index) => (entry, index)))
		{
			if (entry.ValueKind == JsonValueKind.String && entry.GetString() is ThemeModes.Dark or ThemeModes.Light)
			{
				listed.Add(entry.GetString()!);
			}
			else
			{
				ignored.Add($"modes[{index}]");
			}
		}

		if (listed.Count > 0)
		{
			return ThemeModes.All.Where(listed.Contains).ToList();
		}

		ignored.Add("modes");
		return null;
	}

	private static Dictionary<string, string> ReadLayout(JsonElement root, IgnoredPaths ignored)
	{
		var layout = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var property in Section(root, "layout", ignored))
		{
			if (ThemeLayoutTraits.All.TryGetValue(property.Name, out var allowed)
				&& property.Value.ValueKind == JsonValueKind.String
				&& allowed.Contains(property.Value.GetString()!))
			{
				layout[property.Name] = property.Value.GetString()!;
			}
			else
			{
				ignored.Add($"layout.{property.Name}");
			}
		}

		return layout;
	}

	private static List<string>? ReadFontFamilies(JsonElement root, IgnoredPaths ignored)
	{
		List<string>? families = null;
		foreach (var property in Section(root, "typography", ignored))
		{
			if (property.Name != "fontFamilies" || property.Value.ValueKind != JsonValueKind.Array)
			{
				ignored.Add($"typography.{property.Name}");
				continue;
			}

			families = [];
			foreach (var (entry, index) in property.Value.EnumerateArray().Select((entry, index) => (entry, index)))
			{
				if (families.Count < MaxFontFamilies && TryReadText(entry, out var family))
				{
					families.Add(family);
				}
				else
				{
					ignored.Add($"typography.fontFamilies[{index}]");
				}
			}
		}

		return families;
	}

	private static Dictionary<string, ThemeColor> ReadAccent(JsonElement root, IgnoredPaths ignored)
	{
		var accent = new Dictionary<string, ThemeColor>(StringComparer.Ordinal);
		foreach (var property in Section(root, "accent", ignored))
		{
			// Clients exchange the accent itself as #RRGGBB, so it cannot carry an opacity.
			if (ThemeTokens.Accent.Contains(property.Name)
				&& TryReadColor(property.Value, out var color)
				&& (property.Name != ThemeTokens.AccentDefault || color.Opacity == 1))
			{
				accent[property.Name] = color;
			}
			else
			{
				ignored.Add($"accent.{property.Name}");
			}
		}

		return accent;
	}

	private static Dictionary<string, double> ReadMetrics(JsonElement root, IgnoredPaths ignored)
	{
		var metrics = new Dictionary<string, double>(StringComparer.Ordinal);
		foreach (var property in Section(root, "metrics", ignored))
		{
			if (ThemeTokens.Metrics.TryGetValue(property.Name, out var range)
				&& TryReadNumber(property.Value, out var value)
				&& range.Contains(value))
			{
				metrics[property.Name] = value;
			}
			else
			{
				ignored.Add($"metrics.{property.Name}");
			}
		}

		return metrics;
	}

	private static Dictionary<string, ThemeVariantOverrides> ReadVariants(JsonElement root, IgnoredPaths ignored)
	{
		var variants = new Dictionary<string, ThemeVariantOverrides>(StringComparer.Ordinal);
		foreach (var variant in Section(root, "variants", ignored))
		{
			var path = $"variants.{variant.Name}";
			if (!ThemeModes.All.Contains(variant.Name) || variant.Value.ValueKind != JsonValueKind.Object)
			{
				ignored.Add(path);
				continue;
			}

			foreach (var property in variant.Value.EnumerateObject()
				.Where(property => property.Name is not ("colors" or "elevation" or "images")))
			{
				ignored.Add($"{path}.{property.Name}");
			}

			variants[variant.Name] = new ThemeVariantOverrides(ReadColors(variant.Value, path, ignored),
				ReadElevation(variant.Value, path, ignored),
				ReadImages(variant.Value, path, ignored));
		}

		return variants;
	}

	private static Dictionary<string, ThemeColor> ReadColors(JsonElement variant, string path, IgnoredPaths ignored)
	{
		var colors = new Dictionary<string, ThemeColor>(StringComparer.Ordinal);
		foreach (var property in Section(variant, "colors", ignored, path))
		{
			if (ThemeTokens.Colors.Contains(property.Name) && TryReadColor(property.Value, out var color))
			{
				colors[property.Name] = color;
			}
			else
			{
				ignored.Add($"{path}.colors.{property.Name}");
			}
		}

		return colors;
	}

	private static Dictionary<string, IReadOnlyList<ThemeShadowLayer>> ReadElevation(
		JsonElement variant,
		string path,
		IgnoredPaths ignored)
	{
		var elevation = new Dictionary<string, IReadOnlyList<ThemeShadowLayer>>(StringComparer.Ordinal);
		foreach (var property in Section(variant, "elevation", ignored, path))
		{
			if (ThemeTokens.Elevations.Contains(property.Name) && TryReadShadow(property.Value, out var layers))
			{
				elevation[property.Name] = layers;
			}
			else
			{
				ignored.Add($"{path}.elevation.{property.Name}");
			}
		}

		return elevation;
	}

	private static Dictionary<string, ThemeImage> ReadImages(JsonElement variant, string path, IgnoredPaths ignored)
	{
		var images = new Dictionary<string, ThemeImage>(StringComparer.Ordinal);
		foreach (var property in Section(variant, "images", ignored, path))
		{
			if (ThemeImages.Slots.Contains(property.Name) && TryReadImage(property.Value, out var image))
			{
				images[property.Name] = image;
			}
			else
			{
				ignored.Add($"{path}.images.{property.Name}");
			}
		}

		return images;
	}

	private static bool TryReadImage(JsonElement element, [NotNullWhen(true)] out ThemeImage? image)
	{
		image = null;
		if (element.ValueKind != JsonValueKind.Object
			|| !element.TryGetProperty("file", out var fileElement)
			|| !TryReadAssetPath(fileElement, out var file))
		{
			return false;
		}

		var fit = ThemeImages.DefaultFit;
		if (element.TryGetProperty("fit", out var fitElement))
		{
			if (fitElement.ValueKind != JsonValueKind.String || !ThemeImages.Fits.Contains(fitElement.GetString()!))
			{
				return false;
			}

			fit = fitElement.GetString()!;
		}

		var opacity = 1.0;
		if (element.TryGetProperty("opacity", out var opacityElement)
			&& !(TryReadNumber(opacityElement, out opacity) && opacity is >= 0 and <= 1))
		{
			return false;
		}

		image = new ThemeImage(file, fit, opacity);
		return true;
	}

	private static bool TryReadAssetPath(JsonElement element, [NotNullWhen(true)] out string? path)
	{
		path = element.ValueKind == JsonValueKind.String ? element.GetString()! : null;
		return path is not null && ThemeImages.IsAssetPath(path);
	}

	private static bool TryReadShadow(
		JsonElement element,
		[NotNullWhen(true)] out IReadOnlyList<ThemeShadowLayer>? layers)
	{
		layers = null;
		if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() > MaxShadowLayers)
		{
			return false;
		}

		var read = new List<ThemeShadowLayer>();
		foreach (var layer in element.EnumerateArray())
		{
			if (layer.ValueKind != JsonValueKind.Object
				|| !TryReadLength(layer, "x", -MaxShadowLength, out var x)
				|| !TryReadLength(layer, "y", -MaxShadowLength, out var y)
				|| !TryReadLength(layer, "blur", 0, out var blur)
				|| !TryReadLength(layer, "spread", -MaxShadowLength, out var spread)
				|| !layer.TryGetProperty("color", out var colorElement)
				|| !TryReadColor(colorElement, out var color))
			{
				return false;
			}

			read.Add(new ThemeShadowLayer(x, y, blur, spread, color));
		}

		layers = read;
		return true;
	}

	private static bool TryReadLength(JsonElement layer, string name, double minimum, out double value)
	{
		value = 0;
		return !layer.TryGetProperty(name, out var element)
			|| TryReadNumber(element, out value) && value >= minimum && value <= MaxShadowLength;
	}

	private static bool TryReadColor(JsonElement element, out ThemeColor color)
	{
		color = default;
		if (element.ValueKind == JsonValueKind.String)
		{
			var text = element.GetString()!;
			if (!ColorRegex().IsMatch(text))
			{
				return false;
			}

			var opacity = text.Length == 9 ? Convert.ToInt32(text[7..], 16) / 255.0 : 1;
			color = new ThemeColor(text[..7], Math.Round(opacity, 4));
			return true;
		}

		if (element.ValueKind != JsonValueKind.Object
			|| !element.TryGetProperty("color", out var colorElement)
			|| colorElement.ValueKind != JsonValueKind.String
			|| !OpaqueColorRegex().IsMatch(colorElement.GetString()!))
		{
			return false;
		}

		var alpha = 1.0;
		if (element.TryGetProperty("opacity", out var opacityElement)
			&& !(TryReadNumber(opacityElement, out alpha) && alpha is >= 0 and <= 1))
		{
			return false;
		}

		color = new ThemeColor(colorElement.GetString()!, alpha);
		return true;
	}

	private static bool TryReadNumber(JsonElement element, out double value)
	{
		value = 0;
		return element.ValueKind == JsonValueKind.Number
			&& element.TryGetDouble(out value)
			&& double.IsFinite(value);
	}

	private static string? ReadOptionalText(JsonElement root, string name, IgnoredPaths ignored)
	{
		if (!root.TryGetProperty(name, out var element))
		{
			return null;
		}

		if (TryReadText(element, out var text))
		{
			return text;
		}

		ignored.Add(name);
		return null;
	}

	private static bool TryGetText(JsonElement parent, string name, [NotNullWhen(true)] out string? text)
	{
		text = null;
		return parent.TryGetProperty(name, out var element) && TryReadText(element, out text);
	}

	private static bool TryReadText(JsonElement element, [NotNullWhen(true)] out string? text)
	{
		text = element.ValueKind == JsonValueKind.String ? element.GetString()!.Trim() : null;
		return text is { Length: > 0 and <= MaxNameLength } && !text.Any(char.IsControl);
	}

	private static List<JsonProperty> Section(
		JsonElement parent,
		string name,
		IgnoredPaths ignored,
		string? parentPath = null)
	{
		if (!parent.TryGetProperty(name, out var section))
		{
			return [];
		}

		if (section.ValueKind == JsonValueKind.Object)
		{
			return section.EnumerateObject().ToList();
		}

		ignored.Add(parentPath is null ? name : $"{parentPath}.{name}");
		return [];
	}

	[GeneratedRegex(@"^[a-z0-9][a-z0-9-]{0,63}\z")]
	private static partial Regex IdRegex();

	[GeneratedRegex(@"^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?\z")]
	private static partial Regex VersionRegex();

	[GeneratedRegex(@"^(con|prn|aux|nul|com[0-9]|lpt[0-9])\z")]
	private static partial Regex WindowsDeviceNameRegex();

	[GeneratedRegex(@"^#([0-9a-fA-F]{6}|[0-9a-fA-F]{8})\z")]
	private static partial Regex ColorRegex();

	[GeneratedRegex(@"^#[0-9a-fA-F]{6}\z")]
	private static partial Regex OpaqueColorRegex();

	private sealed class IgnoredPaths
	{
		private readonly List<string> _paths = [];

		public IReadOnlyList<string> Paths => _paths;

		public void Add(string path)
		{
			if (_paths.Count < MaxReportedPaths)
			{
				_paths.Add(path.Length <= MaxReportedPathLength ? path : path[..MaxReportedPathLength]);
			}
		}
	}
}
