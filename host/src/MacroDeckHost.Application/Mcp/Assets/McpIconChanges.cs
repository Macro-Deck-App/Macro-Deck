using System.Diagnostics;
using System.Text.Json;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Icons;
using MacroDeckHost.Application.Icons.Ownership;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using Mediator;
using Serilog;
using static MacroDeckHost.Application.Mcp.McpChangeData;

namespace MacroDeckHost.Application.Mcp.Assets;

public sealed class McpIconChanges : IMcpAssetChanges
{
	private const string PicturePath = "data.svg";

	private static readonly TimeSpan _settleBudget = TimeSpan.FromSeconds(30);
	private static readonly TimeSpan _settlePoll = TimeSpan.FromMilliseconds(50);
	private static readonly string[] _packFields = ["name", "description", "author"];
	private static readonly string[] _newIconFields = ["iconPackId", "name", "svg", "base64", "imageId"];
	private static readonly string[] _iconFields = ["name"];

	private readonly IIconPackCache _cache;
	private readonly IIconPackService _packs;
	private readonly IIconService _icons;
	private readonly IIconImportService _imports;
	private readonly IIconPackOwnerRegistry _owners;
	private readonly IMcpIconArchive _archive;
	private readonly IMcpImageStore _images;
	private readonly IMcpPictureReader _pictures;
	private readonly IMediator _mediator;
	private readonly ILogger _logger;

	public McpIconChanges(
		IIconPackCache cache,
		IIconPackService packs,
		IIconService icons,
		IIconImportService imports,
		IIconPackOwnerRegistry owners,
		IMcpIconArchive archive,
		IMcpImageStore images,
		IMcpPictureReader pictures,
		IMediator mediator,
		ILogger logger)
	{
		_cache = cache;
		_packs = packs;
		_icons = icons;
		_imports = imports;
		_owners = owners;
		_archive = archive;
		_images = images;
		_pictures = pictures;
		_mediator = mediator;
		_logger = logger.ForContext<McpIconChanges>();
	}

	public static bool IsReadOnly(IIconPackOwnerRegistry owners, IconPackEntity pack)
	{
		return owners.IsReadOnly(pack) || owners.Describe(pack).Kind != IconPackOwnerKind.User;
	}

	public bool Covers(string entity)
	{
		return McpEntities.Canonical(entity) is McpEntities.IconPack or McpEntities.Icon;
	}

	public async Task Validate(string op, McpChange change, McpValidationContext context)
	{
		if (McpEntities.Canonical(change.Entity) == McpEntities.IconPack)
		{
			ValidatePack(op, change, context);
		}
		else if (op == McpChangeOps.Create)
		{
			await ValidateNewIcon(change, context);
		}
		else
		{
			ValidateIcon(op, change, context);
		}
	}

