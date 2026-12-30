using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Themes;

[TestFixture]
public class ThemePackageTests
{
	private const string Assets
		= ""","version":"1.2.0","description":"A look.","icons":{"play":"icons/a.png"},"variants":{"dark":{"images":{"deck":{"file":"images/b.jpg","fit":"tile","opacity":0.2}}}}""";

	private TestPaths _paths = null!;
	private TestPaths _otherPaths = null!;

	[SetUp]
	public void SetUp()
	{
		_paths = new TestPaths();
		_otherPaths = new TestPaths();
	}

	[TearDown]
	public void TearDown()
	{
		_paths.Cleanup();
		_otherPaths.Cleanup();
	}

	[Test]
	public void An_exported_theme_is_the_same_theme_on_another_computer()
	{
		var icon = ThemeTestFiles.Png();
		var image = ThemeTestFiles.Jpeg();
		var catalog = ThemeTestFiles.Catalog(_paths);
		var imported = catalog.Import(Package(Assets, ("icons/a.png", icon), ("images/b.jpg", image)));
		var export = catalog.Export("mine")!;

		var other = ThemeTestFiles.Catalog(_otherPaths);
		var result = other.Import(export.Content);
		var theme = other.Resolve("mine");
		var store = ThemeTestFiles.Assets(_otherPaths);

		Assert.Multiple(() =>
		{
			Assert.That(imported.IgnoredPaths, Is.Empty);
			Assert.That(result.IgnoredPaths, Is.Empty);
			Assert.That(export.FileName, Is.EqualTo("mine.macroDeckTheme"));
			Assert.That(ThemeJson.Of(theme), Is.EqualTo(ThemeJson.Of(catalog.Resolve("mine"))));
			Assert.That(theme.Version, Is.EqualTo("1.2.0"));
			Assert.That(theme.Description, Is.EqualTo("A look."));
			Assert.That(store.Read(theme.Icons["play"]), Is.EqualTo(icon));
			Assert.That(store.Read(theme.Variants["dark"].Images["deck"].File), Is.EqualTo(image));
			Assert.That(theme.Variants["dark"].Images["deck"].Opacity, Is.EqualTo(0.2));
			Assert.That(theme.Variants["light"].Images, Is.Empty);
		});
	}

	[Test]
	public void A_package_that_does_not_match_its_manifest_is_refused()
	{
		var icon = ThemeTestFiles.Png();
		var intact = new[] { ("icons/a.png", icon) };

		Assert.Multiple(() =>
		{
			Assert.That(Rejection(Package(Assets, intact, manifest => manifest["files"]![0]!["sha256"] = "sha256:00")),
				Is.EqualTo(ThemeRejection.InvalidPackage),
				"digest");
			Assert.That(Rejection(Package(Assets, intact, manifest => manifest["files"]!.AsArray().RemoveAt(0))),
				Is.EqualTo(ThemeRejection.InvalidPackage),
				"undeclared file");
			Assert.That(Rejection(Package(Assets,
					intact,
					manifest => manifest["files"]!.AsArray().Add(Digest("x.png", icon)))),
				Is.EqualTo(ThemeRejection.InvalidPackage),
				"missing file");
			Assert.That(Rejection(Package(Assets, intact, manifest => manifest.Remove("files"))),
				Is.EqualTo(ThemeRejection.InvalidPackage),
				"no file list");
			Assert.That(Rejection(Package(Assets, intact, manifest => manifest["id"] = "other")),
				Is.EqualTo(ThemeRejection.InvalidPackage),
				"id");
			Assert.That(Rejection(Package(Assets, intact, manifest => manifest["name"] = "Other")),
				Is.EqualTo(ThemeRejection.InvalidPackage),
				"name");
			Assert.That(Rejection(Package(Assets, intact, manifest => manifest["formatVersion"] = 2)),
				Is.EqualTo(ThemeRejection.NewerPackageVersion),
				"format version");
			Assert.That(Rejection(Package(Assets, intact, manifest => manifest["signature"] = new JsonObject())),
				Is.Null,
				"a signature is left to the Store");
		});
	}

	[Test]
	public void A_damaged_archive_is_refused()
	{
		var package = Package(Assets, ("icons/a.png", ThemeTestFiles.Png()));

		Assert.Multiple(() =>
		{
			Assert.That(Rejection(package[..(package.Length / 2)]), Is.EqualTo(ThemeRejection.InvalidPackage));
			Assert.That(Rejection("PK"u8.ToArray()), Is.EqualTo(ThemeRejection.InvalidPackage));
			Assert.That(Rejection(Zip(("manifest.json", "{}"u8.ToArray()))),
				Is.EqualTo(ThemeRejection.InvalidPackage));
			Assert.That(Rejection(Zip(("manifest.json", "null"u8.ToArray()))),
				Is.EqualTo(ThemeRejection.InvalidPackage));
		});
	}

