using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Json.Schema;
using MacroDeck.Localization;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Application.Ui.Transport.Messages.Themes;
using MacroDeckHost.Rendering;

namespace MacroDeckHost.Tests.UnitTests.Themes;

[TestFixture]
public partial class BuiltInThemesTests
{
	private static readonly IReadOnlyDictionary<string, string> _colorTokens = new Dictionary<string, string>
	{
		["background.primary"] = "--color-bg-primary",
		["background.secondary"] = "--color-bg-secondary",
		["background.tertiary"] = "--color-bg-tertiary",
		["background.elevated"] = "--color-bg-elevated",
		["background.hover"] = "--color-bg-hover",
		["background.navigation"] = "--color-bg-navigation",
		["background.control"] = "--color-bg-control",
		["background.header"] = "--color-bg-header",
		["background.footer"] = "--color-bg-footer",
		["background.panel"] = "--color-bg-panel",
		["background.tile"] = "--color-bg-tile",
		["border.panel"] = "--color-border-panel",
		["text.navigation"] = "--color-text-navigation",
		["text.footer"] = "--color-text-footer",
		["border.default"] = "--color-border",
		["border.light"] = "--color-border-light",
		["border.overlay"] = "--color-border-overlay",
		["text.primary"] = "--color-text-primary",
		["text.secondary"] = "--color-text-secondary",
		["text.muted"] = "--color-text-muted",
		["danger.default"] = "--color-danger",
		["danger.hover"] = "--color-danger-hover",
		["danger.muted"] = "--color-danger-muted",
		["success.default"] = "--color-success",
		["success.muted"] = "--color-success-muted",
		["warning.default"] = "--color-warning",
		["warning.muted"] = "--color-warning-muted",
		["warning.on"] = "--color-on-warning",
		["type.string.background"] = "--type-string-bg",
		["type.string.foreground"] = "--type-string-fg",
		["type.numeric.background"] = "--type-numeric-bg",
		["type.numeric.foreground"] = "--type-numeric-fg",
		["type.boolean.background"] = "--type-boolean-bg",
		["type.boolean.foreground"] = "--type-boolean-fg",
		["type.resource.background"] = "--type-resource-bg",
		["type.resource.foreground"] = "--type-resource-fg",
		["type.system.background"] = "--type-system-bg",
		["type.system.foreground"] = "--type-system-fg",
		["type.integration.background"] = "--type-integration-bg",
		["type.integration.foreground"] = "--type-integration-fg",
		["type.widget.background"] = "--type-widget-bg",
		["type.widget.foreground"] = "--type-widget-fg",
		["chip.variable.background"] = "--chip-var-bg",
		["chip.variable.border"] = "--chip-var-border",
		["chip.variable.foreground"] = "--chip-var-fg",
		["chip.event.background"] = "--chip-event-bg",
		["chip.event.border"] = "--chip-event-border",
		["chip.event.foreground"] = "--chip-event-fg",
		["scrim"] = "--color-scrim"
	};

	private static readonly IReadOnlyDictionary<string, string> _metricTokens = new Dictionary<string, string>
	{
		["radius.small"] = "--radius-sm",
		["radius.medium"] = "--radius-md",
		["radius.large"] = "--radius-lg",
		["radius.extraLarge"] = "--radius-xl",
		["space.1"] = "--space-1",
		["space.2"] = "--space-2",
		["space.3"] = "--space-3",
		["space.4"] = "--space-4",
		["space.5"] = "--space-5",
		["space.6"] = "--space-6",
		["space.8"] = "--space-8",
		["text.extraSmall"] = "--text-xs",
		["text.small"] = "--text-sm",
		["text.base"] = "--text-base",
		["text.medium"] = "--text-md",
		["text.large"] = "--text-lg",
		["text.extraLarge"] = "--text-xl",
		["weight.medium"] = "--font-medium",
		["weight.semibold"] = "--font-semibold",
		["weight.bold"] = "--font-bold",
		["lineHeight.tight"] = "--leading-tight",
		["lineHeight.normal"] = "--leading-normal",
		["control.height"] = "--control-height",
		["control.compactHeight"] = "--control-height-compact",
		["navigation.itemHeight"] = "--nav-item-height",
		["navigation.iconSize"] = "--nav-icon-size",
		["footer.height"] = "--footer-bar-height"
	};

