using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MacroDeck.Localization;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Themes;
using Serilog;
using static MacroDeckHost.Application.Mcp.McpChangeData;

namespace MacroDeckHost.Application.Mcp.Assets;

public sealed partial class McpThemeChanges : IMcpAssetChanges
{
	private const string DocumentPath = "data.document";
	private const string EnglishCulture = "en";

	private static readonly string[] _newThemeFields = ["name", "document", "copyOf", "use"];
	private static readonly string[] _themeFields = ["name", "document", "use"];

	private readonly IThemeCatalog _themes;
	private readonly IThemeManager _manager;
	private readonly IThemeAssetStore _assets;
	private readonly IThemeImageProcessor _processor;
	private readonly IAppPreferenceService _preferences;
	private readonly IMcpImageStore _images;
	private readonly ILocalizationResolver _localization;
	private readonly ILogger _logger;

	public McpThemeChanges(
		IThemeCatalog themes,
		IThemeManager manager,
		IThemeAssetStore assets,
		IThemeImageProcessor processor,
		IAppPreferenceService preferences,
		IMcpImageStore images,
		ILocalizationResolver localization,
		ILogger logger)
	{
		_themes = themes;
		_manager = manager;
		_assets = assets;
		_processor = processor;
		_preferences = preferences;
		_images = images;
		_localization = localization;
		_logger = logger.ForContext<McpThemeChanges>();
	}

	public bool Covers(string entity)
	{
		return entity == McpEntities.ActiveTheme || McpEntities.Canonical(entity) == McpEntities.Theme;
	}

	public async Task Validate(string op, McpChange change, McpValidationContext context)
	{
		// The canonical entity names never include the journal's own one, which a client could otherwise send.
		if (McpEntities.Canonical(change.Entity) != McpEntities.Theme)
		{
			context.Problem("entity", McpProblemCodes.InvalidArgument, McpEntities.Unknown);
			return;
		}

		if (op != McpChangeOps.Create && RefusedAsRef(change.Id, context))
		{
			return;
		}

		if (op == McpChangeOps.Delete)
		{
			if (TargetProblem(change) is { } problem)
			{
				context.Problem(problem.Path, problem.Code, problem.Message);
			}

			return;
		}

		var data = change.Data;
		ReportUnknownFields(data, op == McpChangeOps.Create ? _newThemeFields : _themeFields, context);
		if (Has(data, "use") && Bool(data, "use") is null)
		{
			context.Problem("data.use", McpProblemCodes.InvalidData, "use must be true or false.");
		}

		if (Str(data, "copyOf") is { } source && IsRef(source))
		{
			Exists(source, McpEntities.Theme, context, _ => false);
			// Without a draft the referenced theme has problems of its own, which are already reported.
			if (!context.ThemeDrafts.ContainsKey(source[RefPrefix.Length..]))
			{
				return;
			}
		}

		if (op == McpChangeOps.Update && OnlyUses(change))
		{
			if (Target(change) is null)
			{
				context.Problem("id", McpProblemCodes.NotFound, "No theme with that id.");
			}

			return;
		}

		var draft = await Prepare(op, change, context.TokenId, context.ThemeDrafts);
		foreach (var problem in draft.Problems)
		{
			context.Problem(problem.Path, problem.Code, problem.Message);
		}

		if (change.Ref is { Length: > 0 } reference && draft is { Document: { } document, Problems.Count: 0 })
		{
			context.ThemeDrafts.TryAdd(reference, document);
		}
	}