	[TestCase("../evil.png")]
	[TestCase("/evil.png")]
	[TestCase(@"icons\evil.png")]
	[TestCase("icons/../../evil.png")]
	[TestCase("icons/a b.png")]
	public void A_file_name_that_is_no_plain_relative_path_is_refused(string name)
	{
		Assert.That(Rejection(Package(string.Empty, (name, ThemeTestFiles.Png()))),
			Is.EqualTo(ThemeRejection.InvalidPackage));
	}

	[Test]
	public void A_name_that_appears_twice_is_refused()
	{
		var icon = ThemeTestFiles.Png();

		Assert.That(Rejection(Package(string.Empty, ("a.png", icon), ("A.png", icon))),
			Is.EqualTo(ThemeRejection.InvalidPackage));
	}

	[Test]
	public void A_package_over_a_limit_is_refused()
	{
		var tooMany = Enumerable.Range(0, ThemePackageLimits.MaxEntries)
			.Select(index => ($"{index}.png", Array.Empty<byte>()))
			.ToArray();
		var full = Enumerable.Range(0, (int)(ThemePackageLimits.MaxUnpackedBytes / ThemePackageLimits.MaxAssetBytes))
			.Select(index => ($"{index}.png", new byte[ThemePackageLimits.MaxAssetBytes]))
			.ToArray();

		Assert.Multiple(() =>
		{
			Assert.That(Rejection(Package(string.Empty, tooMany)), Is.EqualTo(ThemeRejection.PackageTooLarge));
			Assert.That(Rejection(Package(string.Empty, ("a.png", new byte[ThemePackageLimits.MaxAssetBytes + 1]))),
				Is.EqualTo(ThemeRejection.PackageTooLarge));
			Assert.That(Rejection(Package(string.Empty, full)), Is.EqualTo(ThemeRejection.PackageTooLarge));
		});
	}

	[Test]
	public void An_unusable_picture_is_reported_and_the_theme_still_works()
	{
		var package = Package(
			""","icons":{"play":"icons/a.png","pause":"icons/none.png","check":"icons/text.png","unknown":"icons/a.png","x":"icons/photo.jpg","sun":"icons/large.png"},"variants":{"dark":{"images":{"deck":{"file":"images/none.png"},"footer":{"file":"icons/a.png"}}}}""",
			("icons/a.png", ThemeTestFiles.Png()),
			("icons/text.png", "no picture"u8.ToArray()),
			("icons/photo.jpg", ThemeTestFiles.Jpeg()),
			("icons/large.png", ThemeTestFiles.Png(ThemePackageLimits.MaxIconEdge + 1)));

		var result = ThemeTestFiles.Catalog(_paths).Import(package);

		Assert.Multiple(() =>
		{
			Assert.That(result.Theme!.Icons.Keys, Is.EqualTo(new[] { "play" }));
			Assert.That(result.Theme.Variants["dark"].Images, Is.Empty);
			Assert.That(result.IgnoredPaths,
				Is.EquivalentTo(new[]
				{
					"icons.pause", "icons.check", "icons.unknown", "icons.x", "icons.sun", "variants.dark.images.deck",
					"variants.dark.images.footer"
				}));
		});
	}

	[TestCase("preview.png", ".png")]
	[TestCase("preview.jpg", ".jpg")]
	[TestCase("preview.jpeg", ".jpg")]
	public void A_preview_next_to_the_theme_is_shown_and_exported_with_it(string name, string stored)
	{
		var picture = stored == ".png" ? ThemeTestFiles.Png() : ThemeTestFiles.Jpeg();
		var catalog = ThemeTestFiles.Catalog(_paths);

		var result = catalog.Import(Package(string.Empty, (name, picture)));
		var other = ThemeTestFiles.Catalog(_otherPaths);
		other.Import(catalog.Export("mine")!.Content);

		Assert.Multiple(() =>
		{
			Assert.That(result.IgnoredPaths, Is.Empty);
			Assert.That(Preview(catalog), Does.EndWith(stored));
			Assert.That(ThemeTestFiles.Assets(_otherPaths).Read(Preview(other)!), Is.EqualTo(picture));
			Assert.That(Preview(ThemeTestFiles.Catalog(_paths)), Is.EqualTo(Preview(catalog)), "after a restart");
		});
	}