	private static readonly IReadOnlyDictionary<string, string> _elevationTokens = new Dictionary<string, string>
	{
		["small"] = "--shadow-sm",
		["medium"] = "--shadow-md",
		["large"] = "--shadow-lg",
		["overlay"] = "--shadow-overlay",
		["popover"] = "--shadow-popover",
		["dialog"] = "--shadow-dialog"
	};

	private static readonly Lazy<JsonSchema> _schema
		= new(() => JsonSchema.FromText(Resource(typeof(BuiltInThemes).Assembly, "theme-v1.schema.json")));

	[TestCase("dark")]
	[TestCase("light")]
	public void Macro_Deck_3_describes_the_shipped_stylesheet(string mode)
	{
		var css = Stylesheet(mode);
		var theme = BuiltInThemes.Default;
		var variant = theme.Variants[mode];

		Assert.Multiple(() =>
		{
			Assert.That(_colorTokens.Keys, Is.EquivalentTo(ThemeTokens.Colors));
			Assert.That(_metricTokens.Keys.Append("navigation.collapsedWidth"),
				Is.EquivalentTo(ThemeTokens.Metrics.Keys));
			Assert.That(_elevationTokens.Keys, Is.EquivalentTo(ThemeTokens.Elevations));
			foreach (var (token, property) in _colorTokens)
			{
				Assert.That(variant.Colors[token], Is.EqualTo(Color(Value(css, property))), token);
			}

			foreach (var (metric, property) in _metricTokens)
			{
				Assert.That(theme.Metrics[metric], Is.EqualTo(Pixels(Value(css, property))), metric);
			}

			foreach (var (elevation, property) in _elevationTokens)
			{
				Assert.That(variant.Elevation[elevation], Is.EqualTo(Shadow(Value(css, property))), elevation);
			}

			Assert.That(theme.Metrics["navigation.collapsedWidth"], Is.EqualTo(64));
			Assert.That(theme.Accent["default"].Color, Is.EqualTo(Value(css, "--color-accent")).IgnoreCase);
			Assert.That(theme.Accent["hover"].Color, Is.EqualTo("#1a78c2"));
			Assert.That(theme.Accent["muted"], Is.EqualTo(Color(Value(css, "--color-accent-muted"))));
			Assert.That(theme.Accent["on"], Is.EqualTo(Color(Value(css, "--color-on-accent"))));
			Assert.That(theme.Layout.Values, Is.EqualTo(ThemeLayoutTraits.All.Values.Select(values => values[0])));
			Assert.That(theme.Typography.FontFamilies, Is.Empty);
		});
	}

	[Test]
	public async Task Every_theme_value_can_be_edited_and_reaches_the_web_clients()
	{
		var ui = Path.Combine(RepositoryRoot(), "ui");
		var editor = await File.ReadAllTextAsync(Path.Combine(ui,
			"angular/projects/desktop-ui/src/app/components/shell/theme-editor/theme-editor-catalog.ts"));
		var runtime = await File.ReadAllTextAsync(Path.Combine(ui, "runtime/src/theme/theme.ts"));

		await Assert.MultipleAsync(async () =>
		{
			foreach (var token in ThemeTokens.Colors)
			{
				Assert.That(editor, Does.Contain($"row('{token}',"), token);
				Assert.That(runtime, Does.Contain($"  '{token}': '--").Or.Contain($"  {token}: '--"), token);
			}

			foreach (var metric in ThemeTokens.Metrics.Keys)
			{
				Assert.That(editor, Does.Contain($"('{metric}',"), metric);
			}

			foreach (var metric in ThemeTokens.Metrics.Keys.Except(["navigation.collapsedWidth"]))
			{
				Assert.That(runtime, Does.Contain($"  '{metric}': '--"), metric);
			}

			foreach (var elevation in ThemeTokens.Elevations)
			{
				Assert.That(editor, Does.Contain($"row('{elevation}',"), elevation);
				Assert.That(runtime, Does.Contain($"  {elevation}: '--shadow-"), elevation);
			}

			foreach (var (trait, values) in ThemeLayoutTraits.All)
			{
				Assert.That(editor, Does.Contain($"name: '{trait}',"), trait);
				foreach (var value in values)
				{
					Assert.That(editor, Does.Contain($"{{ value: '{value}',"), value);
				}
			}

			await Task.CompletedTask;
		});
	}

