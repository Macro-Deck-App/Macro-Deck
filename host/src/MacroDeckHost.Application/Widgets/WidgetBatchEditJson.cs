using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeckHost.Domain.Widgets;

namespace MacroDeckHost.Application.Widgets;

public sealed record WidgetBatchKeyChange(string Key, IReadOnlyList<string> Path, JsonNode? Value, bool FromState);

public sealed record WidgetBatchAddedBlocks(JsonObject Flow, IReadOnlyList<JsonObject> Blocks);

public sealed record WidgetBatchChange(
	IReadOnlyList<WidgetBatchKeyChange> Keys,
	IReadOnlyList<WidgetBatchAddedBlocks> AddedBlocks,
	bool FlowsAsString,
	bool Skipped)
{
	public bool IsEmpty => Keys.Count == 0 && AddedBlocks.Count == 0;
}

public static class WidgetBatchEditJson
{
	private const string Flows = "flows";

	private const string States = "states";

	private const string Appearance = "appearance";

	private const string ExtraLabels = "extraLabels";

	private const string ActiveStateId = "activeStateId";

	private const string EventTrigger = "onEvent";

	private static readonly string[] _buttonStructureKeys =
	[
		"stateMode",
		States,
		"stateMapping",
		"stateProvider",
		"manualStateBackup",
		ActiveStateId,
		"iconProvider",
		ExtraLabels
	];

	private static readonly string[] _buttonContentKeys = ["label", "icon", "iconId", "secondaryIcon"];

	public static WidgetBatchChange Diff(string type, JsonObject baseline, JsonObject edited)
	{
		var isButton = type == WidgetTypeIds.ActionButton;
		var keys = new List<WidgetBatchKeyChange>();
		var skipped = false;

		foreach (var key in baseline.Select(pair => pair.Key).Union(edited.Select(pair => pair.Key)).ToList())
		{
			if (key == Flows || JsonNode.DeepEquals(baseline[key], edited[key]))
			{
				continue;
			}

			if (isButton && _buttonStructureKeys.Contains(key))
			{
				skipped |= key != States && key != ActiveStateId;
				continue;
			}

			skipped |= AddKeyChanges(keys, key, baseline[key], edited[key], false);
		}

		if (isButton)
		{
			skipped |= DiffStates(keys, baseline, edited);
		}

		var added = DiffFlows(baseline[Flows], edited[Flows], out var flowsSkipped);
		return new WidgetBatchChange(keys, added, edited[Flows] is JsonValue, skipped || flowsSkipped);
	}

	public static bool Apply(string type, JsonObject data, WidgetBatchChange change, out bool skipped)
	{
		skipped = false;
		var changed = false;
		if (type != WidgetTypeIds.ActionButton)
		{
			foreach (var key in change.Keys)
			{
				changed |= Write(data, key);
			}

			return changed | AppendBlocks(data, change);
		}

		var stateMode = ActionButtonStateModel.Read(data).StateMode;
		var styleKeys = WidgetStyleJson.BuiltInKeys(type) ?? [];
		var states = WidgetStyleJson.StateEntries(data);
		var hoisted = false;

		foreach (var key in change.Keys)
		{
			var isIcon = WidgetStyleJson.IconKeys.Contains(key.Key);
			var isContent = _buttonContentKeys.Contains(key.Key);
			if (isContent && stateMode)
			{
				skipped = true;
				continue;
			}

			if ((isIcon || isContent) && !stateMode && !hoisted)
			{
				changed |= WidgetAppearanceJson.HoistLegacyMomentaryIcon(data);
				hoisted = true;
			}

			var isStyle = styleKeys.Contains(key.Key);
			var clearsStateOverride = key.FromState && IsUnset(key.Value);
			var onRoot = !clearsStateOverride && !(isIcon && stateMode);
			var onStates = isStyle && (!isIcon || stateMode);

			if (onRoot)
			{
				changed |= Write(data, key);
			}

			if (!onStates)
			{
				continue;
			}

			foreach (var entry in states)
			{
				if (entry[Appearance] is not JsonObject appearance)
				{
					if (IsUnset(key.Value))
					{
						continue;
					}

					appearance = [];
					entry[Appearance] = appearance;
				}

				changed |= Write(appearance, key);
			}
		}

		return changed | AppendBlocks(data, change);
	}

	private static bool AddKeyChanges(
		List<WidgetBatchKeyChange> changes,
		string key,
		JsonNode? before,
		JsonNode? after,
		bool fromState)
	{
		return AddLeafChanges(changes, key, [], before, after, fromState);
	}

