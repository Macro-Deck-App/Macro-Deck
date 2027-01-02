using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Infrastructure.Themes;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Serilog;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace MacroDeckHost.Tests.UnitTests.Themes;

internal static class ThemeTestFiles
{
	public static byte[] Bytes(string json)
	{
		return Encoding.UTF8.GetBytes(json);
	}

	public static byte[] Theme(string id, string rest = "", int schemaVersion = 1)
	{
		return Bytes($$"""{"schemaVersion":{{schemaVersion}},"id":"{{id}}","name":"Test"{{rest}}}""");
	}

	public static ResolvedTheme Resolve(string rest)
	{
		return BuiltInThemes.Resolve(ThemeDocumentReader.Read(Theme("mine", rest)).Document!);
	}

	public static ThemeAssetStore Assets(TestPaths paths)
	{
		return new ThemeAssetStore(paths,
			new ImageSharpThemeImageProcessor(),
			new LoggerConfiguration().CreateLogger());
	}

	public static ThemeCatalog Catalog(TestPaths paths)
	{
		return new ThemeCatalog(paths, Assets(paths), new LoggerConfiguration().CreateLogger());
	}

	public static byte[] Png(int width = 2, int height = 2, byte alpha = 255)
	{
		using var image = new Image<Rgba32>(width, height, new Rgba32(10, 20, 30, alpha));
		using var buffer = new MemoryStream();
		image.SaveAsPng(buffer);
		return buffer.ToArray();
	}

	public static byte[] Jpeg()
	{
		using var image = new Image<Rgba32>(4, 4, new Rgba32(10, 20, 30, 255));
		using var buffer = new MemoryStream();
		image.SaveAsJpeg(buffer);
		return buffer.ToArray();
	}

	public static byte[] Package(
		string id,
		byte[] document,
		(string Name, byte[] Content)[] files,
		Action<JsonObject>? change = null)
	{
		var all = files.Append(("theme.json", document)).ToArray();
		var manifest = new JsonObject
		{
			["formatVersion"] = 1,
			["id"] = id,
			["name"] = "Test",
			["files"] = new JsonArray(all.Select(file => (JsonNode)Digest(file.Item1, file.Item2)).ToArray())
		};
		change?.Invoke(manifest);
		return Zip(all.Prepend(("manifest.json", Encoding.UTF8.GetBytes(manifest.ToJsonString()))).ToArray());
	}

	public static JsonObject Digest(string path, byte[] content)
	{
		return new JsonObject
		{
			["path"] = path,
			["sha256"] = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(content)),
			["size"] = content.Length
		};
	}

	public static byte[] Zip(params (string Name, byte[] Content)[] entries)
	{
		using var buffer = new MemoryStream();
		using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, true))
		{
			foreach (var (name, content) in entries)
			{
				using var stream = archive.CreateEntry(name).Open();
				stream.Write(content);
			}
		}

		return buffer.ToArray();
	}
}
