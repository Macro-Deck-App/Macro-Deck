using System.Text.Json;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Icons;
using MacroDeckHost.Application.Mcp;
using MacroDeckHost.Application.Mcp.Assets;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Infrastructure.BackgroundServices;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;

namespace MacroDeckHost.Tests.UnitTests.Mcp;

public partial class McpEndpointTests
{
	private IconProcessingBackgroundService? _iconProcessing;
	private int _pictureSeed;

	[Test]
	public async Task An_icon_pack_an_icon_and_a_widget_using_it_are_created_and_undone_in_one_batch()
	{
		await using var client = await ConnectWithIcons();
		var folderId = await CreateFolder(client);

		var result = await Apply(client,
		[
			Change("create", "iconPack", reference: "pack", data: new { name = "Streaming", author = "Me" }),
			Change("create",
				"icon",
				reference: "icon",
				data: new { iconPackId = "@pack", name = "Live", svg = NextSvg() }),
			Change("create",
				"widget",
				data: new
				{
					folderId = folderId.ToString(),
					type = WidgetTypeIds.ActionButton,
					positionX = 0,
					positionY = 0,
					width = 1,
					height = 1,
					data = new { icon = new { type = "icon-pack", reference = "@icon" } }
				})
		]);
		var packId = Created(result, "pack");
		var iconId = Created(result, "icon");
		var pack = await Get(client, "iconPacks", packId);
		var icon = await Get(client, "icons", iconId);
		var widgetData = Folders()
			.GetAllFolders()
			.SelectMany(folder => folder.Widgets)
			.Single(widget => widget.FolderId == folderId)
			.Data;
		var undone = await Undo(client, result);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(pack.GetProperty("name").GetString(), Is.EqualTo("Streaming"));
			Assert.That(pack.GetProperty("iconCount").GetInt32(), Is.EqualTo(1));
			Assert.That(pack.GetProperty("readOnly").GetBoolean(), Is.False);
			Assert.That(icon.GetProperty("state").GetString(), Is.EqualTo("ready"));
			Assert.That(icon.GetProperty("reference").GetProperty("type").GetString(), Is.EqualTo("icon-pack"));
			Assert.That(widgetData, Does.Contain(icon.GetProperty("reference").GetProperty("reference").GetString()!));
			Assert.That(undone.GetProperty("problems").GetArrayLength(), Is.Zero);
			Assert.That(Icons().GetPackById(Guid.Parse(packId)), Is.Null);
			Assert.That(Icons().GetIconById(Guid.Parse(iconId)), Is.Null);
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task A_dry_run_creates_no_icon_pack_and_no_icon()
	{
		await using var client = await ConnectWithIcons();
		var packs = Icons().GetAllPacks().Count;

		var result = await Apply(client,
			[
				Change("create", "iconPack", reference: "pack", data: new { name = "Not yet" }),
				Change("create", "icon", data: new { iconPackId = "@pack", name = "Not yet", svg = NextSvg() })
			],
			true);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(result.GetProperty("valid").GetBoolean(), Is.True, result.GetRawText());
			Assert.That(result.GetProperty("applied").GetBoolean(), Is.False);
			Assert.That(Icons().GetAllPacks(), Has.Count.EqualTo(packs));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task A_deleted_pack_comes_back_with_its_ids_its_icons_and_their_pictures()
	{
		await using var client = await ConnectWithIcons();
		var (packId, iconId) = await CreatePackWithIcon(client);
		var picture = await ViewIcon(client, iconId);

		var delete = await Apply(client, [Change("delete", "iconPack", packId)]);
		var gone = Icons().GetIconById(Guid.Parse(iconId));
		var undone = await Undo(client, delete);
		var restored = await ViewIcon(client, iconId);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(gone, Is.Null);
			Assert.That(undone.GetProperty("problems").GetArrayLength(), Is.Zero, undone.GetRawText());
			Assert.That(Icons().GetIconById(Guid.Parse(iconId))?.PackId, Is.EqualTo(Guid.Parse(packId)));
			Assert.That(restored, Is.EqualTo(picture));
			return Task.CompletedTask;
		});
	}