	// A list has no stable identity per entry, so a changed one is left out instead of overwriting the
	// target's own. An object naming its type is one value: mixing two kinds field by field corrupts it.
	private static bool AddLeafChanges(
		List<WidgetBatchKeyChange> changes,
		string key,
		IReadOnlyList<string> path,
		JsonNode? before,
		JsonNode? after,
		bool fromState)
	{
		if (before is JsonArray || after is JsonArray)
		{
			return true;
		}

		if (after is not JsonObject afterBag
			|| IsTagged(afterBag)
			|| before is JsonObject beforeTagged && IsTagged(beforeTagged))
		{
			return AddIfNew(changes, new WidgetBatchKeyChange(key, path, after?.DeepClone(), fromState));
		}

		var beforeBag = before as JsonObject ?? [];
		var leftOut = false;
		foreach (var subKey in beforeBag.Select(pair => pair.Key).Union(afterBag.Select(pair => pair.Key)).ToList())
		{
			if (!JsonNode.DeepEquals(beforeBag[subKey], afterBag[subKey]))
			{
				leftOut |= AddLeafChanges(changes,
					key,
					[.. path, subKey],
					beforeBag[subKey],
					afterBag[subKey],
					fromState);
			}
		}

		return leftOut;
	}

	private static bool IsTagged(JsonObject bag)
	{
		return bag["type"] is JsonValue;
	}

	// One value per key reaches every state, so a second, different value for it cannot be applied.
	private static bool AddIfNew(List<WidgetBatchKeyChange> changes, WidgetBatchKeyChange change)
	{
		var known = changes.Find(other => other.Key == change.Key && Overlaps(other.Path, change.Path));
		if (known is null)
		{
			changes.Add(change);
			return false;
		}

		return !known.Path.SequenceEqual(change.Path) || !JsonNode.DeepEquals(known.Value, change.Value);
	}

	private static bool Overlaps(IReadOnlyList<string> first, IReadOnlyList<string> second)
	{
		var shared = Math.Min(first.Count, second.Count);
		return first.Take(shared).SequenceEqual(second.Take(shared));
	}

	private static bool DiffStates(List<WidgetBatchKeyChange> keys, JsonObject baseline, JsonObject edited)
	{
		var before = StateList(baseline);
		var after = StateList(edited);
		var skipped = !before.Select(StateId).SequenceEqual(after.Select(StateId));

		foreach (var state in after)
		{
			var id = StateId(state);
			var match = before.Find(candidate => StateId(candidate) == id);
			if (id is null || match is null)
			{
				skipped = true;
				continue;
			}

			skipped |= !JsonNode.DeepEquals(WithoutAppearance(match), WithoutAppearance(state));

			var beforeLook = match[Appearance] as JsonObject ?? [];
			var afterLook = state[Appearance] as JsonObject ?? [];
			foreach (var key in beforeLook.Select(pair => pair.Key).Union(afterLook.Select(pair => pair.Key)).ToList())
			{
				if (JsonNode.DeepEquals(beforeLook[key], afterLook[key]))
				{
					continue;
				}

				if (key == ExtraLabels)
				{
					skipped = true;
					continue;
				}

				skipped |= AddKeyChanges(keys, key, beforeLook[key], afterLook[key], true);
			}
		}

		return skipped;
	}

	private static List<JsonObject> StateList(JsonObject data)
	{
		return (data[States] as JsonArray ?? []).OfType<JsonObject>().ToList();
	}

	private static string? StateId(JsonObject state)
	{
		return ReadString(state["id"]);
	}

	private static JsonObject WithoutAppearance(JsonObject state)
	{
		var copy = state.DeepClone().AsObject();
		copy.Remove(Appearance);
		return copy;
	}

	private static List<WidgetBatchAddedBlocks> DiffFlows(JsonNode? baseline, JsonNode? edited, out bool skipped)
	{
		var before = ParseFlows(baseline);
		var after = ParseFlows(edited);
		var knownIds = new HashSet<string>(StringComparer.Ordinal);
		foreach (var flow in before)
		{
			CollectBlockIds(flow["children"] as JsonArray, knownIds);
		}

		var added = new List<WidgetBatchAddedBlocks>();
		var remaining = new JsonArray();
		foreach (var flow in after)
		{
			var children = (flow["children"] as JsonArray ?? []).OfType<JsonObject>().ToList();
			var fresh = children
				.Where(block => ReadString(block["id"]) is not { } id || !knownIds.Contains(id))
				.ToList();
			if (fresh.Count > 0)
			{
				var template = flow.DeepClone().AsObject();
				template.Remove("children");
				added.Add(new WidgetBatchAddedBlocks(template,
					fresh.Select(block => block.DeepClone().AsObject()).ToList()));
			}

			var kept = flow.DeepClone().AsObject();
			kept["children"] = new JsonArray([.. children.Except(fresh).Select(block => block.DeepClone())]);
			var existed = before.Exists(known => JsonNode.DeepEquals(known["triggerId"], flow["triggerId"]));
			if (existed || children.Count > fresh.Count)
			{
				remaining.Add(kept);
			}
		}

		skipped = !JsonNode.DeepEquals(new JsonArray([.. before.Select(flow => flow.DeepClone())]), remaining);
		return added;
	}

