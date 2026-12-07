using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Secrets;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Widgets;
using Serilog;

namespace MacroDeckHost.Application.Widgets;

public enum WidgetBatchEditOutcome
{
	Applied,
	NothingToApply,
	InvalidData,
	WidgetNotFound,
	MixedTypes,
	Rejected,
	WriteFailed
}

public sealed record WidgetBatchEditResult(WidgetBatchEditOutcome Outcome, bool Skipped);

public interface IWidgetBatchEditService
{
	Task<WidgetBatchEditResult> ApplyAsync(
		Guid editedWidgetId,
		IReadOnlyCollection<Guid> widgetIds,
		string? baselineData,
		string? editedData,
		CancellationToken cancellationToken = default);
}

public sealed class WidgetBatchEditService : IWidgetBatchEditService
{
	private readonly IFolderCache _folderCache;
	private readonly IWidgetService _widgetService;
	private readonly IWidgetDataWriteLock _writeLock;
	private readonly IWidgetDataSchemaProvider _schemas;
	private readonly IWidgetSecretCloner _secretCloner;
	private readonly IWidgetSecretScrubber _secretScrubber;
	private readonly ILogger _logger;

	public WidgetBatchEditService(
		IFolderCache folderCache,
		IWidgetService widgetService,
		IWidgetDataWriteLock writeLock,
		IWidgetDataSchemaProvider schemas,
		IWidgetSecretCloner secretCloner,
		IWidgetSecretScrubber secretScrubber,
		ILogger logger)
	{
		_folderCache = folderCache;
		_widgetService = widgetService;
		_writeLock = writeLock;
		_schemas = schemas;
		_secretCloner = secretCloner;
		_secretScrubber = secretScrubber;
		_logger = logger.ForContext<WidgetBatchEditService>();
	}

	public async Task<WidgetBatchEditResult> ApplyAsync(
		Guid editedWidgetId,
		IReadOnlyCollection<Guid> widgetIds,
		string? baselineData,
		string? editedData,
		CancellationToken cancellationToken = default)
	{
		if (!TryParse(baselineData, out var baseline) || !TryParse(editedData, out var edited))
		{
			return new WidgetBatchEditResult(WidgetBatchEditOutcome.InvalidData, false);
		}

		// The per-widget lock is not re-entrant: a repeated id would wait on itself forever.
		var ids = widgetIds.Distinct().Order().ToList();
		var locks = new List<IDisposable>(ids.Count);
		try
		{
			foreach (var id in ids)
			{
				locks.Add(await _writeLock.AcquireAsync(id, cancellationToken));
			}

			var widgets = new List<WidgetEntity>(ids.Count);
			foreach (var id in ids)
			{
				if (FindWidget(id) is not { } widget)
				{
					return new WidgetBatchEditResult(WidgetBatchEditOutcome.WidgetNotFound, false);
				}

				widgets.Add(widget);
			}

			if (widgets.Count == 0)
			{
				return new WidgetBatchEditResult(WidgetBatchEditOutcome.NothingToApply, false);
			}

			var type = widgets[0].Type;
			if (widgets.Exists(widget => widget.Type != type))
			{
				return new WidgetBatchEditResult(WidgetBatchEditOutcome.MixedTypes, false);
			}

			if (type == WidgetTypeIds.ActionButton)
			{
				ActionButtonStateJson.Normalize(baseline);
				ActionButtonStateJson.Normalize(edited);
			}

			var change = WidgetBatchEditJson.Diff(type, baseline, edited);
			if (change.IsEmpty)
			{
				return new WidgetBatchEditResult(WidgetBatchEditOutcome.NothingToApply, change.Skipped);
			}

			var skipped = change.Skipped;
			var pending = new List<WidgetEntity>();
			foreach (var widget in widgets)
			{
				var data = WidgetAppearanceJson.ParseDataBag(widget.Data);
				if (type == WidgetTypeIds.ActionButton)
				{
					ActionButtonStateJson.Normalize(data);
				}

				var before = data.DeepClone().AsObject();
				var changed = WidgetBatchEditJson.Apply(type, data, change, out var targetSkipped);
				skipped |= targetSkipped;
				if (!changed)
				{
					continue;
				}

				if (_schemas.TryGet(type, out var schema)
					&& WidgetAppearanceSchemaProbe.AddsProblems(schema, before, data))
				{
					_logger.Warning("Batch edit skipped: the data schema of widget {WidgetId} rejects it", widget.Id);
					return new WidgetBatchEditResult(WidgetBatchEditOutcome.Rejected, skipped);
				}

				pending.Add(widget);
			}

			var outcome = pending.Count == 0 ? WidgetBatchEditOutcome.NothingToApply : WidgetBatchEditOutcome.Applied;
			foreach (var widget in pending)
			{
				if (!await WriteAsync(widget, change, widget.Id == editedWidgetId))
				{
					outcome = WidgetBatchEditOutcome.WriteFailed;
				}
			}

			return new WidgetBatchEditResult(outcome, skipped);
		}
		finally
		{
			foreach (var held in locks)
			{
				held.Dispose();
			}
		}
	}

