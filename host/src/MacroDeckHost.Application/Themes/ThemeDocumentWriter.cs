using System.Text.Encodings.Web;
using System.Text.Json;

namespace MacroDeckHost.Application.Themes;

public static class ThemeDocumentWriter
{
	private static readonly JsonWriterOptions _options = new()
	{
		Indented = true,
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
	};

	public static byte[] Write(ThemeDocument document)
	{
		using var buffer = new MemoryStream();
		using (var json = new Utf8JsonWriter(buffer, _options))
		{
			WriteRoot(json, document);
		}

		return buffer.ToArray();
	}

	private static void WriteRoot(Utf8JsonWriter json, ThemeDocument document)
	{
		json.WriteStartObject();
		json.WriteNumber("schemaVersion", ThemeDocumentReader.SchemaVersion);
		json.WriteString("id", document.Id);
		json.WriteString("name", document.Name);
		if (document.Author.Length > 0)
		{
			json.WriteString("author", document.Author);
		}

		if (document.Version.Length > 0)
		{
			json.WriteString("version", document.Version);
		}

		if (document.Description.Length > 0)
		{
			json.WriteString("description", document.Description);
		}

		if (document.Preview is { } preview)
		{
			json.WriteString("preview", preview);
		}

		if (document.Extends is { } extends)
		{
			json.WriteString("extends", extends);
		}

		if (document.Modes is { } modes)
		{
			WriteTexts(json, "modes", modes);
		}

		WriteSection(json, "layout", document.Layout, (name, value) => json.WriteString(name, value));
		if (document.FontFamilies is { } families)
		{
			json.WriteStartObject("typography");
			WriteTexts(json, "fontFamilies", families);
			json.WriteEndObject();
		}

		WriteSection(json, "accent", document.Accent, (name, color) => WriteColor(json, name, color));
		WriteSection(json, "metrics", document.Metrics, (name, value) => json.WriteNumber(name, value));
		WriteSection(json, "icons", document.Icons, (name, file) => json.WriteString(name, file));
		WriteSection(json,
			"variants",
			document.Variants,
			(name, variant) =>
			{
				json.WriteStartObject(name);
				WriteSection(json, "colors", variant.Colors, (token, color) => WriteColor(json, token, color));
				WriteSection(json,
					"elevation",
					variant.Elevation,
					(token, layers) => WriteShadow(json, token, layers));
				WriteSection(json, "images", variant.Images, (slot, image) => WriteImage(json, slot, image));
				json.WriteEndObject();
			});
		json.WriteEndObject();
	}

	private static void WriteSection<TValue>(
		Utf8JsonWriter json,
		string section,
		IReadOnlyDictionary<string, TValue> values,
		Action<string, TValue> write)
	{
		if (values.Count == 0)
		{
			return;
		}

		json.WriteStartObject(section);
		foreach (var (name, value) in values)
		{
			write(name, value);
		}

		json.WriteEndObject();
	}

	private static void WriteTexts(Utf8JsonWriter json, string name, IReadOnlyList<string> texts)
	{
		json.WriteStartArray(name);
		foreach (var text in texts)
		{
			json.WriteStringValue(text);
		}

		json.WriteEndArray();
	}

	private static void WriteShadow(Utf8JsonWriter json, string name, IReadOnlyList<ThemeShadowLayer> layers)
	{
		json.WriteStartArray(name);
		foreach (var layer in layers)
		{
			json.WriteStartObject();
			json.WriteNumber("x", layer.X);
			json.WriteNumber("y", layer.Y);
			json.WriteNumber("blur", layer.Blur);
			json.WriteNumber("spread", layer.Spread);
			WriteColor(json, "color", layer.Color);
			json.WriteEndObject();
		}

		json.WriteEndArray();
	}

	private static void WriteImage(Utf8JsonWriter json, string slot, ThemeImage image)
	{
		json.WriteStartObject(slot);
		json.WriteString("file", image.File);
		json.WriteString("fit", image.Fit);
		json.WriteNumber("opacity", image.Opacity);
		json.WriteEndObject();
	}

	private static void WriteColor(Utf8JsonWriter json, string name, ThemeColor color)
	{
		if (color.Opacity >= 1)
		{
			json.WriteString(name, color.Color);
			return;
		}

		json.WriteStartObject(name);
		json.WriteString("color", color.Color);
		json.WriteNumber("opacity", color.Opacity);
		json.WriteEndObject();
	}
}