	private static void CollectBlockIds(JsonArray? blocks, HashSet<string> ids)
	{
		foreach (var block in (blocks ?? []).OfType<JsonObject>())
		{
			if (ReadString(block["id"]) is { } id)
			{
				ids.Add(id);
			}

			CollectBlockIds(block["children"] as JsonArray, ids);
			foreach (var branch in (block["branches"] as JsonArray ?? []).OfType<JsonObject>())
			{
				CollectBlockIds(branch["children"] as JsonArray, ids);
			}
		}
	}

	private static List<JsonObject> ParseFlows(JsonNode? flows)
	{
		var parsed = flows;
		if (ReadString(flows) is { } text)
		{
			try
			{
				parsed = string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
			}
			catch (JsonException)
			{
				parsed = null;
			}
		}

		return (parsed as JsonArray ?? []).OfType<JsonObject>().Select(flow => flow.DeepClone().AsObject()).ToList();
	}

	private static bool AppendBlocks(JsonObject data, WidgetBatchChange change)
	{
		if (change.AddedBlocks.Count == 0)
		{
			return false;
		}

		var asString = data[Flows] is null ? change.FlowsAsString : data[Flows] is JsonValue;
		var flows = ParseFlows(data[Flows]);
		foreach (var added in change.AddedBlocks)
		{
			var flow = flows.Find(candidate => SameTrigger(candidate, added.Flow));
			if (flow is null)
			{
				flow = added.Flow.DeepClone().AsObject();
				if (flows.Exists(candidate => JsonNode.DeepEquals(candidate["triggerId"], flow["triggerId"])))
				{
					flow["triggerId"] = Guid.NewGuid().ToString();
				}

				flows.Add(flow);
			}

			if (flow["children"] is not JsonArray children)
			{
				children = [];
				flow["children"] = children;
			}

			foreach (var block in added.Blocks)
			{
				children.Add(WithFreshIds(block.DeepClone().AsObject()));
			}
		}

		var array = new JsonArray([.. flows]);
		data[Flows] = asString ? JsonValue.Create(array.ToJsonString()) : array;
		return true;
	}

	private static bool SameTrigger(JsonObject flow, JsonObject template)
	{
		var type = ReadString(template["triggerType"]);
		if (!string.Equals(ReadString(flow["triggerType"]), type, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}

		return !string.Equals(type, EventTrigger, StringComparison.OrdinalIgnoreCase)
			|| EventId(flow) is { } id && id == EventId(template);
	}

	private static string? EventId(JsonObject flow)
	{
		return flow["event"] is JsonObject binding
			&& ReadString(binding["providerId"]) is { Length: > 0 } provider
			&& ReadString(binding["eventId"]) is { Length: > 0 } eventId
				? $"{provider}::{eventId}"
				: null;
	}

	private static JsonObject WithFreshIds(JsonObject block)
	{
		block["id"] = Guid.NewGuid().ToString();
		foreach (var child in (block["children"] as JsonArray ?? []).OfType<JsonObject>())
		{
			WithFreshIds(child);
		}

		foreach (var branch in (block["branches"] as JsonArray ?? []).OfType<JsonObject>())
		{
			branch["id"] = Guid.NewGuid().ToString();
			foreach (var child in (branch["children"] as JsonArray ?? []).OfType<JsonObject>())
			{
				WithFreshIds(child);
			}
		}

		return block;
	}

	private static bool Write(JsonObject target, WidgetBatchKeyChange change)
	{
		var bag = target;
		var name = change.Key;
		foreach (var segment in change.Path)
		{
			if (bag[name] is not JsonObject inner)
			{
				if (change.Value is null)
				{
					return false;
				}

				inner = [];
				bag[name] = inner;
			}

			bag = inner;
			name = segment;
		}

		return WriteValue(bag, name, change.Value);
	}

	private static bool WriteValue(JsonObject target, string key, JsonNode? value)
	{
		if (value is null)
		{
			return target.Remove(key);
		}

		if (target[key] is { } current && JsonNode.DeepEquals(current, value))
		{
			return false;
		}

		target[key] = value.DeepClone();
		return true;
	}

	private static bool IsUnset(JsonNode? value)
	{
		return value is null || ReadString(value) is { Length: 0 };
	}

	private static string? ReadString(JsonNode? node)
	{
		return node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
	}
}