	// Secrets are cloned only here, after every target passed validation, so a rejected batch leaves
	// none behind. The edited widget keeps the references its editor session created.
	private async Task<bool> WriteAsync(WidgetEntity widget, WidgetBatchChange change, bool keepsSecrets)
	{
		var own = keepsSecrets ? change : await CloneSecretsAsync(change);
		var data = WidgetAppearanceJson.ParseDataBag(widget.Data);
		if (widget.Type == WidgetTypeIds.ActionButton)
		{
			ActionButtonStateJson.Normalize(data);
		}

		WidgetBatchEditJson.Apply(widget.Type, data, own, out _);
		widget.Data = data.ToJsonString();
		var result = await _widgetService.Update(widget);
		if (result.Success)
		{
			return true;
		}

		_logger.Warning("Failed to write the batch edit on widget {WidgetId}: {Error}",
			widget.Id,
			result.ErrorMessage ?? result.Error.ToString());
		if (!keepsSecrets)
		{
			await _secretScrubber.ScrubReferencedSecrets(ToFragment(own).ToJsonString());
		}

		return false;
	}

	private async Task<WidgetBatchChange> CloneSecretsAsync(WidgetBatchChange change)
	{
		var fragment = ToFragment(change).ToJsonString();
		var cloned = await _secretCloner.CloneReferencedSecrets(fragment);
		if (cloned is null || cloned == fragment || JsonNode.Parse(cloned) is not JsonObject parsed)
		{
			return change;
		}

		var values = parsed["values"]!.AsArray();
		var keys = change.Keys
			.Select((key, index) => key with { Value = values[index]?.DeepClone() })
			.ToList();
		var blocks = parsed["blocks"]!.AsArray();
		var added = change.AddedBlocks
			.Select((group, index) => group with
			{
				Blocks = blocks[index]!.AsArray().Select(block => block!.DeepClone().AsObject()).ToList()
			})
			.ToList();
		return change with { Keys = keys, AddedBlocks = added };
	}

	private static JsonObject ToFragment(WidgetBatchChange change)
	{
		return new JsonObject
		{
			["values"] = new JsonArray([.. change.Keys.Select(key => key.Value?.DeepClone())]),
			["blocks"] = new JsonArray([
				.. change.AddedBlocks.Select(group =>
					(JsonNode)new JsonArray([.. group.Blocks.Select(block => block.DeepClone())]))
			])
		};
	}

	private static bool TryParse(string? json, out JsonObject data)
	{
		data = [];
		if (string.IsNullOrWhiteSpace(json))
		{
			return false;
		}

		try
		{
			if (JsonNode.Parse(json) is not JsonObject parsed)
			{
				return false;
			}

			data = parsed;
			return true;
		}
		catch (JsonException)
		{
			return false;
		}
	}

	private WidgetEntity? FindWidget(Guid id)
	{
		return _folderCache.GetAllFolders().SelectMany(folder => folder.Widgets).FirstOrDefault(w => w.Id == id);
	}
}