	[Test]
	public void Macro_Deck_2_keeps_the_look_named_for_it()
	{
		var theme = BuiltInThemes.Resolve(BuiltInThemes.MacroDeck2);
		var colors = theme.Variants["dark"].Colors;

		Assert.Multiple(() =>
		{
			Assert.That(theme.Modes, Is.EqualTo(new[] { "dark" }));
			Assert.That(theme.Variants.Keys, Is.EqualTo(new[] { "dark" }));
			Assert.That(colors["background.primary"].Color, Is.EqualTo("#1c1c1c"));
			Assert.That(colors["background.header"].Color, Is.EqualTo("#262626"));
			Assert.That(colors["background.panel"].Color, Is.EqualTo("#262626"));
			Assert.That(colors["background.navigation"].Color, Is.EqualTo("#414141"));
			Assert.That(colors["background.footer"].Color, Is.EqualTo("#414141"));
			Assert.That(colors["background.tile"].Color, Is.EqualTo("#414141"));
			Assert.That(colors["background.control"].Color, Is.EqualTo("#414141"));
			Assert.That(theme.AccentColor(), Is.EqualTo("#007BFF"));
			Assert.That(theme.Typography.FontFamilies[0], Is.EqualTo("Tahoma"));
			Assert.That(theme.Layout.Values,
				Is.EqualTo(new[]
					{ "rail", "bar", "solid", "start", "solid", "classic", "outlined", "flat", "accent" }));
			Assert.That(theme.Metrics["navigation.collapsedWidth"], Is.EqualTo(59));
		});
	}

	[Test]
	public void Macro_Deck_Classic_keeps_the_look_named_for_it()
	{
		var theme = BuiltInThemes.Resolve(BuiltInThemes.MacroDeckClassic);
		var colors = theme.Variants["dark"].Colors;

		Assert.Multiple(() =>
		{
			Assert.That(theme.Variants.Keys, Is.EqualTo(new[] { "dark" }));
			Assert.That(colors["background.primary"].Color, Is.EqualTo("#1f1f1f"));
			Assert.That(colors["background.navigation"].Color, Is.EqualTo("#3f3f3f"));
			Assert.That(colors["background.tile"].Color, Is.EqualTo("#767676"));
			Assert.That(colors["background.footer"].Color, Is.EqualTo("#0e0e0e"));
			Assert.That(theme.AccentColor(), Is.EqualTo("#0078D7"));
			Assert.That(theme.Layout["navigation"], Is.EqualTo("collapsible"));
			Assert.That(theme.Layout["folders"], Is.EqualTo("end"));
			Assert.That(theme.Layout["emptyTiles"], Is.EqualTo("solid"));
		});
	}

	[Test]
	public void Every_built_in_theme_can_be_extended_and_describes_itself()
	{
		using var schema = JsonDocument.Parse(Resource(typeof(BuiltInThemes).Assembly, "theme-v1.schema.json"));
		var bases = schema.RootElement.GetProperty("properties").GetProperty("extends").GetProperty("enum");

		Assert.Multiple(() =>
		{
			Assert.That(bases.EnumerateArray().Select(id => id.GetString()), Is.EquivalentTo(BuiltInThemes.Ids));
			foreach (var id in BuiltInThemes.Ids)
			{
				var model = ThemeModel.From(BuiltInThemes.Resolve(id), true, null);
				Assert.That(model.Description, Is.Not.EqualTo((LocalizedText)string.Empty), id);
			}
		});
	}

