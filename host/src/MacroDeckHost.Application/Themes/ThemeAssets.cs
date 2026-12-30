namespace MacroDeckHost.Application.Themes;

public enum ThemeAssetKind
{
	Icon,
	Image
}

public sealed record ThemeAssetUse(string File, ThemeAssetKind Kind, string ValuePath, string PackageName);

public static class ThemeAssets
{
	public static IEnumerable<ThemeAssetUse> Uses(ThemeDocument document)
	{
		return document.Icons
			.Select(icon => IconUse(icon.Key, icon.Value))
			.Concat(document.Preview is { } preview ? [PreviewUse(preview)] : [])
			.Concat(document.Variants.SelectMany(variant => variant.Value.Images
				.Select(image => ImageUse(variant.Key, image.Key, image.Value))));
	}

	public static ThemeDocument Replace(ThemeDocument document, Func<ThemeAssetUse, string?> replacement)
	{
		return document with
		{
			Preview = document.Preview is { } preview ? replacement(PreviewUse(preview)) : null,
			Icons = Replaced(document.Icons,
				(name, file) => replacement(IconUse(name, file))),
			Variants = document.Variants.ToDictionary(variant => variant.Key,
				variant => variant.Value with
				{
					Images = Replaced(variant.Value.Images,
						(slot, image) => replacement(ImageUse(variant.Key, slot, image)) is { } file
							? image with { File = file }
							: null)
				},
				StringComparer.Ordinal)
		};
	}

	private static Dictionary<string, TValue> Replaced<TValue>(
		IReadOnlyDictionary<string, TValue> values,
		Func<string, TValue, TValue?> replacement)
		where TValue : class
	{
		var replaced = new Dictionary<string, TValue>(StringComparer.Ordinal);
		foreach (var (name, value) in values)
		{
			if (replacement(name, value) is { } kept)
			{
				replaced[name] = kept;
			}
		}

		return replaced;
	}

	private static ThemeAssetUse PreviewUse(string file)
	{
		return new ThemeAssetUse(file, ThemeAssetKind.Image, "preview", $"preview{Path.GetExtension(file)}");
	}

	private static ThemeAssetUse IconUse(string name, string file)
	{
		return new ThemeAssetUse(file, ThemeAssetKind.Icon, $"icons.{name}", $"icons/{name}{Path.GetExtension(file)}");
	}

	private static ThemeAssetUse ImageUse(string mode, string slot, ThemeImage image)
	{
		return new ThemeAssetUse(image.File,
			ThemeAssetKind.Image,
			$"variants.{mode}.images.{slot}",
			$"images/{slot}-{mode}{Path.GetExtension(image.File)}");
	}
}
