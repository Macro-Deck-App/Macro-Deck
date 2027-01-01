using System.Text;
using System.Text.RegularExpressions;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Infrastructure.Themes;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace MacroDeckHost.Tests.UnitTests.Themes;

[TestFixture]
public partial class ThemeAssetTests
{
	private TestPaths _paths = null!;
	private ThemeAssetStore _assets = null!;

	private string Folder => Path.Combine(_paths.ThemesDirectory, "assets");

	[SetUp]
	public void SetUp()
	{
		_paths = new TestPaths();
		_assets = ThemeTestFiles.Assets(_paths);
	}

	[TearDown]
	public void TearDown()
	{
		_paths.Cleanup();
	}

	[Test]
	public void Clean_up_removes_only_old_files_no_theme_uses()
	{
		var used = AddOld(1);
		var unused = AddOld(2);
		var draft = _assets.Add(ThemeTestFiles.Png(3), ThemeAssetKind.Icon)!;
		var again = AddOld(4);
		_assets.Add(ThemeTestFiles.Png(4), ThemeAssetKind.Icon);
		var catalog = ThemeTestFiles.Catalog(_paths);
		catalog.Import(Theme(used));

		catalog.RemoveUnusedAssets(new HashSet<string>());

		Assert.Multiple(() =>
		{
			Assert.That(_assets.Size(used), Is.Not.Null);
			Assert.That(_assets.Size(draft), Is.Not.Null);
			Assert.That(_assets.Size(again), Is.Not.Null, "a file that is added again counts as new");
			Assert.That(_assets.Size(unused), Is.Null);
		});
	}

	[Test]
	public void Clean_up_keeps_what_an_undo_still_needs()
	{
		var held = AddOld(1);

		ThemeTestFiles.Catalog(_paths).RemoveUnusedAssets(new HashSet<string> { held });

		Assert.That(_assets.Size(held), Is.Not.Null);
	}

	[Test]
	public void Clean_up_keeps_the_preview_of_a_theme()
	{
		var preview = AddOld(1);
		var catalog = ThemeTestFiles.Catalog(_paths);
		catalog.Import(ThemeTestFiles.Theme("mine", $$""","preview":"{{preview}}" """));

		catalog.RemoveUnusedAssets(new HashSet<string>());

		Assert.That(_assets.Size(preview), Is.Not.Null);
	}

	[Test]
	public async Task Nothing_is_cleaned_up_while_a_theme_cannot_be_read()
	{
		var unused = AddOld(1);
		await File.WriteAllTextAsync(Path.Combine(_paths.ThemesDirectory, "broken.json"), "{");

		ThemeTestFiles.Catalog(_paths).RemoveUnusedAssets(new HashSet<string>());

		Assert.That(_assets.Size(unused), Is.Not.Null);
	}

	[Test]
	public void A_theme_whose_picture_is_gone_still_loads()
	{
		var name = AddOld(1);
		ThemeTestFiles.Catalog(_paths).Import(Theme(name));
		File.Delete(Path.Combine(Folder, name));

		var catalog = ThemeTestFiles.Catalog(_paths);

		Assert.Multiple(() =>
		{
			Assert.That(catalog.Resolve("mine").Id, Is.EqualTo("mine"));
			Assert.That(catalog.Resolve("mine").Icons, Is.Empty);
			Assert.That(catalog.Source("mine")!.IgnoredPaths, Is.EqualTo(new[] { "icons.play" }));
		});
	}

	[TestCase("../mine.json")]
	[TestCase("mine.json")]
	[TestCase("")]
	public void Only_theme_pictures_can_be_read(string name)
	{
		ThemeTestFiles.Catalog(_paths).Import(ThemeTestFiles.Theme("mine"));

		Assert.Multiple(() =>
		{
			Assert.That(_assets.Read(name), Is.Null);
			Assert.That(_assets.Size(name), Is.Null);
		});
	}

	[Test]
	public async Task A_drawing_is_turned_into_a_plain_picture()
	{
		var svg = Encoding.UTF8.GetBytes(
			"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><script>alert(1)</script><rect width="24" height="24"/></svg>""");

		var png = await new ImageSharpThemeImageProcessor()
			.Normalize(svg, "icon.svg", ThemeAssetKind.Icon, CancellationToken.None);
		var name = _assets.Add(png!.Value, ThemeAssetKind.Icon);

		Assert.Multiple(() =>
		{
			Assert.That(name, Does.EndWith(".png"));
			Assert.That(Encoding.Latin1.GetString(png.Value.Span), Does.Not.Contain("script"));
		});
	}

	[Test]
	public async Task A_picture_larger_than_allowed_is_scaled_and_keeps_its_shape()
	{
		var png = await new ImageSharpThemeImageProcessor()
			.Normalize(ThemeTestFiles.Png(1200, 600, 100), "icon.png", ThemeAssetKind.Icon, CancellationToken.None);

		using var image = Image.Load<Rgba32>(png!.Value.Span);
		Assert.Multiple(() =>
		{
			Assert.That((image.Width, image.Height), Is.EqualTo((512, 256)));
			Assert.That(image[10, 10].A, Is.EqualTo(100));
		});
	}

	[Test]
	public async Task A_picture_that_stays_too_large_is_refused()
	{
		using var noise = new Image<Rgba32>(2048, 2048);
		var random = new Random(1);
		noise.ProcessPixelRows(rows =>
		{
			for (var y = 0; y < rows.Height; y++)
			{
				foreach (ref var pixel in rows.GetRowSpan(y))
				{
					pixel = new Rgba32((uint)random.Next());
				}
			}
		});
		using var buffer = new MemoryStream();
		await noise.SaveAsPngAsync(buffer);

		var result = await new ImageSharpThemeImageProcessor()
			.Normalize(buffer.ToArray(), "noise.png", ThemeAssetKind.Image, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(result!.Value.Length, Is.GreaterThan(ThemePackageLimits.MaxAssetBytes));
			Assert.That(_assets.Add(result.Value, ThemeAssetKind.Image), Is.Null);
		});
	}

	[Test]
	public async Task The_icons_a_theme_may_name_are_the_icons_the_clients_draw()
	{
		var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
		while (!File.Exists(Path.Combine(directory!.FullName, "MacroDeck.slnx")))
		{
			directory = directory.Parent;
		}

		var css = await File.ReadAllTextAsync(Path.Combine(directory.FullName, "ui/runtime/styles/icons.css"));
		var drawn = IconRule().Matches(css).SelectMany(rule => rule.Groups[1].Captures.Select(name => name.Value));

		Assert.That(ThemeIcons.Names, Is.EquivalentTo(drawn));
	}

	private string AddOld(int width)
	{
		var name = _assets.Add(ThemeTestFiles.Png(width), ThemeAssetKind.Icon)!;
		File.SetLastWriteTimeUtc(Path.Combine(Folder, name), DateTime.UtcNow.AddDays(-30));
		return name;
	}

	private static byte[] Theme(string icon)
	{
		return ThemeTestFiles.Theme("mine", $$""","icons":{"play":"{{icon}}"}""");
	}

	[GeneratedRegex(@"^\.icon-([a-z0-9-]+) \{\s+mask-image", RegexOptions.Multiline)]
	private static partial Regex IconRule();
}