	[Test]
	public void A_preview_the_theme_names_wins_over_the_file_name()
	{
		var named = ThemeTestFiles.Png(3);
		var catalog = ThemeTestFiles.Catalog(_paths);

		catalog.Import(Package(""","preview":"shots/deck.png" """,
			("preview.png", ThemeTestFiles.Png()),
			("shots/deck.png", named)));

		Assert.That(ThemeTestFiles.Assets(_paths).Read(Preview(catalog)!), Is.EqualTo(named));
	}

	[Test]
	public void An_unusable_preview_is_reported_and_the_theme_still_works()
	{
		var catalog = ThemeTestFiles.Catalog(_paths);

		var result = catalog.Import(Package(string.Empty, ("preview.png", "no picture"u8.ToArray())));

		Assert.Multiple(() =>
		{
			Assert.That(result.Theme, Is.Not.Null);
			Assert.That(result.IgnoredPaths, Is.EqualTo(new[] { "preview" }));
			Assert.That(Preview(catalog), Is.Null);
		});
	}

	[Test]
	public void The_size_of_a_picture_counts_for_every_place_that_uses_it()
	{
		var large = ThemeTestFiles.Png().Concat(new byte[ThemePackageLimits.MaxAssetBytes - 4096]).ToArray();
		const string fourTimes
			= ""","variants":{"dark":{"images":{"deck":{"file":"a.png"},"navigation":{"file":"a.png"}}},"light":{"images":{"deck":{"file":"a.png"},"navigation":{"file":"a.png"}}}}""";
		const string threeTimes
			= ""","variants":{"dark":{"images":{"deck":{"file":"a.png"},"navigation":{"file":"a.png"}}},"light":{"images":{"deck":{"file":"a.png"}}}}""";

		var catalog = ThemeTestFiles.Catalog(_paths);
		var refused = catalog.Import(Package(fourTimes, ("a.png", large)));
		var accepted = catalog.Import(Package(threeTimes, ("a.png", large)));

		Assert.Multiple(() =>
		{
			Assert.That(refused.Rejection, Is.EqualTo(ThemeRejection.AssetsTooLarge));
			Assert.That(accepted.Rejection, Is.Null);
			Assert.That(ThemeTestFiles.Catalog(_otherPaths).Import(catalog.Export("mine")!.Content).Rejection, Is.Null);
		});
	}

	[Test]
	public void A_built_in_theme_can_neither_be_replaced_nor_exported()
	{
		var catalog = ThemeTestFiles.Catalog(_paths);

		Assert.Multiple(() =>
		{
			Assert.That(catalog.Import(Package(string.Empty, "macro-deck-2")).Rejection,
				Is.EqualTo(ThemeRejection.ReservedId));
			Assert.That(catalog.Export("macro-deck-2"), Is.Null);
		});
	}

	private static string? Preview(ThemeCatalog catalog)
	{
		return catalog.List().Single(entry => entry.Theme.Id == "mine").Preview;
	}

	private static ThemeRejection? Rejection(byte[] package)
	{
		return ThemePackage.Read(package).Rejection;
	}

	private static byte[] Package(string rest, params (string Name, byte[] Content)[] files)
	{
		return Package(rest,
			files,
			_ =>
			{
			});
	}

	private static byte[] Package(string rest, string id)
	{
		return Package(rest,
			[],
			_ =>
			{
			},
			id);
	}

	private static byte[] Package(
		string rest,
		(string Name, byte[] Content)[] files,
		Action<JsonObject> change,
		string id = "mine")
	{
		var all = files.Append(("theme.json", ThemeTestFiles.Theme(id, rest))).ToArray();
		var manifest = new JsonObject
		{
			["formatVersion"] = 1,
			["id"] = id,
			["name"] = "Test",
			["files"] = new JsonArray(all.Select(file => (JsonNode)Digest(file.Item1, file.Item2)).ToArray())
		};
		change(manifest);
		return Zip(all.Prepend(("manifest.json", Encoding.UTF8.GetBytes(manifest.ToJsonString()))).ToArray());
	}

	private static JsonObject Digest(string path, byte[] content)
	{
		return new JsonObject
		{
			["path"] = path,
			["sha256"] = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(content)),
			["size"] = content.Length
		};
	}

	private static byte[] Zip(params (string Name, byte[] Content)[] entries)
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