	[TestCase(BuiltInThemes.MacroDeck3)]
	[TestCase(BuiltInThemes.MacroDeck2)]
	[TestCase(BuiltInThemes.MacroDeckClassic)]
	public void A_built_in_theme_file_is_valid(string id)
	{
		var file = Resource(typeof(BuiltInThemes).Assembly, $"theme-{id}.json");
		using var document = JsonDocument.Parse(file);

		Assert.Multiple(() =>
		{
			Assert.That(_schema.Value.Evaluate(document.RootElement).IsValid, Is.True);
			Assert.That(ThemeDocumentReader.Read(ThemeTestFiles.Bytes(file)).IgnoredPaths, Is.Empty);
		});
	}

	[Test]
	public void The_published_schema_names_exactly_the_tokens_the_host_reads()
	{
		using var schema = JsonDocument.Parse(Resource(typeof(BuiltInThemes).Assembly, "theme-v1.schema.json"));
		var root = schema.RootElement;
		var variant = root.GetProperty("$defs").GetProperty("variant").GetProperty("properties");

		Assert.Multiple(() =>
		{
			Assert.That(Names(variant.GetProperty("colors")), Is.EquivalentTo(ThemeTokens.Colors));
			Assert.That(Names(variant.GetProperty("elevation")), Is.EquivalentTo(ThemeTokens.Elevations));
			Assert.That(Names(variant.GetProperty("images")), Is.EquivalentTo(ThemeImages.Slots));
			Assert.That(root.GetProperty("$defs")
					.GetProperty("image")
					.GetProperty("properties")
					.GetProperty("fit")
					.GetProperty("enum")
					.EnumerateArray()
					.Select(fit => fit.GetString()),
				Is.EqualTo(ThemeImages.Fits));
			Assert.That(Names(root.GetProperty("properties").GetProperty("icons")), Is.EquivalentTo(ThemeIcons.Names));
			Assert.That(Names(root.GetProperty("properties").GetProperty("accent")),
				Is.EquivalentTo(ThemeTokens.Accent));
			Assert.That(root.GetProperty("properties")
					.GetProperty("layout")
					.GetProperty("properties")
					.EnumerateObject()
					.Select(trait
						=> $"{trait.Name}: {string.Join(',', trait.Value.GetProperty("enum").EnumerateArray())}"),
				Is.EquivalentTo(ThemeLayoutTraits.All.Select(trait
					=> $"{trait.Key}: {string.Join(',', trait.Value)}")));
			var metrics = root.GetProperty("properties").GetProperty("metrics").GetProperty("properties");
			Assert.That(metrics.EnumerateObject()
					.Select(metric => (metric.Name,
						metric.Value.GetProperty("minimum").GetDouble(),
						metric.Value.GetProperty("maximum").GetDouble())),
				Is.EquivalentTo(ThemeTokens.Metrics.Select(metric
					=> (metric.Key, metric.Value.Minimum, metric.Value.Maximum))));
		});
	}

	[TestCase(BuiltInThemes.MacroDeck3)]
	[TestCase(BuiltInThemes.MacroDeck2)]
	[TestCase(BuiltInThemes.MacroDeckClassic)]
	public void Text_and_slider_tracks_stand_out_from_a_dark_tile(string id)
	{
		var colors = BuiltInThemes.Resolve(id).Variants["dark"].Colors;
		var tile = colors["background.tile"].Color;

		Assert.Multiple(() =>
		{
			Assert.That(Contrast(colors["text.primary"].Color, tile), Is.GreaterThanOrEqualTo(4.5));
			Assert.That(Contrast(colors["text.secondary"].Color, tile), Is.GreaterThanOrEqualTo(3));
			Assert.That(Contrast(colors["text.muted"].Color, tile), Is.GreaterThanOrEqualTo(3));
			Assert.That(Contrast(colors["background.tertiary"].Color, tile), Is.GreaterThanOrEqualTo(1.1));
		});
	}

