using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Tests.UnitTests.Themes;

[TestFixture]
public class ThemeDocumentWriterTests
{
	[TestCase(BuiltInThemes.MacroDeck3)]
	[TestCase(BuiltInThemes.MacroDeck2)]
	[TestCase(BuiltInThemes.MacroDeckClassic)]
	public void A_written_theme_reads_back_as_the_same_theme(string id)
	{
		var written = ThemeDocumentReader.Read(ThemeDocumentWriter.Write(BuiltInThemes.Document(id)));

		Assert.Multiple(() =>
		{
			Assert.That(written.IgnoredPaths, Is.Empty);
			Assert.That(ThemeJson.Of(BuiltInThemes.Resolve(written.Document!)),
				Is.EqualTo(ThemeJson.Of(BuiltInThemes.Resolve(id))));
		});
	}

	[Test]
	public void Everything_a_theme_can_say_survives_being_written()
	{
		var document = ThemeDocumentReader.Read(ThemeTestFiles.Theme("mine",
				""","author":"Me","version":"1.0.0-beta.1","description":"One\nTwo","layout":{"switches":"filled"},"typography":{"fontFamilies":[]},"icons":{"play":"a.png"},"variants":{"light":{"images":{"deck":{"file":"b.jpg","fit":"contain","opacity":0.5}}}}"""))
			.Document!;

		var written = ThemeDocumentReader.Read(ThemeDocumentWriter.Write(document));

		Assert.Multiple(() =>
		{
			Assert.That(written.IgnoredPaths, Is.Empty);
			Assert.That(ThemeJson.Of(BuiltInThemes.Resolve(written.Document!)),
				Is.EqualTo(ThemeJson.Of(BuiltInThemes.Resolve(document))));
			Assert.That(written.Document!.Description, Is.EqualTo("One\nTwo"));
			Assert.That(written.Document.Version, Is.EqualTo("1.0.0-beta.1"));
			Assert.That(written.Document.FontFamilies, Is.Empty.And.Not.Null);
			Assert.That(written.Document.Variants["light"].Images["deck"],
				Is.EqualTo(new ThemeImage("b.jpg", "contain", 0.5)));
		});
	}

	[Test]
	public void A_written_theme_names_only_what_it_changes()
	{
		var document = ThemeDocumentReader.Read(ThemeTestFiles.Theme("mine", ""","metrics":{"radius.small":0}"""))
			.Document!;

		var written = ThemeDocumentReader.Read(ThemeDocumentWriter.Write(document)).Document!;

		Assert.Multiple(() =>
		{
			Assert.That(written.Metrics, Is.EquivalentTo(document.Metrics));
			Assert.That(written.Variants, Is.Empty);
			Assert.That(written.Layout, Is.Empty);
			Assert.That(written.Extends, Is.Null);
			Assert.That(written.Modes, Is.Null);
			Assert.That(written.FontFamilies, Is.Null);
		});
	}
}
