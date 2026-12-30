using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Tests.UnitTests.Themes;

[TestFixture]
public class ThemeDocumentReaderTests
{
	private static IEnumerable<TestCaseData> InvalidValues()
	{
		return new[]
			{
				("""{"accent":{"default":"red"}}""", "accent.default"),
				("""{"accent":{"default":"#ff000080"}}""", "accent.default"),
				("""{"accent":{"glow":"#ff0000"}}""", "accent.glow"),
				("""{"metrics":{"radius.small":"8px"}}""", "metrics.radius.small"),
				("""{"metrics":{"radius.small":-1}}""", "metrics.radius.small"),
				("""{"metrics":{"text.base":1e400}}""", "metrics.text.base"),
				("""{"metrics":{"weight.bold":650.5}}""", "metrics.weight.bold"),
				("""{"metrics":[]}""", "metrics"),
				("""{"modes":["sepia"]}""", "modes"),
				("""{"modes":[]}""", "modes"),
				("""{"layout":{"navigation":"bottom"}}""", "layout.navigation"),
				("""{"layout":{"folders":"top"}}""", "layout.folders"),
				("""{"layout":{"sparkle":"yes"}}""", "layout.sparkle"),
				("""{"extends":"someone-elses"}""", "extends"),
				("""{"typography":{"fontFamilies":"Inter"}}""", "typography.fontFamilies"),
				("""{"css":"body { display: none }"}""", "css"),
				("""{"variants":{"sepia":{}}}""", "variants.sepia"),
				("""{"variants":{"dark":{"colors":{"text.primary":"var(--x)"}}}}""",
					"variants.dark.colors.text.primary"),
				("""{"variants":{"dark":{"colors":{"text.primary":{"color":"#ffffff","opacity":2}}}}}""",
					"variants.dark.colors.text.primary"),
				("""{"variants":{"dark":{"colors":{"accent.default":"#ff0000"}}}}""",
					"variants.dark.colors.accent.default"),
				("""{"variants":{"dark":{"elevation":{"small":"0 4px 6px red"}}}}""", "variants.dark.elevation.small"),
				("""{"variants":{"dark":{"elevation":{"small":[{"blur":-1,"color":"#000000"}]}}}}""",
					"variants.dark.elevation.small")
			}
			.Select(entry => new TestCaseData($",{entry.Item1[1..^1]}", entry.Item2).SetArgDisplayNames(entry.Item1));
	}

	[TestCaseSource(nameof(InvalidValues))]
	public void An_invalid_value_is_reported_and_leaves_the_base_theme_in_place(string rest, string ignored)
	{
		var read = ThemeDocumentReader.Read(ThemeTestFiles.Theme("mine", rest));
		var expected = BuiltInThemes.Default with { Id = "mine", Name = "Test", Author = string.Empty };

		Assert.Multiple(() =>
		{
			Assert.That(read.Rejection, Is.Null);
			Assert.That(read.IgnoredPaths, Does.Contain(ignored));
			Assert.That(ThemeJson.Of(BuiltInThemes.Resolve(read.Document!)), Is.EqualTo(ThemeJson.Of(expected)));
		});
	}

	[Test]
	public void An_invalid_value_does_not_take_its_valid_neighbours_with_it()
	{
		var theme = ThemeTestFiles.Resolve(
			""","variants":{"dark":{"colors":{"text.primary":"nope","text.muted":"#123456"}}}""");

		Assert.Multiple(() =>
		{
			Assert.That(theme.Variants["dark"].Colors["text.muted"].Color, Is.EqualTo("#123456"));
			Assert.That(theme.Variants["dark"].Colors["text.primary"],
				Is.EqualTo(BuiltInThemes.Default.Variants["dark"].Colors["text.primary"]));
		});
	}

	[TestCase("not json", ThemeRejection.NotATheme)]
	[TestCase("[]", ThemeRejection.NotATheme)]
	[TestCase("", ThemeRejection.NotATheme)]
	[TestCase("""{"schemaVersion":1,"id":"mine","name":"\ud800"}""", ThemeRejection.NotATheme)]
	[TestCase("""{"id":"mine","name":"Test"}""", ThemeRejection.InvalidSchemaVersion)]
	[TestCase("""{"schemaVersion":"1","id":"mine","name":"Test"}""", ThemeRejection.InvalidSchemaVersion)]
	[TestCase("""{"schemaVersion":0,"id":"mine","name":"Test"}""", ThemeRejection.InvalidSchemaVersion)]
	[TestCase("""{"schemaVersion":2,"id":"mine","name":"Test"}""", ThemeRejection.NewerSchemaVersion)]
	[TestCase("""{"schemaVersion":1,"name":"Test"}""", ThemeRejection.InvalidId)]
	[TestCase("""{"schemaVersion":1,"id":"../evil","name":"Test"}""", ThemeRejection.InvalidId)]
	[TestCase("""{"schemaVersion":1,"id":"Mine","name":"Test"}""", ThemeRejection.InvalidId)]
	[TestCase("""{"schemaVersion":1,"id":"con","name":"Test"}""", ThemeRejection.InvalidId)]
	[TestCase("""{"schemaVersion":1,"id":"mine"}""", ThemeRejection.InvalidName)]
	[TestCase("""{"schemaVersion":1,"id":"mine","name":"  "}""", ThemeRejection.InvalidName)]
	public void A_file_that_cannot_be_a_theme_is_rejected(string json, ThemeRejection expected)
	{
		var read = ThemeDocumentReader.Read(ThemeTestFiles.Bytes(json));

		Assert.Multiple(() =>
		{
			Assert.That(read.Document, Is.Null);
			Assert.That(read.Rejection, Is.EqualTo(expected));
		});
	}

	[Test]
	public void A_file_over_the_size_limit_is_rejected()
	{
		var read = ThemeDocumentReader.Read(new byte[ThemeDocumentReader.MaxBytes + 1]);

		Assert.That(read.Rejection, Is.EqualTo(ThemeRejection.TooLarge));
	}

	[Test]
	public void An_eight_digit_colour_carries_its_opacity()
	{
		var theme = ThemeTestFiles.Resolve(""","variants":{"light":{"colors":{"scrim":"#10203080"}}}""");

		Assert.That(theme.Variants["light"].Colors["scrim"], Is.EqualTo(new ThemeColor("#102030", 0.502)));
	}

	[Test]
	public void A_file_with_a_byte_order_mark_is_read()
	{
		var read = ThemeDocumentReader.Read(new byte[] { 0xEF, 0xBB, 0xBF }.Concat(ThemeTestFiles.Theme("mine"))
			.ToArray());

		Assert.That(read.Document?.Id, Is.EqualTo("mine"));
	}
}