	[TestCase(BuiltInThemes.MacroDeck3)]
	[TestCase(BuiltInThemes.MacroDeck2)]
	[TestCase(BuiltInThemes.MacroDeckClassic)]
	public void A_resolved_theme_is_complete_and_free_of_css(string id)
	{
		var theme = BuiltInThemes.Resolve(id);

		Assert.Multiple(() =>
		{
			Assert.That(ThemeJson.Of(theme), Does.Not.Contain("(").And.Not.Contain("rem").And.Not.Contain("px"));
			Assert.That(theme.Metrics.Keys, Is.EquivalentTo(ThemeTokens.Metrics.Keys));
			Assert.That(theme.Accent.Keys, Is.EquivalentTo(ThemeTokens.Accent));
			Assert.That(theme.Layout.Keys, Is.EquivalentTo(ThemeLayoutTraits.All.Keys));
			foreach (var variant in theme.Variants.Values)
			{
				Assert.That(variant.Colors.Keys, Is.EquivalentTo(ThemeTokens.Colors));
				Assert.That(variant.Elevation.Keys, Is.EquivalentTo(ThemeTokens.Elevations));
			}
		});
	}

	[Test]
	public void A_custom_theme_changes_only_what_it_names()
	{
		var theme = ThemeTestFiles.Resolve(
			""","extends":"macro-deck-2","accent":{"default":"#ff8000"},"metrics":{"radius.small":0}""");
		var expected = BuiltInThemes.Resolve(BuiltInThemes.MacroDeck2);

		Assert.Multiple(() =>
		{
			Assert.That(theme.AccentColor(), Is.EqualTo("#ff8000"));
			Assert.That(theme.Accent["hover"].Color, Is.EqualTo("#cc6600"), "a hover of the base would not match");
			Assert.That(theme.Accent["muted"], Is.EqualTo(new ThemeColor("#ff8000", 0.15)));
			Assert.That(theme.Metrics["radius.small"], Is.Zero);
			Assert.That(theme.Metrics["radius.medium"], Is.EqualTo(expected.Metrics["radius.medium"]));
			Assert.That(theme.Variants["dark"].Colors, Is.EquivalentTo(expected.Variants["dark"].Colors));
			Assert.That(theme.Layout, Is.EqualTo(expected.Layout));
			Assert.That(theme.Modes, Is.EqualTo(expected.Modes));
		});
	}

	[Test]
	public void A_light_theme_on_a_dark_only_base_gets_complete_light_values()
	{
		var theme = ThemeTestFiles.Resolve(""","extends":"macro-deck-2","modes":["light"]""");

		Assert.Multiple(() =>
		{
			Assert.That(theme.Variants.Keys, Is.EqualTo(new[] { "light" }));
			Assert.That(theme.Variants["light"].Colors,
				Is.EquivalentTo(BuiltInThemes.Default.Variants["light"].Colors));
		});
	}

	[Test]
	public void A_theme_with_one_background_reaches_every_surface_that_shares_it()
	{
		var theme = ThemeTestFiles.Resolve(
			""","extends":"macro-deck-2","variants":{"dark":{"colors":{"background.secondary":"#112233","background.tile":"#445566"}}}""");
		var colors = theme.Variants["dark"].Colors;

		Assert.Multiple(() =>
		{
			foreach (var role in new[] { "navigation", "header", "footer", "panel" })
			{
				Assert.That(colors[$"background.{role}"].Color, Is.EqualTo("#112233"), role);
			}

			Assert.That(colors["background.tile"].Color, Is.EqualTo("#445566"), "an own value wins");
			Assert.That(colors["background.control"].Color, Is.EqualTo("#414141"), "its parent was not changed");
		});
	}