	public async Task<McpAssetOutcome> Apply(McpAssetBatch batch, int index, McpChange change)
	{
		var pack = McpEntities.Canonical(change.Entity) == McpEntities.IconPack;
		try
		{
			return NormalizeOp(change.Op) switch
			{
				McpChangeOps.Create => pack
					? await CreatePack(index, change.Data)
					: await CreateIcon(batch, index, change.Data),
				McpChangeOps.Update => pack ? await UpdatePack(index, change) : await RenameIcon(index, change),
				_ => pack ? await DeletePack(batch, index, change) : await DeleteIcon(batch, index, change)
			};
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "An icon change of an AI client could not be stored");
			return McpAssetOutcome.Failed(index, McpProblemCodes.ApplyFailed, "The change could not be stored.");
		}
	}

	public async Task<McpProblem?> Settle(McpAssetBatch batch)
	{
		if (batch.UnsettledIcons.Count == 0)
		{
			return null;
		}

		await WaitUntilProcessed(batch, () => batch.UnsettledIcons.Keys.Any(IsPending));
		foreach (var (id, index) in batch.UnsettledIcons)
		{
			if (_cache.GetIconById(id) is { ProcessingState: IconProcessingState.Failed } failed)
			{
				return new McpProblem(index,
					PicturePath,
					McpProblemCodes.InvalidImage,
					failed.ProcessingError ?? McpPictureTexts.Describe(McpImageRejection.Unreadable));
			}
		}

		// An icon that needs longer stays: it appears as soon as it is ready.
		batch.UnsettledIcons.Clear();
		return null;
	}

	public Task<string?> Fingerprint(McpJournalItem item)
	{
		var state = item.Entity == McpEntities.IconPack
			? _cache.GetPackById(item.Id) is { } pack ? PackState(pack, item) : null
			: _cache.GetIconById(item.Id) is { } icon
				? IconState(icon)
				: null;
		return Task.FromResult(state is null
			? null
			: McpJournal.Fingerprint(JsonSerializer.SerializeToElement(state, McpJsonOptions.Default)));
	}

	public async Task<McpRestoreResult> Restore(McpJournalItem item)
	{
		try
		{
			var restored = item.Entity == McpEntities.IconPack ? await RestorePack(item) : await RestoreIcon(item);
			return restored ? McpRestoreResult.Restored : McpRestoreResult.Failed;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "Undoing a change of {Entity} {Id} failed", item.Entity, item.Id);
			return McpRestoreResult.Failed;
		}
	}

	private void ValidatePack(string op, McpChange change, McpValidationContext context)
	{
		if (op != McpChangeOps.Create)
		{
			if (!TryId(change.Id, context, out var id) || !TryOwnPack(id, "id", context, out var pack))
			{
				return;
			}

			if (op == McpChangeOps.Delete)
			{
				if (pack!.IsDefault)
				{
					context.Problem("id",
						McpProblemCodes.Unsupported,
						"The default icon pack cannot be deleted.");
				}

				return;
			}
		}

		ReportUnknownFields(change.Data, _packFields, context);
		foreach (var field in _packFields.Skip(1))
		{
			if (Has(change.Data, field) && !IsTextOrNull(change.Data, field))
			{
				context.Problem($"data.{field}", McpProblemCodes.InvalidData, $"{field} must be a text or null.");
			}
		}

		if (op == McpChangeOps.Create || Has(change.Data, "name"))
		{
			RequireName(change.Data, context);
		}
	}

	private async Task ValidateNewIcon(McpChange change, McpValidationContext context)
	{
		ReportUnknownFields(change.Data, _newIconFields, context);
		RequireName(change.Data, context);
		var packId = Str(change.Data, "iconPackId");
		if (!Exists(packId, McpEntities.IconPack, context, id => _cache.GetPackById(id) is not null))
		{
			context.Problem("data.iconPackId",
				McpProblemCodes.NotFound,
				"iconPackId must be an id from list with entity iconPacks.");
		}
		else if (Guid.TryParse(packId, out var id))
		{
			TryOwnPack(id, "data.iconPackId", context, out _);
		}

		var picture = McpPictureInput.FromData(change.Data, _images, context.TokenId);
		if (picture.Error is { } error)
		{
			context.Problem($"data.{picture.Path}", McpProblemCodes.InvalidImage, error);
		}
		else if (picture.ImageId is null
			&& await _pictures.Check(picture.Content, CancellationToken.None) is { } problem)
		{
			context.Problem($"data.{picture.Path}",
				McpProblemCodes.InvalidImage,
				McpPictureTexts.Describe(problem));
		}
	}

	private void ValidateIcon(string op, McpChange change, McpValidationContext context)
	{
		if (!TryId(change.Id, context, out var id))
		{
			return;
		}

		if (FindIcon(id) is not { } icon)
		{
			context.Problem("id", McpProblemCodes.NotFound, "No icon with that id.");
			return;
		}

		if (!TryOwnPack(icon.PackId, "id", context, out _) || op == McpChangeOps.Delete)
		{
			return;
		}

		ReportUnknownFields(change.Data, _iconFields, context);
		RequireName(change.Data, context);
	}

	private bool TryOwnPack(Guid id, string path, McpValidationContext context, out IconPackEntity? pack)
	{
		pack = _cache.GetPackById(id);
		if (pack is null)
		{
			context.Problem(path, McpProblemCodes.NotFound, "No icon pack with that id.");
			return false;
		}

		if (!IsReadOnly(_owners, pack))
		{
			return true;
		}

		context.Problem(path, McpProblemCodes.ReadOnly, ReadOnlyText(pack));
		return false;
	}

	private static string ReadOnlyText(IconPackEntity pack)
	{
		return $"The icon pack '{pack.Name}' belongs to the Store, a plugin or Macro Deck and cannot be changed. "
			+ "Create an own icon pack instead.";
	}

	private async Task<McpAssetOutcome> CreatePack(int index, JsonElement? data)
	{
		var result = await _packs.Create(Str(data, "name") ?? string.Empty,
			Str(data, "description"),
			Str(data, "author"),
			null);
		return result.Data is { } pack
			? Changed(McpEntities.IconPack, pack.Id, McpJournalOperation.Created, null, pack.Id.ToString())
			: McpAssetOutcome.Failed(index,
				McpProblemCodes.ApplyFailed,
				result.ErrorMessage ?? "The icon pack could not be created.");
	}

	private async Task<McpAssetOutcome> UpdatePack(int index, McpChange change)
	{
		if (OwnPack(change.Id) is not { } pack)
		{
			return Gone(index, "icon pack");
		}

		var before = JsonSerializer.SerializeToElement(new PackSnapshot(pack, []), McpJsonOptions.Default);
		var data = change.Data;
		var result = await _packs.Update(pack.Id,
			Has(data, "name") ? Str(data, "name") ?? string.Empty : pack.Name,
			Has(data, "description") ? Str(data, "description") : pack.Description,
			Has(data, "author") ? Str(data, "author") : pack.Author,
			pack.Version);
		return result.Success
			? Changed(McpEntities.IconPack, pack.Id, McpJournalOperation.Updated, before)
			: McpAssetOutcome.Failed(index,
				McpProblemCodes.ApplyFailed,
				result.ErrorMessage ?? "The icon pack could not be changed.");
	}

	private async Task<McpAssetOutcome> DeletePack(McpAssetBatch batch, int index, McpChange change)
	{
		if (OwnPack(change.Id) is not { } pack)
		{
			return Gone(index, "icon pack");
		}

		await WaitUntilProcessed(batch, () => IconsOf(pack).Any(icon => IsPending(icon.Id)));
		var icons = IconsOf(pack);
		if (icons.Any(icon => IsPending(icon.Id)))
		{
			return StillProcessing(index);
		}

		if (await Archive(icons) is not { } archiveId)
		{
			return ArchiveFailed(index);
		}

		var before = JsonSerializer.SerializeToElement(new PackSnapshot(pack, icons), McpJsonOptions.Default);
		var result = await _packs.Delete(pack.Id);
		return result.Success
			? Changed(McpEntities.IconPack, pack.Id, McpJournalOperation.Deleted, before, null, archiveId)
			: McpAssetOutcome.Failed(index,
				McpProblemCodes.ApplyFailed,
				result.ErrorMessage ?? "The icon pack could not be deleted.");
	}

	private async Task<McpAssetOutcome> CreateIcon(McpAssetBatch batch, int index, JsonElement? data)
	{
		if (OwnPack(Str(data, "iconPackId")) is not { } pack)
		{
			return Gone(index, "icon pack");
		}

		var picture = McpPictureInput.FromData(data, _images, batch.TokenId);
		if (picture is not { Content: { } content, Extension: { } extension })
		{
			return McpAssetOutcome.Failed(index,
				McpProblemCodes.InvalidImage,
				picture.Error ?? McpPictureTexts.Describe(McpImageRejection.Unreadable),
				$"data.{picture.Path}");
		}

		var name = Str(data, "name")!.Trim();
		using var stream = new MemoryStream(content);
		var result = await _imports.ImportSingle(pack.Id,
			new IconImportFile(FileNameOf(name) + extension, stream),
			CancellationToken.None);
		if (result.Data is not { } imported)
		{
			return McpAssetOutcome.Failed(index,
				McpProblemCodes.ApplyFailed,
				result.ErrorMessage ?? "The icon could not be added.");
		}

		if (picture.ImageId is { } imageId)
		{
			batch.UsedImages.Add(imageId);
		}

		var icon = imported.Icon;
		if (imported.Reused)
		{
			// It was there before, so it is not this batch's to take back.
			batch.Reused.Add(new McpReusedIcon(icon.Id.ToString(), icon.Name));
			return new McpAssetOutcome([], icon.Id.ToString(), null);
		}

		batch.UnsettledIcons[icon.Id] = index;
		if (icon.Name != name)
		{
			await _icons.Rename(icon.Id, name);
		}

		return Changed(McpEntities.Icon, icon.Id, McpJournalOperation.Created, null, icon.Id.ToString());
	}

	private async Task<McpAssetOutcome> RenameIcon(int index, McpChange change)
	{
		if (OwnIcon(change.Id) is not { } icon)
		{
			return Gone(index, "icon");
		}

		var before = JsonSerializer.SerializeToElement(new IconSnapshot([icon]), McpJsonOptions.Default);
		var result = await _icons.Rename(icon.Id, Str(change.Data, "name") ?? string.Empty);
		return result.Success
			? Changed(McpEntities.Icon, icon.Id, McpJournalOperation.Updated, before)
			: McpAssetOutcome.Failed(index,
				McpProblemCodes.ApplyFailed,
				result.ErrorMessage ?? "The icon could not be renamed.");
	}

	private async Task<McpAssetOutcome> DeleteIcon(McpAssetBatch batch, int index, McpChange change)
	{
		if (OwnIcon(change.Id) is not { } icon)
		{
			return Gone(index, "icon");
		}

		await WaitUntilProcessed(batch, () => Family(icon).Any(member => IsPending(member.Id)));
		var family = Family(icon);
		if (family.Any(member => IsPending(member.Id)))
		{
			return StillProcessing(index);
		}

		if (await Archive(family) is not { } archiveId)
		{
			return ArchiveFailed(index);
		}

		var before = JsonSerializer.SerializeToElement(new IconSnapshot(family), McpJsonOptions.Default);
		var result = await _icons.Delete(icon.Id);
		return result.Success
			? Changed(McpEntities.Icon, icon.Id, McpJournalOperation.Deleted, before, null, archiveId)
			: McpAssetOutcome.Failed(index,
				McpProblemCodes.ApplyFailed,
				result.ErrorMessage ?? "The icon could not be deleted.");
	}

	private async Task<bool> RestorePack(McpJournalItem item)
	{
		if (item.Operation == McpJournalOperation.Created)
		{
			return (await _packs.Delete(item.Id)).Success;
		}

		if (item.Before?.Deserialize<PackSnapshot>(McpJsonOptions.Default) is not { } before)
		{
			return false;
		}

		var pack = before.Pack;
		if (item.Operation == McpJournalOperation.Updated)
		{
			return (await _packs.Update(pack.Id,
				pack.Name,
				pack.Description,
				pack.Author,
				pack.Version,
				pack.AiAssets)).Success;
		}

		if (item.ArchiveId is not { } archiveId)
		{
			return false;
		}

		await _archive.Restore(archiveId, before.Icons);
		await _cache.AddOrUpdatePack(pack);
		if (before.Icons.Count > 0)
		{
			await _cache.AddIcons(pack.Id, before.Icons);
		}

		await _cache.FlushPendingWrites();
		await _mediator.Publish(new IconPackCreatedNotification(pack, _cache.GetIconCount(pack.Id)));
		await Announce(pack.Id, before.Icons);
		return true;
	}

	private async Task<bool> RestoreIcon(McpJournalItem item)
	{
		if (item.Operation == McpJournalOperation.Created)
		{
			if (_cache.GetIconById(item.Id) is not { } icon)
			{
				return false;
			}

			return IsPending(icon.Id) && icon.ImportBatchId is { } importBatch
				? await _imports.CancelBatch(importBatch, CancellationToken.None)
				: (await _icons.Delete(icon.Id)).Success;
		}

		if (item.Before?.Deserialize<IconSnapshot>(McpJsonOptions.Default) is not { Icons: { Count: > 0 } icons })
		{
			return false;
		}

		if (item.Operation == McpJournalOperation.Updated)
		{
			return (await _icons.Rename(item.Id, icons[0].Name)).Success;
		}

		var packId = icons[0].PackId;
		if (item.ArchiveId is not { } archiveId || OwnPack(packId.ToString()) is null)
		{
			return false;
		}

		await _archive.Restore(archiveId, icons);
		await _cache.AddIcons(packId, icons);
		await _cache.FlushPendingWrites();
		await Announce(packId, icons);
		return true;
	}

	private async Task Announce(Guid packId, IReadOnlyList<IconEntity> icons)
	{
		var parents = icons.Where(icon => icon.AppearanceOfId is null).ToList();
		if (parents.Count == 0)
		{
			return;
		}

		await _mediator.Publish(new IconsAddedNotification(null, packId, parents));
		foreach (var icon in parents)
		{
			await _mediator.Publish(new IconUpdatedNotification(icon));
		}
	}

	private async Task<Guid?> Archive(IReadOnlyList<IconEntity> icons)
	{
		var archiveId = Guid.NewGuid();
		try
		{
			await _archive.Store(archiveId, icons);
			return archiveId;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "Icons could not be kept for undo, so they were not deleted");
			return null;
		}
	}

	private static async Task WaitUntilProcessed(McpAssetBatch batch, Func<bool> pending)
	{
		var started = Stopwatch.StartNew();
		while (batch.SettledFor + started.Elapsed < _settleBudget && pending())
		{
			await Task.Delay(_settlePoll);
		}

		batch.SettledFor += started.Elapsed;
	}

	private bool IsPending(Guid id)
	{
		return _cache.GetIconById(id)?.ProcessingState is IconProcessingState.Pending or IconProcessingState.Processing;
	}

	private IconEntity? FindIcon(Guid id)
	{
		return _cache.GetIconById(id) is { AppearanceOfId: null } icon ? icon : null;
	}

	private IconEntity? OwnIcon(string? id)
	{
		return Guid.TryParse(id, out var value)
			&& FindIcon(value) is { } icon
			&& OwnPack(icon.PackId.ToString()) is not null
				? icon
				: null;
	}

	private IconPackEntity? OwnPack(string? id)
	{
		return Guid.TryParse(id, out var value)
			&& _cache.GetPackById(value) is { } pack
			&& !IsReadOnly(_owners, pack)
				? pack
				: null;
	}

	private IReadOnlyList<IconEntity> IconsOf(IconPackEntity pack)
	{
		return IconRemoval.ExpandWithAppearances(_cache, _cache.GetIconsByPackId(pack.Id));
	}

	private IReadOnlyList<IconEntity> Family(IconEntity icon)
	{
		return IconRemoval.ExpandWithAppearances(_cache, [icon]);
	}

	private object PackState(IconPackEntity pack, McpJournalItem item)
	{
		return new
		{
			pack.Name,
			pack.Description,
			pack.Author,
			pack.Version,
			pack.AiAssets,
			Icons = item.Operation == McpJournalOperation.Created
				? _cache.GetIconsByPackId(pack.Id).Select(icon => icon.Id).Order().ToList()
				: null
		};
	}

	private object IconState(IconEntity icon)
	{
		return new
		{
			icon.Name,
			icon.PackId,
			icon.AppearanceOfId,
			Appearances = _cache.GetAppearances(icon.Id)
				.OrderBy(appearance => appearance.Id)
				.Select(appearance => new
				{
					appearance.Id,
					Traits = (appearance.AppearanceTraits ?? new Dictionary<string, string>())
						.OrderBy(trait => trait.Key, StringComparer.Ordinal)
						.Select(trait => $"{trait.Key}={trait.Value}")
						.ToList()
				})
				.ToList()
		};
	}

	private static string FileNameOf(string name)
	{
		var safe = string.Concat(name.Select(letter =>
			char.IsLetterOrDigit(letter) || letter is ' ' or '-' ? letter : '_'));
		return safe.Length <= 80 ? safe : safe[..80];
	}

	private static McpAssetOutcome Changed(
		string entity,
		Guid id,
		McpJournalOperation operation,
		JsonElement? before,
		string? createdId = null,
		Guid? archiveId = null)
	{
		return new McpAssetOutcome([
				new McpJournalItem
				{
					Entity = entity,
					Id = id,
					ArchiveId = archiveId,
					Operation = operation,
					Before = before
				}
			],
			createdId,
			null);
	}

	private static McpAssetOutcome Gone(int index, string what)
	{
		return McpAssetOutcome.Failed(index, McpProblemCodes.NotFound, $"No own {what} with that id.", "id");
	}

	private static McpAssetOutcome StillProcessing(int index)
	{
		return McpAssetOutcome.Failed(index,
			McpProblemCodes.StillProcessing,
			"An icon is still being processed. Try again in a moment.",
			"id");
	}

	private static McpAssetOutcome ArchiveFailed(int index)
	{
		return McpAssetOutcome.Failed(index,
			McpProblemCodes.ApplyFailed,
			"The icons could not be kept for undo, so nothing was deleted.",
			"id");
	}

	private sealed record PackSnapshot(IconPackEntity Pack, IReadOnlyList<IconEntity> Icons);

	private sealed record IconSnapshot(IReadOnlyList<IconEntity> Icons);
}