	[TestCase("iconPack")]
	[TestCase("icon")]
	public async Task A_dark_version_of_a_deleted_icon_comes_back_with_its_picture(string entity)
	{
		await using var client = await ConnectWithIcons();
		var (packId, iconId) = await CreatePackWithIcon(client);
		var picture = new byte[] { 1, 2, 3 };
		var dark = await AddDarkVersion(Guid.Parse(packId), Guid.Parse(iconId), picture);

		var deleted = await Apply(client, [Change("delete", entity, entity == "icon" ? iconId : packId)]);
		var goneMeanwhile = Icons().GetIconById(dark) is null;
		var undone = await Undo(client, deleted);
		await using var stored = Storage().OpenVariant(Guid.Parse(packId), dark, IconVariants.Master);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(goneMeanwhile, Is.True);
			Assert.That(undone.GetProperty("problems").GetArrayLength(), Is.Zero);
			Assert.That(Icons().GetAppearances(Guid.Parse(iconId)).Select(icon => icon.Id), Is.EqualTo(new[] { dark }));
			Assert.That(stored, Is.Not.Null);
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task Renaming_and_deleting_an_icon_can_be_undone()
	{
		await using var client = await ConnectWithIcons();
		var (_, iconId) = await CreatePackWithIcon(client);
		var picture = await ViewIcon(client, iconId);

		var rename = await Apply(client, [Change("update", "icon", iconId, data: new { name = "Renamed" })]);
		var renamed = Icons().GetIconById(Guid.Parse(iconId))!.Name;
		await Undo(client, rename);
		var named = Icons().GetIconById(Guid.Parse(iconId))!.Name;
		var delete = await Apply(client, [Change("delete", "icon", iconId)]);
		await Undo(client, delete);
		var restored = await ViewIcon(client, iconId);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(renamed, Is.EqualTo("Renamed"));
			Assert.That(named, Is.EqualTo("Icon"));
			Assert.That(restored, Is.EqualTo(picture));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task A_picture_already_in_the_pack_is_reported_and_survives_an_undo()
	{
		await using var client = await ConnectWithIcons();
		var svg = NextSvg();
		var (packId, iconId) = await CreatePackWithIcon(client, svg);

		var again = await Apply(client,
			[Change("create", "icon", reference: "again", data: new { iconPackId = packId, name = "Twin", svg })]);
		await client.CallToolAsync("undo",
			new Dictionary<string, object?> { ["batchId"] = again.GetProperty("batchId").GetString() });

		await Assert.MultipleAsync(() =>
		{
			Assert.That(Created(again, "again"), Is.EqualTo(iconId));
			Assert.That(again.GetProperty("reused")[0].GetProperty("id").GetString(), Is.EqualTo(iconId));
			Assert.That(Icons().GetIconById(Guid.Parse(iconId)), Is.Not.Null);
			return Task.CompletedTask;
		});
	}

	[TestCase("update", "iconPack")]
	[TestCase("delete", "iconPack")]
	[TestCase("create", "icon")]
	[TestCase("update", "icon")]
	[TestCase("delete", "icon")]
	public async Task A_pack_the_user_does_not_own_cannot_be_changed(string op, string entity)
	{
		await using var client = await ConnectWithIcons();
		var pack = new IconPackEntity
		{
			Id = Guid.CreateVersion7(),
			Name = "From elsewhere",
			IsReadOnly = true,
			CreatedAt = DateTime.UtcNow
		};
		var icon = new IconEntity
		{
			Id = Guid.CreateVersion7(),
			PackId = pack.Id,
			Name = "Fixed",
			ProcessingState = IconProcessingState.Ready,
			CreatedAt = DateTime.UtcNow
		};
		await Icons().AddOrUpdatePack(pack);
		await Icons().AddIcons(pack.Id, [icon]);

		object? data = (op, entity) switch
		{
			("create", _) => new { iconPackId = pack.Id.ToString(), name = "New", svg = NextSvg() },
			("update", _) => new { name = "Mine now" },
			_ => null
		};
		var id = op == "create" ? null : entity == "icon" ? icon.Id.ToString() : pack.Id.ToString();
		var result = await Apply(client, [Change(op, entity, id, data: data)]);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(Codes(result), Is.EqualTo(new[] { "READ_ONLY" }));
			Assert.That(Icons().GetPackById(pack.Id)?.Name, Is.EqualTo("From elsewhere"));
			Assert.That(Icons().GetIconsByPackId(pack.Id).Select(entry => entry.Name), Is.EqualTo(new[] { "Fixed" }));
			return Task.CompletedTask;
		});
	}