	private static IEnumerable<string> Names(JsonElement section)
	{
		return section.GetProperty("properties").EnumerateObject().Select(property => property.Name);
	}

	private static string RepositoryRoot()
	{
		var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "MacroDeck.slnx")))
		{
			directory = directory.Parent;
		}

		return directory?.FullName ?? throw new InvalidOperationException("Repository root not found");
	}

	private static string Resource(Assembly assembly, string name)
	{
		using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
		return reader.ReadToEnd();
	}

	private static Dictionary<string, string> Stylesheet(string mode)
	{
		var css = CommentRegex()
			.Replace(Resource(typeof(RenderTheme).Assembly, "MacroDeckHost.Rendering.Styles.tokens.css"), string.Empty);
		var values = Block(css, ":root {");
		if (mode == "light")
		{
			foreach (var (name, value) in Block(css, "\n.light {"))
			{
				values[name] = value;
			}
		}

		return values;
	}

	private static Dictionary<string, string> Block(string css, string selector)
	{
		var start = css.IndexOf(selector, StringComparison.Ordinal) + selector.Length;
		return css[start..css.IndexOf('}', start)]
			.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Select(declaration => declaration.Split(':', 2, StringSplitOptions.TrimEntries))
			.ToDictionary(parts => parts[0], parts => parts[1]);
	}

	private static string Value(Dictionary<string, string> css, string property)
	{
		var value = css[property];
		return ReferenceRegex().Match(value) is { Success: true } reference ? css[reference.Groups[1].Value] : value;
	}

	private static double Number(string text)
	{
		return double.Parse(text, CultureInfo.InvariantCulture);
	}

	private static double Pixels(string text)
	{
		return text.EndsWith("rem", StringComparison.Ordinal) ? Number(text[..^3]) * 16 : Number(text);
	}

	private static ThemeColor Color(string text)
	{
		if (text.StartsWith('#'))
		{
			return new ThemeColor(text);
		}

		var parts = text[(text.IndexOf('(') + 1)..text.IndexOf(')')].Split(',', StringSplitOptions.TrimEntries);
		var hex = string.Concat(parts.Take(3)
			.Select(part
				=> int.Parse(part, CultureInfo.InvariantCulture).ToString("x2", CultureInfo.InvariantCulture)));
		return new ThemeColor($"#{hex}", parts.Length > 3 ? Number(parts[3]) : 1);
	}

	private static List<ThemeShadowLayer> Shadow(string text)
	{
		return LayerRegex()
			.Matches(text)
			.Select(match =>
			{
				var lengths = match.Groups[1]
					.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
					.Select(length => Number(length.Replace("px", string.Empty, StringComparison.Ordinal)))
					.Concat([0, 0])
					.ToList();
				return new ThemeShadowLayer(lengths[0],
					lengths[1],
					lengths[2],
					lengths[3],
					Color(match.Groups[2].Value));
			})
			.ToList();
	}

	private static double Contrast(string first, string second)
	{
		var levels = new[] { Luminance(first), Luminance(second) };
		return (levels.Max() + 0.05) / (levels.Min() + 0.05);
	}

	private static double Luminance(string hex)
	{
		var linear = new[] { 1, 3, 5 }
			.Select(start => Convert.ToInt32(hex.Substring(start, 2), 16) / 255d)
			.Select(value => value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4))
			.ToArray();
		return 0.2126 * linear[0] + 0.7152 * linear[1] + 0.0722 * linear[2];
	}

	[GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
	private static partial Regex CommentRegex();

	[GeneratedRegex(@"^var\((--[a-z0-9-]+)\)$")]
	private static partial Regex ReferenceRegex();

	[GeneratedRegex(@"([-\d.px\s]+)\s(rgba\([^)]*\))")]
	private static partial Regex LayerRegex();
}
