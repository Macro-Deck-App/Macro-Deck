using System.Text.Json;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Tests.UnitTests.Themes;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;

namespace MacroDeckHost.Tests.UnitTests.Mcp;

public partial class McpEndpointTests
{
	[Test]
	public async Task The_catalog_example_is_a_theme_that_can_be_created_as_it_is()
	{
		await using var client = await ConnectWithToken();
		var catalog = await client.CallToolAsync("catalog", new Dictionary<string, object?> { ["kind"] = "theme" });
		var theme = catalog.StructuredContent!.Value.GetProperty("theme");
		var everything = await client.CallToolAsync("catalog", new Dictionary<string, object?>());

		var result = await Apply(client,
			[Change("create", "theme", data: new { name = "Example", document = theme.GetProperty("example") })]);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(result.GetProperty("applied").GetBoolean(), Is.True, result.GetRawText());
			Assert.That(theme.GetProperty("layout").GetProperty("navigation").GetArrayLength(), Is.Positive);
			Assert.That(theme.GetProperty("metrics").GetProperty("radius.medium").GetProperty("maximum").GetDouble(),
				Is.Positive);
			Assert.That(everything.StructuredContent!.Value.TryGetProperty("theme", out _), Is.False);
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task A_copy_of_a_built_in_theme_is_changed_used_and_undone()
	{
		await using var client = await ConnectWithToken();
		var before = await ActiveTheme();

		var created = await Apply(client,
		[
			Change("create",
				"theme",
				reference: "t",
				data: new
				{
					name = "My theme",
					copyOf = BuiltInThemes.MacroDeck2,
					document = Dark("#112233"),
					use = true
				})
		]);
		var id = Created(created, "t");
		var used = await ActiveTheme();
		var changed = await Apply(client, [Change("update", "theme", id, data: new { document = Dark("#445566") })]);
		var read = await Get(client, "themes", id);
		await Undo(client, changed);
		var reverted = await Get(client, "themes", id);
		await Undo(client, created);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(used, Is.EqualTo(id));
			Assert.That(read.GetProperty("inUse").GetBoolean(), Is.True);
			Assert.That(Background(read), Is.EqualTo("#445566").IgnoreCase);
			Assert.That(Background(reverted), Is.EqualTo("#112233").IgnoreCase);
			Assert.That(Themes().Contains(id), Is.False);
			Assert.That(await ActiveTheme(), Is.EqualTo(before));
		});
	}

	[Test]
	public async Task A_document_from_get_can_be_sent_back_as_a_new_theme()
	{
		await using var client = await ConnectWithToken();
		var id = await CreateTheme(client, Dark("#112233"));
		var document = (await Get(client, "themes", id)).GetProperty("document");

		var result = await Apply(client, [Change("create", "theme", reference: "t", data: new { document })]);

		Assert.That(Background(await Get(client, "themes", Created(result, "t"))), Is.EqualTo("#112233").IgnoreCase);
	}

	[Test]
	public async Task Deleting_the_theme_in_use_and_undoing_it_uses_it_again()
	{
		await using var client = await ConnectWithToken();
		var id = await CreateTheme(client, Dark("#112233"));
		await Apply(client, [Change("update", "theme", id, data: new { use = true })]);

		var delete = await Apply(client, [Change("delete", "theme", id)]);
		var without = await ActiveTheme();
		var undone = await Undo(client, delete);
		var active = await ActiveTheme();
		await Apply(client, [Change("delete", "theme", id)]);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(without, Is.Not.EqualTo(id));
			Assert.That(undone.GetProperty("problems").GetArrayLength(), Is.Zero, undone.GetRawText());
			Assert.That(active, Is.EqualTo(id));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task A_theme_from_the_store_can_be_used_and_copied_but_not_changed()
	{
		await using var client = await ConnectWithToken();
		var before = await ActiveTheme();
		var id = Themes()
			.InstallFromStore("com.acme.midnight",
				"1.0.0",
				ThemeTestFiles.Package("midnight", ThemeTestFiles.Theme("midnight"), []))
			.Theme!.Id;

		try
		{
			var read = await Get(client, "themes", id);
			var changed = await Apply(client,
				[Change("update", "theme", id, data: new { document = Dark("#112233") })]);
			var deleted = await Apply(client, [Change("delete", "theme", id)]);
			var copied = await Apply(client,
				[Change("create", "theme", reference: "t", data: new { name = "Copy", copyOf = id })]);
			var used = await Apply(client, [Change("update", "theme", id, data: new { use = true })]);
			var active = await ActiveTheme();
			await Undo(client, used);
			await Undo(client, copied);

			await Assert.MultipleAsync(async () =>
			{
				Assert.That(read.GetProperty("storePackageId").GetString(), Is.EqualTo("com.acme.midnight"));
				Assert.That(Codes(changed), Is.EqualTo(new[] { "READ_ONLY" }));
				Assert.That(Codes(deleted), Is.EqualTo(new[] { "READ_ONLY" }));
				Assert.That(copied.GetProperty("applied").GetBoolean(), Is.True, copied.GetRawText());
				Assert.That(active, Is.EqualTo(id));
				Assert.That(await ActiveTheme(), Is.EqualTo(before));
			});
		}
		finally
		{
			Themes().RemoveFromStore("com.acme.midnight");
		}
	}

	[Test]
	public async Task A_built_in_theme_can_be_used_but_not_changed()
	{
		await using var client = await ConnectWithToken();
		var before = await ActiveTheme();

		var changed = await Apply(client,
			[Change("update", "theme", BuiltInThemes.MacroDeck2, data: new { document = Dark("#112233") })]);
		var deleted = await Apply(client, [Change("delete", "theme", BuiltInThemes.MacroDeck2)]);
		var used = await Apply(client, [Change("update", "theme", BuiltInThemes.MacroDeck2, data: new { use = true })]);
		var active = await ActiveTheme();
		await Undo(client, used);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(Codes(changed), Is.EqualTo(new[] { "READ_ONLY" }));
			Assert.That(Codes(deleted), Is.EqualTo(new[] { "READ_ONLY" }));
			Assert.That(active, Is.EqualTo(BuiltInThemes.MacroDeck2));
			Assert.That(await ActiveTheme(), Is.EqualTo(before));
		});
	}

	[Test]
	public async Task Values_Macro_Deck_cannot_use_are_named_and_nothing_is_stored()
	{
		await using var client = await ConnectWithToken();
		var themes = Themes().List().Count;

		var result = await Apply(client,
		[
			Change("create",
				"theme",
				data: new
				{
					name = "Wrong",
					document = new Dictionary<string, object?>
					{
						["metrics"] = new Dictionary<string, object?> { ["radius.medium"] = 100000 },
						["layout"] = new Dictionary<string, object?> { ["navigation"] = "sideways" }
					}
				})
		]);
		var paths = result.GetProperty("problems")
			.EnumerateArray()
			.Select(problem => problem.GetProperty("path").GetString())
			.ToList();

		await Assert.MultipleAsync(() =>
		{
			Assert.That(paths,
				Is.EquivalentTo(new[] { "data.document.metrics.radius.medium", "data.document.layout.navigation" }));
			Assert.That(Themes().List(), Has.Count.EqualTo(themes));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task A_dry_run_checks_a_copy_of_a_theme_from_the_same_batch()
	{
		await using var client = await ConnectWithToken();
		var source = Change("create",
			"theme",
			reference: "a",
			data: new
			{
				name = "First", document = new { accent = new { muted = new { color = "#2F6FEC", opacity = 0.2 } } }
			});

		var partial = await Apply(client,
			[
				source,
				Change("create",
					"theme",
					data: new
					{
						name = "Second",
						copyOf = "@a",
						document = new { accent = new { muted = new { opacity = 0.5 } } }
					})
			],
			true);
		var wrong = await Apply(client,
			[
				source,
				Change("create",
					"theme",
					data: new
					{
						name = "Second",
						copyOf = "@a",
						document = new { layout = new { navigation = "sideways" } }
					})
			],
			true);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(partial.GetProperty("valid").GetBoolean(), Is.True, partial.GetRawText());
			Assert.That(wrong.GetProperty("valid").GetBoolean(), Is.False);
			Assert.That(wrong.GetProperty("problems")[0].GetProperty("index").GetInt32(), Is.EqualTo(1));
			Assert.That(wrong.GetProperty("problems")[0].GetProperty("path").GetString(),
				Is.EqualTo("data.document.layout.navigation"));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task A_theme_picture_survives_the_clean_up_while_undo_needs_it()
	{
		await using var client = await ConnectWithToken();
		var added = await AddImage(client,
			new Dictionary<string, object?> { ["base64"] = Convert.ToBase64String(ThemeTestFiles.Png(40, 20)) });
		var imageId = added.StructuredContent!.Value.GetProperty("imageId").GetString();
		var id = await CreateTheme(client,
			new Dictionary<string, object?>
			{
				["variants"] = new Dictionary<string, object?>
				{
					["dark"] = new Dictionary<string, object?>
					{
						["images"] = new Dictionary<string, object?> { ["deck"] = new { file = imageId } }
					}
				}
			});
		var file = Themes().Source(id)!.Document.Variants["dark"].Images["deck"].File;
		var shown = await View(client, "themeImage", file);

		var delete = await Apply(client, [Change("delete", "theme", id)]);
		AgeThemeAssets();
		await CleanUpThemeAssets();
		var undone = await Undo(client, delete);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(shown.IsError, Is.Not.True);
			Assert.That(undone.GetProperty("problems").GetArrayLength(), Is.Zero, undone.GetRawText());
			Assert.That(_host.Services.GetRequiredService<IThemeAssetStore>().Size(file), Is.Not.Null);
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task The_history_entry_for_the_used_theme_is_not_something_a_client_can_change()
	{
		await using var client = await ConnectWithToken();

		var result = await Apply(client, [Change("update", "activeTheme", "x", data: new { use = true })]);

		Assert.That(Codes(result), Is.EqualTo(new[] { "INVALID_ARGUMENT" }));
	}

	private static void AgeThemeAssets()
	{
		var folder = Path.Combine(new Application.Paths.MacroDeckPaths().ThemesDirectory, "assets");
		foreach (var path in Directory.EnumerateFiles(folder))
		{
			File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-30));
		}
	}

	private async Task CleanUpThemeAssets()
	{
		using var scope = _host.Services.CreateScope();
		var held = scope.ServiceProvider.GetRequiredService<IThemeAssetHolders>().HeldAssets();
		Assert.That(held, Is.Not.Null);
		Themes().RemoveUnusedAssets(held!);
	}

	private IThemeCatalog Themes()
	{
		return _host.Services.GetRequiredService<IThemeCatalog>();
	}

	private async Task<string> ActiveTheme()
	{
		using var scope = _host.Services.CreateScope();
		var appearance = await scope.ServiceProvider.GetRequiredService<IAppPreferenceService>().GetAppearance();
		return appearance.Theme?.Id ?? BuiltInThemes.MacroDeck3;
	}

	private static async Task<string> CreateTheme(McpClient client, object document)
	{
		return Created(await Apply(client,
				[Change("create", "theme", reference: "t", data: new { name = "Theme", document })]),
			"t");
	}

	private static Dictionary<string, object?> Dark(string background)
	{
		return new Dictionary<string, object?>
		{
			["variants"] = new Dictionary<string, object?>
			{
				["dark"] = new Dictionary<string, object?>
				{
					["colors"] = new Dictionary<string, object?> { ["background.primary"] = background }
				}
			}
		};
	}

	private static string? Background(JsonElement theme)
	{
		return theme.GetProperty("resolved")
			.GetProperty("variants")
			.GetProperty("dark")
			.GetProperty("colors")
			.GetProperty("background.primary")
			.GetProperty("color")
			.GetString();
	}
}