	[TestCase("svg", "<svg xmlns='http://www.w3.org/2000/svg'><broken")]
	[TestCase("base64", "not base64")]
	[TestCase("base64", "aGVsbG8gd29ybGQ=")]
	[TestCase("imageId", "0123456789abcdef0123456789abcdef")]
	public async Task A_picture_that_cannot_be_used_is_refused_and_nothing_is_written(string field, string value)
	{
		await using var client = await ConnectWithIcons();
		var packs = Icons().GetAllPacks().Count;

		var result = await Apply(client,
		[
			Change("create", "iconPack", reference: "pack", data: new { name = "Broken" }),
			Change("create",
				"icon",
				data: new Dictionary<string, object?> { ["iconPackId"] = "@pack", ["name"] = "X", [field] = value })
		]);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(Codes(result), Is.EqualTo(new[] { "INVALID_IMAGE" }));
			Assert.That(Icons().GetAllPacks(), Has.Count.EqualTo(packs));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task Undo_leaves_an_icon_that_was_changed_since()
	{
		await using var client = await ConnectWithIcons();
		var (packId, _) = await CreatePackWithIcon(client);
		var added = await Apply(client,
		[
			Change("create", "icon", reference: "i", data: new { iconPackId = packId, name = "New", svg = NextSvg() })
		]);
		var iconId = Guid.Parse(Created(added, "i"));
		using (var scope = _host.Services.CreateScope())
		{
			await scope.ServiceProvider.GetRequiredService<IIconService>().Rename(iconId, "By the user");
		}

		var undone = await Undo(client, added);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(Codes(undone), Is.EqualTo(new[] { "ENTITY_CHANGED_SINCE" }));
			Assert.That(Icons().GetIconById(iconId)?.Name, Is.EqualTo("By the user"));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task Icons_can_be_searched_in_pages()
	{
		await using var client = await ConnectWithIcons();
		var (packId, _) = await CreatePackWithIcon(client);
		await Apply(client,
			Enumerable.Range(1, 3)
				.Select(index => Change("create",
					"icon",
					data: new { iconPackId = packId, name = $"Camera {index}", svg = NextSvg() }))
				.ToArray());

		var result = await client.CallToolAsync("list",
			new Dictionary<string, object?>
			{
				["entity"] = "Icons",
				["iconPackId"] = packId,
				["search"] = "camera",
				["offset"] = 1,
				["limit"] = 1
			});
		var page = result.StructuredContent!.Value;

		await Assert.MultipleAsync(() =>
		{
			Assert.That(page.GetProperty("entity").GetString(), Is.EqualTo("icons"));
			Assert.That(page.GetProperty("total").GetInt32(), Is.EqualTo(3));
			Assert.That(page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()),
				Is.EqualTo(new[] { "Camera 2" }));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task Pictures_kept_for_undo_go_once_no_batch_needs_them()
	{
		await using var client = await ConnectWithIcons();
		var (_, iconId) = await CreatePackWithIcon(client);
		await Apply(client, [Change("delete", "icon", iconId)]);
		var kept = ArchivedIcon(iconId);
		_clock.Offset = TimeSpan.FromDays(31);
		try
		{
			using var scope = _host.Services.CreateScope();
			scope.ServiceProvider.GetRequiredService<IMcpJournal>().RemoveExpired();
			await scope.ServiceProvider.GetRequiredService<IMcpChangeSet>().RemoveUnusedArchives();
		}
		finally
		{
			_clock.Offset = TimeSpan.Zero;
		}

		await Assert.MultipleAsync(() =>
		{
			Assert.That(kept, Is.True);
			Assert.That(ArchivedIcon(iconId), Is.False);
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task Pictures_kept_for_undo_stay_while_the_history_cannot_be_read()
	{
		await using var client = await ConnectWithIcons();
		var (_, iconId) = await CreatePackWithIcon(client);
		var deleted = await Apply(client, [Change("delete", "icon", iconId)]);
		var files = Directory.GetFiles(McpDataDirectory.Of(new MacroDeckPaths()),
			$"{IMcpStateStore.JournalDocument}*");
		var contents = files.Select(File.ReadAllBytes).ToArray();
		foreach (var file in files)
		{
			await File.WriteAllTextAsync(file, "{ damaged");
		}

		using (var scope = _host.Services.CreateScope())
		{
			await scope.ServiceProvider.GetRequiredService<IMcpChangeSet>().RemoveUnusedArchives();
		}

		foreach (var (file, content) in files.Zip(contents))
		{
			await File.WriteAllBytesAsync(file, content);
		}

		var undone = await Undo(client, deleted);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(files, Is.Not.Empty);
			Assert.That(undone.GetProperty("problems").GetArrayLength(), Is.Zero);
			Assert.That(Icons().GetIconById(Guid.Parse(iconId)), Is.Not.Null);
			return Task.CompletedTask;
		});
	}

	private static bool ArchivedIcon(string iconId)
	{
		var directory = McpIconArchive.DirectoryOf(new MacroDeckPaths());
		return Directory.Exists(directory)
			&& Directory.EnumerateDirectories(directory, Guid.Parse(iconId).ToString("N"), SearchOption.AllDirectories)
				.Any();
	}

	private async Task<McpClient> ConnectWithIcons()
	{
		if (_iconProcessing is null)
		{
			await Icons().InitializeCache();
			_iconProcessing = ActivatorUtilities.CreateInstance<IconProcessingBackgroundService>(_host.Services);
			await _iconProcessing.StartAsync(CancellationToken.None);
		}

		return await ConnectWithToken();
	}

	private async Task<Guid> AddDarkVersion(Guid packId, Guid iconId, byte[] picture)
	{
		var version = new IconEntity
		{
			Id = Guid.CreateVersion7(),
			PackId = packId,
			Name = "Icon",
			ProcessingState = IconProcessingState.Ready,
			AppearanceOfId = iconId,
			AppearanceTraits = new Dictionary<string, string> { ["colorScheme"] = "dark" },
			CreatedAt = DateTime.UtcNow
		};
		await Icons().AddIcons(packId, [version]);
		await Storage().WriteVariant(packId, version.Id, IconVariants.Master, picture, CancellationToken.None);
		return version.Id;
	}

	private IIconStorage Storage()
	{
		return _host.Services.GetRequiredService<IIconStorage>();
	}

	private async Task StopIcons()
	{
		if (_iconProcessing is { } service)
		{
			await service.StopAsync(CancellationToken.None);
			service.Dispose();
		}
	}

	private IIconPackCache Icons()
	{
		return _host.Services.GetRequiredService<IIconPackCache>();
	}

	private async Task<(string PackId, string IconId)> CreatePackWithIcon(McpClient client, string? svg = null)
	{
		var result = await Apply(client,
		[
			Change("create", "iconPack", reference: "pack", data: new { name = "Pack" }),
			Change("create",
				"icon",
				reference: "icon",
				data: new { iconPackId = "@pack", name = "Icon", svg = svg ?? NextSvg() })
		]);
		return (Created(result, "pack"), Created(result, "icon"));
	}

	// Every picture differs, because a pack holds the same picture only once.
	private string NextSvg()
	{
		return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 200 200\"><rect width=\"{++_pictureSeed}\" "
			+ "height=\"200\" fill=\"#ff0000\"/></svg>";
	}

	private static string Created(JsonElement result, string reference)
	{
		Assert.That(result.GetProperty("applied").GetBoolean(), Is.True, result.GetRawText());
		return result.GetProperty("createdIds").GetProperty(reference).GetString()!;
	}

	private static async Task<JsonElement> Undo(McpClient client, JsonElement applied)
	{
		var result = await client.CallToolAsync("undo",
			new Dictionary<string, object?> { ["batchId"] = applied.GetProperty("batchId").GetString() });
		Assert.That(result.IsError, Is.Not.True, JsonSerializer.Serialize(result));
		return result.StructuredContent!.Value;
	}

	private static async Task<JsonElement> Get(McpClient client, string entity, string id)
	{
		var result = await client.CallToolAsync("get",
			new Dictionary<string, object?> { ["entity"] = entity, ["id"] = id });
		Assert.That(result.IsError, Is.Not.True, JsonSerializer.Serialize(result));
		return result.StructuredContent!.Value.GetProperty("item");
	}
}