	public async Task<McpAssetOutcome> Apply(McpAssetBatch batch, int index, McpChange change)
	{
		var items = new List<McpJournalItem>();
		try
		{
			return NormalizeOp(change.Op) == McpChangeOps.Delete
				? await Delete(items, index, change)
				: await Write(items, batch, index, change);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "A theme change of an AI client could not be stored");
			return Failed(items,
				index,
				new DraftProblem("", McpProblemCodes.ApplyFailed, "The theme could not be stored."));
		}
	}

	public Task<McpProblem?> Settle(McpAssetBatch batch)
	{
		return Task.FromResult<McpProblem?>(null);
	}

	public async Task<string?> Fingerprint(McpJournalItem item)
	{
		if (item.Entity == McpEntities.ActiveTheme)
		{
			return await ActiveId();
		}

		return Own(item.Key) is { } document ? McpJournal.Fingerprint(Snapshot(document)) : null;
	}

	public async Task<McpRestoreResult> Restore(McpJournalItem item)
	{
		try
		{
			return await RestoreItem(item) ? McpRestoreResult.Restored : McpRestoreResult.Failed;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "Undoing a theme change failed");
			return McpRestoreResult.Failed;
		}
	}

	private async Task<bool> RestoreItem(McpJournalItem item)
	{
		if (item.Entity == McpEntities.ActiveTheme)
		{
			return item.Before?.GetString() is { } previous
				&& await _manager.Use(previous, CancellationToken.None) is not null;
		}

		if (item.Key is not { } id)
		{
			return false;
		}

		if (item.Operation == McpJournalOperation.Created)
		{
			return await _manager.Delete(id, CancellationToken.None);
		}

		return item.Before is { } before
			&& (await _manager.Save(id, Encoding.UTF8.GetBytes(before.GetRawText()), CancellationToken.None)).Theme
			is not null;
	}

	private async Task<McpAssetOutcome> Write(
		List<McpJournalItem> items,
		McpAssetBatch batch,
		int index,
		McpChange change)
	{
		var create = NormalizeOp(change.Op) == McpChangeOps.Create;
		string id;
		if (!create && OnlyUses(change))
		{
			if (Target(change) is not { } target)
			{
				return Failed(items, index, new DraftProblem("id", McpProblemCodes.NotFound, "No theme with that id."));
			}

			id = target;
		}
		else
		{
			var draft = await Prepare(NormalizeOp(change.Op), change, batch.TokenId, null);
			if (draft is not { Id: { } draftId, Document: { } document, Problems.Count: 0 })
			{
				return Failed(items, index, draft.Problems[0]);
			}

			id = draftId;
			var before = create ? null : Own(id);
			var (stored, problem) = await StorePictures(document, draft.Pictures);
			if (stored is null)
			{
				return Failed(items, index, problem!);
			}

			var saved = await _manager.Save(id, ThemeDocumentWriter.Write(stored), CancellationToken.None);
			if (saved.Theme is null)
			{
				return Failed(items, index, Rejected(saved.Rejection));
			}

			items.Add(new McpJournalItem
			{
				Entity = McpEntities.Theme,
				Id = Guid.Empty,
				Key = id,
				Operation = create ? McpJournalOperation.Created : McpJournalOperation.Updated,
				Before = before is null ? null : Snapshot(before)
			});
			batch.UsedImages.UnionWith(draft.Pictures.Values.Select(picture => picture.ImageId!));
		}

		if (Bool(change.Data, "use") == true && await ActiveId() is var active && active != id)
		{
			if (await _manager.Use(id, CancellationToken.None) is null)
			{
				return Failed(items,
					index,
					new DraftProblem("data.use", McpProblemCodes.ApplyFailed, "The theme could not be used."));
			}

			items.Add(SwitchedFrom(active, id));
		}

		return new McpAssetOutcome(items, create ? id : null, null);
	}

	private async Task<McpAssetOutcome> Delete(List<McpJournalItem> items, int index, McpChange change)
	{
		if (TargetProblem(change) is { } problem)
		{
			return Failed(items, index, problem);
		}

		var id = change.Id!.Trim();
		var before = Snapshot(Own(id)!);
		var active = await ActiveId();
		if (!await _manager.Delete(id, CancellationToken.None))
		{
			return Failed(items,
				index,
				new DraftProblem("id", McpProblemCodes.ApplyFailed, "The theme could not be deleted."));
		}

		// Undo runs backwards: the theme has to be back before it can be used again.
		if (active == id)
		{
			items.Add(SwitchedFrom(active, id));
		}

		items.Add(new McpJournalItem
		{
			Entity = McpEntities.Theme,
			Id = Guid.Empty,
			Key = id,
			Operation = McpJournalOperation.Deleted,
			Before = before
		});
		return new McpAssetOutcome(items, null, null);
	}

	private async Task<ThemeDraft> Prepare(
		string op,
		McpChange change,
		Guid tokenId,
		IReadOnlyDictionary<string, ThemeDocument>? drafts)
	{
		var draft = new ThemeDraft();
		var data = change.Data;
		if (Has(data, "document")
			&& data!.Value.GetProperty("document").ValueKind != JsonValueKind.Object)
		{
			draft.Problem(DocumentPath, McpProblemCodes.InvalidData, "document must be a JSON object.");
			return draft;
		}

		if (Has(data, "name") && Str(data, "name") is null)
		{
			draft.Problem("data.name", McpProblemCodes.InvalidData, "name must be a text.");
			return draft;
		}

		JsonObject json;
		if (op == McpChangeOps.Create)
		{
			if (Base(data, draft, drafts) is not { } start)
			{
				return draft;
			}

			json = start;
		}
		else
		{
			if (TargetProblem(change) is { } problem)
			{
				draft.Problems.Add(problem);
				return draft;
			}

			if (!Has(data, "document") && !Has(data, "name"))
			{
				draft.Problem("data", McpProblemCodes.InvalidData, "Give document, name or use.");
				return draft;
			}

			draft.Id = change.Id!.Trim();
			json = Parse(Own(draft.Id)!);
		}

		Merge(json, data, draft);
		if (draft.Problems.Count == 0)
		{
			await TakePictures(json, draft, tokenId);
			Read(json, draft);
		}

		return draft;
	}

	private JsonObject? Base(
		JsonElement? data,
		ThemeDraft draft,
		IReadOnlyDictionary<string, ThemeDocument>? drafts)
	{
		if (!Has(data, "copyOf"))
		{
			return [];
		}

		var copyOf = Str(data, "copyOf");
		if (IsRef(copyOf) && drafts?.GetValueOrDefault(copyOf![RefPrefix.Length..]) is { } declared)
		{
			return Parse(declared with { Preview = null });
		}

		if (copyOf?.Trim() is not { } id || _themes.Source(id) is not { } source)
		{
			draft.Problem("data.copyOf",
				McpProblemCodes.NotFound,
				"copyOf must be a theme id from list with entity themes.");
			return null;
		}

		return source.BuiltIn
			? new JsonObject { ["extends"] = id }
			: Parse(source.Document with { Preview = null });
	}

	private static void Merge(JsonObject json, JsonElement? data, ThemeDraft draft)
	{
		var copied = Has(data, "copyOf");
		if (Has(data, "document"))
		{
			var patch = data!.Value.GetProperty("document");
			if (patch.TryGetProperty("id", out var given)
				&& (given.ValueKind != JsonValueKind.String || given.GetString() != draft.Id))
			{
				draft.Problem($"{DocumentPath}.id",
					McpProblemCodes.InvalidData,
					"Macro Deck makes the id of a theme, and it never changes. Leave id out.");
				return;
			}

			if (draft.Id is null && copied && !Has(patch, "name"))
			{
				json.Remove("name");
			}

			MergePatch(json, patch);
		}
		else if (draft.Id is null)
		{
			json.Remove("name");
		}

		if (Str(data, "name") is { } name)
		{
			json["name"] = name;
		}

		if (json["name"] is not JsonValue value || !value.TryGetValue<string>(out var text) || text.Trim().Length == 0)
		{
			draft.Problem("data.name", McpProblemCodes.InvalidData, "A theme needs a name.");
			return;
		}

		if (!json.ContainsKey("schemaVersion"))
		{
			json["schemaVersion"] = ThemeDocumentReader.SchemaVersion;
		}

		draft.Id ??= McpThemeId.Create(text);
		json["id"] = draft.Id;
	}

	// RFC 7396. Written out, because JsonNode refuses an object that names a property twice.
	private static void MergePatch(JsonObject target, JsonElement patch)
	{
		foreach (var property in patch.EnumerateObject())
		{
			switch (property.Value.ValueKind)
			{
				case JsonValueKind.Null:
					target.Remove(property.Name);
					break;
				case JsonValueKind.Object:
					if (target[property.Name] is not JsonObject child)
					{
						child = [];
						target[property.Name] = child;
					}

					MergePatch(child, property.Value);
					break;
				default:
					target[property.Name] = JsonNode.Parse(property.Value.GetRawText());
					break;
			}
		}
	}

	private async Task TakePictures(JsonObject json, ThemeDraft draft, Guid tokenId)
	{
		foreach (var (holder, name, path, kind) in PictureHolders(json))
		{
			if (holder[name] is not JsonValue value
				|| !value.TryGetValue<string>(out var imageId)
				|| !ImageIdRegex().IsMatch(imageId)
				|| draft.Pictures.ContainsKey(imageId + kind))
			{
				continue;
			}

			if (_images.Find(tokenId, imageId) is not { } image || _images.Read(tokenId, imageId) is not { } content)
			{
				draft.Problem($"{DocumentPath}.{path}",
					McpProblemCodes.InvalidImage,
					McpPictureInput.Missing(_images, tokenId, imageId));
				continue;
			}

			var normalized = content.Length > ThemePackageLimits.MaxAssetBytes
				? null
				: await _processor.Normalize(content, image.FileName, kind, CancellationToken.None);
			if (normalized is not { } picture || picture.Length > ThemePackageLimits.MaxAssetBytes)
			{
				var tooLarge = normalized is not null || content.Length > ThemePackageLimits.MaxAssetBytes;
				draft.Problem($"{DocumentPath}.{path}",
					McpProblemCodes.InvalidImage,
					McpPictureTexts.DescribeForTheme(tooLarge
						? ThemeAssetRejection.TooLarge
						: ThemeAssetRejection.InvalidImage));
				continue;
			}

			draft.Pictures[imageId + kind] = new DraftPicture(imageId, image.FileName, content, picture.Length, path);
		}
	}

	private static IEnumerable<(JsonObject Holder, string Name, string Path, ThemeAssetKind Kind)> PictureHolders(
		JsonObject json)
	{
		if (json.ContainsKey("preview"))
		{
			yield return (json, "preview", "preview", ThemeAssetKind.Image);
		}

		foreach (var name in (json["icons"] as JsonObject)?.Select(icon => icon.Key).ToList() ?? [])
		{
			yield return ((JsonObject)json["icons"]!, name, $"icons.{name}", ThemeAssetKind.Icon);
		}

		foreach (var (mode, variant) in json["variants"] as JsonObject ?? [])
		{
			foreach (var (slot, image) in (variant as JsonObject)?["images"] as JsonObject ?? [])
			{
				if (image is JsonObject holder && holder.ContainsKey("file"))
				{
					yield return (holder, "file", $"variants.{mode}.images.{slot}", ThemeAssetKind.Image);
				}
			}
		}
	}

	private void Read(JsonObject json, ThemeDraft draft)
	{
		var read = ThemeDocumentReader.Read(Encoding.UTF8.GetBytes(json.ToJsonString()));
		if (read.Document is not { } document)
		{
			draft.Problems.Add(Rejected(read.Rejection));
			return;
		}

		foreach (var path in read.IgnoredPaths)
		{
			draft.Problem($"{DocumentPath}.{path}",
				McpProblemCodes.InvalidData,
				"Macro Deck cannot use this value. catalog with kind theme lists the names and values it knows.");
		}

		long size = 0;
		foreach (var use in ThemeAssets.Uses(document))
		{
			if (draft.Pictures.TryGetValue(use.File + use.Kind, out var picture))
			{
				size += picture.Size;
			}
			else if (_assets.Size(use.File) is { } stored)
			{
				size += stored;
			}
			else if (!ImageIdRegex().IsMatch(use.File))
			{
				draft.Problem($"{DocumentPath}.{use.ValuePath}",
					McpProblemCodes.InvalidImage,
					"There is no theme picture with this name. Add one with add_image and name its imageId here.");
			}
		}

		if (size > ThemePackageLimits.MaxThemeAssetBytes)
		{
			draft.Problems.Add(Rejected(ThemeRejection.AssetsTooLarge));
		}

		draft.Document = document;
	}

	private async Task<(ThemeDocument? Document, DraftProblem? Problem)> StorePictures(
		ThemeDocument document,
		IReadOnlyDictionary<string, DraftPicture> pictures)
	{
		var files = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var use in ThemeAssets.Uses(document))
		{
			var key = use.File + use.Kind;
			if (files.ContainsKey(key) || !pictures.TryGetValue(key, out var picture))
			{
				continue;
			}

			var added = await _manager.AddAsset(picture.Content, picture.FileName, use.Kind, CancellationToken.None);
			if (added.File is not { } file)
			{
				return (null,
					new DraftProblem($"{DocumentPath}.{picture.Path}",
						McpProblemCodes.InvalidImage,
						McpPictureTexts.DescribeForTheme(added.Rejection)));
			}

			files[key] = file;
		}

		return (ThemeAssets.Replace(document, use => files.GetValueOrDefault(use.File + use.Kind, use.File)), null);
	}

	private DraftProblem? TargetProblem(McpChange change)
	{
		if (Target(change) is not { } id)
		{
			return new DraftProblem("id", McpProblemCodes.NotFound, "No theme with that id.");
		}

		if (BuiltInThemes.IsBuiltIn(id))
		{
			return new DraftProblem("id",
				McpProblemCodes.ReadOnly,
				"Built-in themes cannot be changed or deleted, only used. Create a copy with copyOf.");
		}

		return Own(id) is null
			? new DraftProblem("id",
				McpProblemCodes.ReadOnly,
				"Themes from the Store cannot be changed or deleted, only used. Create a copy with copyOf.")
			: null;
	}

	private string? Target(McpChange change)
	{
		var id = change.Id?.Trim();
		return id is not null && _themes.Contains(id) ? id : null;
	}

	private static bool OnlyUses(McpChange change)
	{
		return Bool(change.Data, "use") == true && !Has(change.Data, "document") && !Has(change.Data, "name");
	}

	private ThemeDocument? Own(string? id)
	{
		return id is not null && _themes.Source(id) is { BuiltIn: false, StorePackageId: null } source
			? source.Document
			: null;
	}

	private async Task<string> ActiveId()
	{
		return (await _preferences.GetAppearance()).Theme?.Id ?? BuiltInThemes.MacroDeck3;
	}

	private DraftProblem Rejected(ThemeRejection? rejection)
	{
		return new DraftProblem(DocumentPath,
			McpProblemCodes.InvalidData,
			_localization.Resolve(ThemeRejectionTexts.Describe(rejection), EnglishCulture) ?? string.Empty);
	}

	private static McpJournalItem SwitchedFrom(string previous, string id)
	{
		return new McpJournalItem
		{
			Entity = McpEntities.ActiveTheme,
			Id = Guid.Empty,
			Key = id,
			Operation = McpJournalOperation.Updated,
			Before = JsonSerializer.SerializeToElement(previous)
		};
	}

	private static JsonElement Snapshot(ThemeDocument document)
	{
		return JsonSerializer.Deserialize<JsonElement>(ThemeDocumentWriter.Write(document));
	}

	private static JsonObject Parse(ThemeDocument document)
	{
		return (JsonObject)JsonNode.Parse(ThemeDocumentWriter.Write(document))!;
	}

	private static McpAssetOutcome Failed(IReadOnlyList<McpJournalItem> items, int index, DraftProblem problem)
	{
		return new McpAssetOutcome(items, null, new McpProblem(index, problem.Path, problem.Code, problem.Message));
	}

	[GeneratedRegex(@"^[0-9a-f]{32}\z")]
	private static partial Regex ImageIdRegex();

	private sealed record DraftProblem(string Path, string Code, string Message);

	private sealed record DraftPicture(string ImageId, string FileName, byte[] Content, long Size, string Path);

	private sealed class ThemeDraft
	{
		public string? Id { get; set; }

		public ThemeDocument? Document { get; set; }

		public Dictionary<string, DraftPicture> Pictures { get; } = new(StringComparer.Ordinal);

		public List<DraftProblem> Problems { get; } = [];

		public void Problem(string path, string code, string message)
		{
			Problems.Add(new DraftProblem(path, code, message));
		}
	}
}
