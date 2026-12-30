using MacroDeckHost.Application.Themes;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Themes;

[TestFixture]
public class ThemeCatalogTests
{
	private TestPaths _paths = null!;

	[SetUp]
	public void SetUp()
	{
		_paths = new TestPaths();
		Directory.CreateDirectory(_paths.ThemesDirectory);
	}

	[TearDown]
	public void TearDown()
	{
		_paths.Cleanup();
	}

	[Test]
	public void An_imported_theme_is_offered_and_still_there_after_a_restart()
	{
		var result = Catalog().Import(ThemeTestFiles.Theme("mine", ""","accent":{"default":"#ff8000"}"""));

		var reopened = Catalog();
		Assert.Multiple(() =>
		{
			Assert.That(result.Rejection, Is.Null);
			Assert.That(reopened.List().Select(entry => (entry.Theme.Id, entry.BuiltIn)),
				Is.EqualTo(new[]
				{
					("macro-deck-3", true), ("macro-deck-2", true), ("macro-deck-classic", true), ("mine", false)
				}));
			Assert.That(reopened.Resolve("mine").AccentColor(), Is.EqualTo("#ff8000"));
		});
	}

	[Test]
	public void Importing_the_same_id_again_replaces_the_theme()
	{
		var catalog = Catalog();
		catalog.Import(ThemeTestFiles.Theme("mine", ""","accent":{"default":"#ff8000"}"""));

		catalog.Import(ThemeTestFiles.Theme("mine", ""","accent":{"default":"#00ff00"}"""));

		Assert.Multiple(() =>
		{
			Assert.That(catalog.Resolve("mine").AccentColor(), Is.EqualTo("#00ff00"));
			Assert.That(Directory.GetFiles(_paths.ThemesDirectory), Has.Length.EqualTo(1));
		});
	}

	[Test]
	public void A_built_in_theme_can_be_neither_replaced_nor_deleted()
	{
		var catalog = Catalog();

		var imported = catalog.Import(ThemeTestFiles.Theme("macro-deck-2"));

		Assert.Multiple(() =>
		{
			Assert.That(imported.Rejection, Is.EqualTo(ThemeRejection.ReservedId));
			Assert.That(catalog.Delete("macro-deck-2"), Is.False);
			Assert.That(Directory.GetFiles(_paths.ThemesDirectory), Is.Empty);
		});
	}

	[Test]
	public void A_broken_file_does_not_keep_the_other_themes_from_loading()
	{
		File.WriteAllText(Path.Combine(_paths.ThemesDirectory, "a.json"), "{ broken");
		File.WriteAllBytes(Path.Combine(_paths.ThemesDirectory, "b.json"), ThemeTestFiles.Theme("future", "", 9));
		File.WriteAllBytes(Path.Combine(_paths.ThemesDirectory, "c.json"), ThemeTestFiles.Theme("mine"));

		var catalog = Catalog();

		Assert.Multiple(() =>
		{
			Assert.That(catalog.List().Where(entry => !entry.BuiltIn).Select(entry => entry.Theme.Id),
				Is.EqualTo(new[] { "mine" }));
			Assert.That(catalog.Resolve("future").Id, Is.EqualTo("macro-deck-3"));
		});
	}

	[Test]
	public void A_deleted_theme_resolves_to_the_default_and_its_file_is_gone()
	{
		var catalog = Catalog();
		catalog.Import(ThemeTestFiles.Theme("mine"));

		var deleted = catalog.Delete("mine");

		Assert.Multiple(() =>
		{
			Assert.That(deleted, Is.True);
			Assert.That(catalog.Resolve("mine").Id, Is.EqualTo("macro-deck-3"));
			Assert.That(Directory.GetFiles(_paths.ThemesDirectory), Is.Empty);
		});
	}

	[Test]
	public void An_edited_theme_replaces_its_file_without_the_values_that_were_ignored()
	{
		var catalog = Catalog();
		catalog.Import(ThemeTestFiles.Theme("mine", ""","css":"x","metrics":{"radius.small":0}"""));
		var before = catalog.Source("mine")!;

		var result = catalog.Save("mine", ThemeTestFiles.Theme("mine", ""","css":"x","metrics":{"radius.small":3}"""));

		Assert.Multiple(() =>
		{
			Assert.That(before.IgnoredPaths, Is.EqualTo(new[] { "css" }));
			Assert.That(result.Rejection, Is.Null);
			Assert.That(Catalog().Source("mine")!.IgnoredPaths, Is.Empty);
			Assert.That(Catalog().Resolve("mine").Metrics["radius.small"], Is.EqualTo(3));
			Assert.That(Directory.GetFiles(_paths.ThemesDirectory), Has.Length.EqualTo(1));
		});
	}

	[TestCase("mine", "other", ThemeRejection.InvalidId)]
	[TestCase("macro-deck-2", "macro-deck-2", ThemeRejection.ReservedId)]
	public void A_theme_is_saved_only_under_an_id_of_its_own(string id, string documentId, ThemeRejection expected)
	{
		var result = Catalog().Save(id, ThemeTestFiles.Theme(documentId));

		Assert.Multiple(() =>
		{
			Assert.That(result.Rejection, Is.EqualTo(expected));
			Assert.That(Directory.GetFiles(_paths.ThemesDirectory), Is.Empty);
		});
	}

	private ThemeCatalog Catalog()
	{
		return ThemeTestFiles.Catalog(_paths);
	}
}
