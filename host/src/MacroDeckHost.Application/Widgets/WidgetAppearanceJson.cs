using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeckHost.Domain.Widgets;
using MacroDeck.Sdk.Widgets;

namespace MacroDeckHost.Application.Widgets;

public static class WidgetAppearanceJson
{
	/// <summary>Fixed key used for every widget type that has exactly one appearance (not a State-Mode action button).</summary>
	private const string SingleAppearanceStateId = "off";

	private const string SecondaryIconKey = "secondaryIcon";

	private const string SecondaryIconDisplayKey = "secondaryIconDisplay";

	private const string SecondaryIconPlacementKey = "secondaryIconPlacement";

	private const string FrontPlacement = "front";

	private const string BehindPlacement = "behind";

	public static IReadOnlyList<WidgetAppearanceProperty> ProviderOptionalProperties { get; } =
	[
		WidgetAppearanceProperty.BackgroundColor,
		WidgetAppearanceProperty.Label,
		WidgetAppearanceProperty.LabelColor,
		WidgetAppearanceProperty.Font,
		WidgetAppearanceProperty.AccentColor,
		WidgetAppearanceProperty.IconColor
	];

	public static bool Apply(
		JsonObject data,
		string type,
		WidgetAppearancePatch patch,
		IReadOnlyCollection<string> stateIds)
	{
		return Apply(data, type, patch, stateIds, null);
	}

	public static bool Apply(
		JsonObject data,
		string type,
		WidgetAppearancePatch patch,
		IReadOnlyCollection<string> stateIds,
		IReadOnlyCollection<WidgetAppearanceProperty>? providerSupported)
	{
		if (patch.IsEmpty || stateIds.Count == 0)
		{
			return false;
		}

		if (providerSupported is not null)
		{
			return ApplyToProviderType(data, patch, providerSupported);
		}

		var changed = false;
		foreach (var stateId in stateIds)
		{
			changed |= type switch
			{
				WidgetTypeIds.ActionButton => ApplyToActionButton(data, patch, stateId),
				WidgetTypeIds.Slider => ApplyToSlider(data, patch),
				WidgetTypeIds.HistoryGraph => ApplyToHistoryGraph(data, patch),
				WidgetTypeIds.Clock
					or WidgetTypeIds.Weather
					or WidgetTypeIds.MusicPlayer
					or WidgetTypeIds.Countdown
					or WidgetTypeIds.Stopwatch
					or WidgetTypeIds.Gauges
					or WidgetTypeIds.Battery =>
					SetIfPresent(data, "backgroundColor", patch.BackgroundColor) | ApplyBorder(data, patch),
				_ => ApplyBorder(data, patch)
			};
		}

		return changed;
	}

	public static bool ClearProperty(
		JsonObject data,
		string type,
		WidgetAppearanceProperty property,
		string stateId)
	{
		return ClearProperty(data, type, property, stateId, null);
	}

	public static bool ClearProperty(
		JsonObject data,
		string type,
		WidgetAppearanceProperty property,
		string stateId,
		IReadOnlyCollection<WidgetAppearanceProperty>? providerSupported)
	{
		return ClearProperty(data, type, property, stateId, providerSupported, null);
	}

	public static bool ClearProperty(
		JsonObject data,
		string type,
		WidgetAppearanceProperty property,
		string stateId,
		IReadOnlyCollection<WidgetAppearanceProperty>? providerSupported,
		int? labelNumber)
	{
		if (providerSupported is not null)
		{
			return providerSupported.Contains(property)
				&& (property == WidgetAppearanceProperty.AccentColor
					? Remove(data, "accentColor")
					: ClearOn(data, property, "label"));
		}

		if (!SupportedProperties(type).Contains(property))
		{
			return false;
		}

		return (type, property) switch
		{
			(WidgetTypeIds.Slider, WidgetAppearanceProperty.AccentColor) => Remove(data, "color"),
			(WidgetTypeIds.HistoryGraph, WidgetAppearanceProperty.AccentColor) => Remove(data, "accentColor"),
			(WidgetTypeIds.ActionButton, _) => ClearOnActionButton(data, property, stateId, labelNumber),
			(WidgetTypeIds.HistoryGraph, _) => ClearOn(data, property, "title"),
			_ => ClearOn(data, property, "label")
		};
	}

	/// <summary>True for any action button with two or more states, whatever their ids - an old plugin keeps the On/Off/Both capability it has today.</summary>
	public static bool HasOnOffStates(JsonObject data, string type)
	{
		return GetLiveStateIds(data, type).Count >= 2;
	}

	public static IReadOnlyCollection<WidgetAppearanceProperty> SupportedProperties(string type)
	{
		return type switch
		{
			WidgetTypeIds.ActionButton =>
			[
				WidgetAppearanceProperty.Label,
				WidgetAppearanceProperty.BackgroundColor,
				WidgetAppearanceProperty.LabelColor,
				WidgetAppearanceProperty.Icon,
				WidgetAppearanceProperty.IconDisplay,
				WidgetAppearanceProperty.IconColor,
				WidgetAppearanceProperty.IconAppearance,
				WidgetAppearanceProperty.Font,
				WidgetAppearanceProperty.Border,
				WidgetAppearanceProperty.BorderColor,
				WidgetAppearanceProperty.SecondaryIcon,
				WidgetAppearanceProperty.SecondaryIconDisplay,
				WidgetAppearanceProperty.SecondaryIconColor,
				WidgetAppearanceProperty.SecondaryIconAppearance
			],
			WidgetTypeIds.Slider =>
			[
				WidgetAppearanceProperty.Label,
				WidgetAppearanceProperty.BackgroundColor,
				WidgetAppearanceProperty.LabelColor,
				WidgetAppearanceProperty.Icon,
				WidgetAppearanceProperty.IconAppearance,
				WidgetAppearanceProperty.Border,
				WidgetAppearanceProperty.BorderColor,
				WidgetAppearanceProperty.AccentColor
			],
			WidgetTypeIds.HistoryGraph =>
			[
				WidgetAppearanceProperty.Label, WidgetAppearanceProperty.BackgroundColor,
				WidgetAppearanceProperty.Border,
				WidgetAppearanceProperty.BorderColor, WidgetAppearanceProperty.AccentColor
			],
			WidgetTypeIds.Clock
				or WidgetTypeIds.Weather
				or WidgetTypeIds.MusicPlayer
				or WidgetTypeIds.Countdown
				or WidgetTypeIds.Stopwatch
				or WidgetTypeIds.Gauges
				or WidgetTypeIds.Battery =>
				[
					WidgetAppearanceProperty.BackgroundColor, WidgetAppearanceProperty.Border,
					WidgetAppearanceProperty.BorderColor
				],
			_ => [WidgetAppearanceProperty.Border, WidgetAppearanceProperty.BorderColor]
		};
	}

	/// <summary>
	/// Expands a request's state ids (real ids, or the <see cref="WidgetStates" /> sentinels) against
	/// the widget's live state set. <paramref name="liveActiveStateId" /> is the derived-store value for
	/// a mapping/provider-bound button (issue #312) - its displayed state does not live in its data.
	/// </summary>
	public static IReadOnlyList<string> ResolveStates(
		JsonObject data,
		string type,
		IReadOnlyCollection<string> requestedStateIds,
		string? liveActiveStateId = null)
	{
		var liveIds = GetLiveStateIds(data, type);
		if (liveIds.Count == 0)
		{
			return [SingleAppearanceStateId];
		}

		var result = new List<string>();
		foreach (var requested in requestedStateIds)
		{
			if (WidgetStates.IsAll(requested))
			{
				// Every state, including a third: the headline old-plugin compatibility case.
				return liveIds;
			}

			if (WidgetStates.IsCurrent(requested))
			{
				var current = liveActiveStateId is not null && liveIds.Contains(liveActiveStateId)
					? liveActiveStateId
					: ResolveStoredActiveStateId(data, liveIds);
				AddOnce(result, current);
				continue;
			}

			if (liveIds.Contains(requested))
			{
				AddOnce(result, requested);
				continue;
			}

			// Literal "on"/"off" is what an old WidgetStateSelector.On/Off request resolves to before
			// reaching here. A real match already returned above; a button whose real ids are not
			// literally "on"/"off" instead falls back positionally - off to the first state, on to
			// the second - the order the two faces always had when every button was exactly
			// [off, on]. Must stay identical to WidgetStateWireCompatibility's mapping for remote
			// plugins, or the same selector would land on different states depending on the caller.
			// The fallback only makes sense when the button has two states to distinguish; a
			// single-state button leaves "on" unresolved rather than aliasing it to its only face.
			if (requested == "off" && liveIds.Count >= 2)
			{
				AddOnce(result, liveIds[0]);
			}
			else if (requested == "on" && liveIds.Count >= 2)
			{
				AddOnce(result, liveIds[1]);
			}

			// Anything else (an id the button does not have) is a no-op rather than a create.
		}

		return result;
	}

	public static JsonObject ParseDataBag(string? json)
	{
		if (string.IsNullOrWhiteSpace(json))
		{
			return [];
		}

		try
		{
			return JsonNode.Parse(json) as JsonObject ?? [];
		}
		catch (JsonException)
		{
			return [];
		}
	}

	public static string? ReadLabel(JsonObject data, string type, string? stateId)
	{
		return ReadLabel(data, type, stateId, null);
	}

	public static string? ReadLabel(
		JsonObject data,
		string type,
		string? stateId,
		IReadOnlyCollection<WidgetAppearanceProperty>? providerSupported)
	{
		if (providerSupported is not null)
		{
			return providerSupported.Contains(WidgetAppearanceProperty.Label) ? ReadString(data, "label") : null;
		}

		if (type != WidgetTypeIds.ActionButton)
		{
			return type is WidgetTypeIds.Slider ? ReadString(data, "label") : null;
		}

		var model = ActionButtonStateModel.Read(data);
		if (model.StateMode && stateId is not null && model.FindState(stateId)?.Appearance is { } appearance)
		{
			var stateLabel = ReadString(appearance, "label");
			if (!string.IsNullOrEmpty(stateLabel))
			{
				return stateLabel;
			}
		}

		return ReadString(model.Data, "label");
	}

	private static void AddOnce(List<string> target, string value)
	{
		if (!target.Contains(value))
		{
			target.Add(value);
		}
	}

	private static List<string> GetLiveStateIds(JsonObject data, string type)
	{
		if (type != WidgetTypeIds.ActionButton)
		{
			return [];
		}

		var model = ActionButtonStateModel.Read(data);
		return model.StateMode ? model.States.Select(s => s.Id).ToList() : [];
	}

	private static string ResolveStoredActiveStateId(JsonObject data, List<string> liveIds)
	{
		// Reads through the same upgraded model GetLiveStateIds used to build liveIds - data itself
		// is never mutated by the read (ActionButtonStateModel.Read operates on a clone), so a raw
		// data["activeStateId"] lookup here would silently miss an id the legacy upgrade only just
		// derived (e.g. from isToggled) and always fall back to the first state instead.
		var stored = ActionButtonStateModel.Read(data).ActiveStateId;
		return stored is not null && liveIds.Contains(stored) ? stored : liveIds[0];
	}

	private static bool ApplyToActionButton(JsonObject data, WidgetAppearancePatch patch, string stateId)
	{
		if (IsStateMode(data))
		{
			if (!TryGetState(data, stateId, true, out var stateObject))
			{
				return false;
			}

			var changed = ApplyActionButtonLabel(stateObject, patch);
			changed |= SetIcon(stateObject, patch.IconId);
			changed |= SetIconAppearance(stateObject, patch.IconAppearance);
			changed |= ApplyIconDisplay(stateObject, patch);
			changed |= SetIfPresent(stateObject, "iconColor", patch.IconColor);
			changed |= ApplySecondaryIcon(stateObject, patch);
			changed |= ApplyBorder(stateObject, patch);
			return changed;
		}

		var flatChanged = ApplyActionButtonLabel(data, patch);
		flatChanged |= ApplyBorder(data, patch);

		if (patch.IconId is not null
			|| HasIconDisplay(patch)
			|| patch.IconColor is not null
			|| patch.IconAppearance is not null)
		{
			flatChanged |= HoistLegacyMomentaryIcon(data);
		}

		flatChanged |= SetIcon(data, patch.IconId);
		flatChanged |= SetIconAppearance(data, patch.IconAppearance);
		flatChanged |= ApplyIconDisplay(data, patch);
		flatChanged |= SetIfPresent(data, "iconColor", patch.IconColor);
		flatChanged |= ApplySecondaryIcon(data, patch);

		return flatChanged;
	}

	private static bool ApplySecondaryIcon(JsonObject target, WidgetAppearancePatch patch)
	{
		var changed = false;
		if (patch.SecondaryIconId is { } iconId)
		{
			changed = iconId.Length == 0
				? target.Remove(SecondaryIconKey)
				: SetIconReference(target, SecondaryIconKey, WidgetIconReference.IconPack(iconId));
		}

		changed |= SetIconAppearance(target, patch.SecondaryIconAppearance, SecondaryIconKey);
		changed |= SetIfPresent(target, "secondaryIconColor", patch.SecondaryIconColor);
		changed |= SetIfPresent(target, SecondaryIconPlacementKey, NormalizePlacement(patch.SecondaryIconPlacement));

		if (patch.SecondaryIconFit is null
			&& patch.SecondaryIconZoom is null
			&& patch.SecondaryIconOffsetX is null
			&& patch.SecondaryIconOffsetY is null
			&& patch.SecondaryIconOpacity is null)
		{
			return changed;
		}

		if (target[SecondaryIconDisplayKey] is not JsonObject display)
		{
			display = [];
			target[SecondaryIconDisplayKey] = display;
		}

		changed |= SetIfPresent(display, "fit", patch.SecondaryIconFit);
		changed |= SetIfPresent(display, "zoom", patch.SecondaryIconZoom);
		changed |= SetIfPresent(display, "offsetX", patch.SecondaryIconOffsetX);
		changed |= SetIfPresent(display, "offsetY", patch.SecondaryIconOffsetY);
		return changed | SetIfPresent(display, "opacity", patch.SecondaryIconOpacity);
	}

	// The stored data is schema-checked, so a placement the host does not know is stored as the default.
	private static string? NormalizePlacement(string? placement)
	{
		return placement switch
		{
			null => null,
			"" => string.Empty,
			_ when string.Equals(placement, BehindPlacement, StringComparison.OrdinalIgnoreCase) => BehindPlacement,
			_ => FrontPlacement
		};
	}

	private static bool SetIconReference(JsonObject target, string key, WidgetIconReference next)
	{
		if (WidgetIconReference.Read(target[key], null) is { } existing && existing.SameIcon(next))
		{
			return false;
		}

		target[key] = next.ToJson();
		return true;
	}

	/// <summary>
	/// Writes the typed <c>icon</c> shape through the unchanged string patch API: <c>null</c> leaves the
	/// icon as it is, an empty string removes the <c>icon</c> key outright (never a stub
	/// <c>{"type":"icon-pack","reference":""}</c>), and any other value sets an icon-pack reference. A
	/// stray legacy <c>iconId</c> key is always dropped alongside, whichever branch runs - writing always
	/// emits <c>icon</c> and removes <c>iconId</c>.
	/// </summary>
	private static bool SetIcon(JsonObject target, string? iconId)
	{
		if (iconId is null)
		{
			return false;
		}

		var legacyRemoved = target.Remove("iconId");

		if (iconId.Length == 0)
		{
			return target.Remove("icon") | legacyRemoved;
		}

		var next = WidgetIconReference.IconPack(iconId);
		if (WidgetIconReference.Read(target["icon"], null) is { } existing && existing.SameIcon(next))
		{
			return legacyRemoved;
		}

		target["icon"] = next.ToJson();
		return true;
	}

	private static bool SetIconAppearance(JsonObject target, string? appearance, string key = "icon")
	{
		var legacyId = key == "icon" ? ReadString(target, "iconId") : null;
		if (appearance is null || WidgetIconReference.Read(target[key], legacyId) is not { } current)
		{
			return false;
		}

		var pin = appearance.Length == 0 ? null : appearance;
		if (target[key] is JsonObject && string.Equals(current.Appearance, pin, StringComparison.Ordinal))
		{
			return false;
		}

		if (key == "icon")
		{
			target.Remove("iconId");
		}

		target[key] = (current with { Appearance = pin }).ToJson();
		return true;
	}

	internal static bool HoistLegacyMomentaryIcon(JsonObject data)
	{
		if (data["states"] is not JsonArray states)
		{
			return false;
		}

		var firstAppearance = states.OfType<JsonObject>().FirstOrDefault()?["appearance"] as JsonObject;
		if (firstAppearance is null)
		{
			return false;
		}

		var migrated = WidgetIconReference.MigrateNode(firstAppearance);
		var rootHoldsIcon = data["icon"] is not null || data["iconId"] is not null || data["iconDisplay"] is not null;
		var changed = migrated;

		foreach (var key in new[] { "icon", "iconDisplay", "iconColor" })
		{
			if (!firstAppearance.ContainsKey(key))
			{
				continue;
			}

			var legacy = firstAppearance[key];
			firstAppearance.Remove(key);
			changed = true;
			if (!rootHoldsIcon)
			{
				data[key] = legacy?.DeepClone();
			}
		}

		return changed;
	}

	public static bool IsValidLabelNumber(int? labelNumber)
	{
		return labelNumber is null or >= 1 and <= ActionButtonLabelJson.MaxLabels;
	}

	private static bool AddressesExtraLabel(int? labelNumber, out int index)
	{
		index = (labelNumber ?? 1) - 2;

		return index >= 0;
	}

	private static bool IsLabelProperty(WidgetAppearanceProperty property)
	{
		return property is WidgetAppearanceProperty.Label
			or WidgetAppearanceProperty.LabelColor
			or WidgetAppearanceProperty.Font;
	}

	private static bool HasLabelChange(WidgetAppearancePatch patch)
	{
		return patch.Label is not null
			|| patch.LabelColor is not null
			|| patch.FontFaceId is not null
			|| patch.FontSize is not null
			|| patch.TextAlign is not null
			|| patch.LabelPosition is not null;
	}

	private static bool ApplyActionButtonLabel(JsonObject target, WidgetAppearancePatch patch)
	{
		if (!AddressesExtraLabel(patch.LabelNumber, out var index))
		{
			return ApplyLabelProperties(target, patch);
		}

		var changed = SetIfPresent(target, "backgroundColor", patch.BackgroundColor);
		if (!HasLabelChange(patch))
		{
			return changed;
		}

		if (target[ActionButtonLabelJson.ExtraLabelsKey] is not JsonArray labels)
		{
			labels = [];
			target[ActionButtonLabelJson.ExtraLabelsKey] = labels;
		}

		var created = false;
		while (labels.Count <= index)
		{
			labels.Add(new JsonObject());
			created = true;
		}

		if (created)
		{
			ActionButtonLabelJson.NormalizeList(target);
			labels = (JsonArray)target[ActionButtonLabelJson.ExtraLabelsKey]!;
		}

		if (labels[index] is not JsonObject label)
		{
			return changed | created;
		}

		return changed | created | ApplyLabelProperties(label, patch with { BackgroundColor = null });
	}

	private static bool ClearOnActionButtonTarget(
		JsonObject target,
		WidgetAppearanceProperty property,
		int? labelNumber)
	{
		if (!IsLabelProperty(property) || !AddressesExtraLabel(labelNumber, out var index))
		{
			return ClearLabelOn(target, property);
		}

		var labels = ActionButtonLabelJson.ReadExtraLabels(target);

		return index < labels.Count && ClearLabelOn(labels[index], property);
	}

	// The free position is an Action Button key: another widget type may own keys of the same name.
	private static bool ClearLabelOn(JsonObject label, WidgetAppearanceProperty property)
	{
		var changed = ClearOn(label, property, "label");

		return property == WidgetAppearanceProperty.Font
			? changed | Remove(label, ActionButtonLabelJson.XKey, ActionButtonLabelJson.YKey)
			: changed;
	}

	private static bool ClearOnActionButton(
		JsonObject data,
		WidgetAppearanceProperty property,
		string stateId,
		int? labelNumber)
	{
		if (IsStateMode(data))
		{
			if (!TryGetState(data, stateId, true, out var stateObject))
			{
				return false;
			}

			return ClearOnActionButtonTarget(stateObject, property, labelNumber);
		}

		var changed = ClearOnActionButtonTarget(data, property, labelNumber);

		if (property is WidgetAppearanceProperty.Icon
				or WidgetAppearanceProperty.IconDisplay
				or WidgetAppearanceProperty.IconColor
				or WidgetAppearanceProperty.IconAppearance
			&& data["states"] is JsonArray states
			&& states.OfType<JsonObject>().FirstOrDefault()?["appearance"] is JsonObject firstAppearance)
		{
			changed |= ClearOn(firstAppearance, property, "label");
		}

		return changed;
	}

	private static bool ClearOn(JsonObject target, WidgetAppearanceProperty property, string labelKey)
	{
		return property switch
		{
			WidgetAppearanceProperty.Label => Remove(target, labelKey),
			WidgetAppearanceProperty.BackgroundColor => Remove(target, "backgroundColor"),
			WidgetAppearanceProperty.LabelColor => Remove(target, "labelColor"),
			WidgetAppearanceProperty.Icon => Remove(target, "icon", "iconId"),
			WidgetAppearanceProperty.IconDisplay => Remove(target, "iconDisplay"),
			WidgetAppearanceProperty.IconColor => Remove(target, "iconColor"),
			WidgetAppearanceProperty.IconAppearance => target["icon"] is JsonObject icon && Remove(icon, "appearance"),
			WidgetAppearanceProperty.SecondaryIcon => Remove(target, SecondaryIconKey),
			WidgetAppearanceProperty.SecondaryIconDisplay =>
				Remove(target, SecondaryIconDisplayKey, SecondaryIconPlacementKey),
			WidgetAppearanceProperty.SecondaryIconColor => Remove(target, "secondaryIconColor"),
			WidgetAppearanceProperty.SecondaryIconAppearance => target[SecondaryIconKey] is JsonObject secondary
				&& Remove(secondary, "appearance"),
			WidgetAppearanceProperty.Font => Remove(target, "fontFaceId", "fontSize", "textAlign", "labelPosition"),
			WidgetAppearanceProperty.Border => Remove(target, "border"),
			WidgetAppearanceProperty.BorderColor => target["border"] is JsonObject border && Remove(border, "color"),
			_ => false
		};
	}

	private static bool Remove(JsonObject target, params string[] keys)
	{
		var changed = false;
		foreach (var key in keys)
		{
			changed |= target.Remove(key);
		}

		return changed;
	}

	private static bool ApplyToProviderType(
		JsonObject data,
		WidgetAppearancePatch patch,
		IReadOnlyCollection<WidgetAppearanceProperty> supported)
	{
		var changed = false;
		if (supported.Contains(WidgetAppearanceProperty.Label))
		{
			changed |= SetOrRemove(data, "label", patch.Label);
		}

		if (supported.Contains(WidgetAppearanceProperty.BackgroundColor))
		{
			changed |= SetOrRemove(data, "backgroundColor", patch.BackgroundColor);
		}

		if (supported.Contains(WidgetAppearanceProperty.LabelColor))
		{
			changed |= SetOrRemove(data, "labelColor", patch.LabelColor);
		}

		if (supported.Contains(WidgetAppearanceProperty.AccentColor))
		{
			changed |= SetOrRemove(data, "accentColor", patch.AccentColor);
		}

		if (supported.Contains(WidgetAppearanceProperty.IconColor))
		{
			changed |= SetOrRemove(data, "iconColor", patch.IconColor);
		}

		if (supported.Contains(WidgetAppearanceProperty.Font))
		{
			changed |= SetOrRemove(data, "fontFaceId", patch.FontFaceId);
			changed |= SetIfPresent(data, "fontSize", patch.FontSize);
			changed |= SetOrRemove(data, "textAlign", patch.TextAlign);
			changed |= SetOrRemove(data, "labelPosition", patch.LabelPosition);
		}

		return changed | ApplyBorder(data, patch);
	}

	// A provider's schema usually types these keys as plain strings, so an empty value removes the key where
	// a built-in type stores a JSON null.
	private static bool SetOrRemove(JsonObject target, string key, string? value)
	{
		if (value is null)
		{
			return false;
		}

		return value.Length == 0 ? target.Remove(key) : SetIfPresent(target, key, value);
	}

	private static bool ApplyToSlider(JsonObject data, WidgetAppearancePatch patch)
	{
		var changed = SetIfPresent(data, "label", patch.Label);
		changed |= SetIfPresent(data, "labelColor", patch.LabelColor);
		changed |= SetIfPresent(data, "backgroundColor", patch.BackgroundColor);
		changed |= SetIcon(data, patch.IconId);
		changed |= SetIconAppearance(data, patch.IconAppearance);
		changed |= SetIfPresent(data, "color", patch.AccentColor);
		return changed | ApplyBorder(data, patch);
	}

	private static bool ApplyToHistoryGraph(JsonObject data, WidgetAppearancePatch patch)
	{
		return SetIfPresent(data, "title", patch.Label)
			| SetIfPresent(data, "backgroundColor", patch.BackgroundColor)
			| SetIfPresent(data, "accentColor", patch.AccentColor)
			| ApplyBorder(data, patch);
	}

	private static bool ApplyLabelProperties(JsonObject target, WidgetAppearancePatch patch)
	{
		var changed = SetIfPresent(target, "label", patch.Label);
		changed |= SetIfPresent(target, "backgroundColor", patch.BackgroundColor);
		changed |= SetIfPresent(target, "labelColor", patch.LabelColor);
		changed |= SetIfPresent(target, "fontFaceId", patch.FontFaceId);
		changed |= SetIfPresent(target, "fontSize", patch.FontSize);
		changed |= SetIfPresent(target, "textAlign", patch.TextAlign);
		changed |= SetIfPresent(target, "labelPosition", patch.LabelPosition);

		// An alignment is one of the preset positions, so it replaces a free position on its axis.
		changed |= patch.TextAlign is not null && Remove(target, ActionButtonLabelJson.XKey);
		changed |= patch.LabelPosition is not null && Remove(target, ActionButtonLabelJson.YKey);
		return changed;
	}

	private static bool ApplyBorder(JsonObject target, WidgetAppearancePatch patch)
	{
		if (patch.BorderStyle is null && patch.BorderColor is null)
		{
			return false;
		}

		if (target["border"] is not JsonObject border)
		{
			border = [];
			target["border"] = border;
		}

		var changed = SetIfPresent(border, "style", patch.BorderStyle);
		return changed | SetIfPresent(border, "color", patch.BorderColor);
	}

	private static bool ApplyIconDisplay(JsonObject target, WidgetAppearancePatch patch)
	{
		if (!HasIconDisplay(patch))
		{
			return false;
		}

		if (target["iconDisplay"] is not JsonObject display)
		{
			display = [];
			target["iconDisplay"] = display;
		}

		var changed = SetIfPresent(display, "fit", patch.IconFit);
		changed |= SetIfPresent(display, "zoom", patch.IconZoom);
		changed |= SetIfPresent(display, "offsetX", patch.IconOffsetX);
		changed |= SetIfPresent(display, "offsetY", patch.IconOffsetY);
		return changed | SetIfPresent(display, "opacity", patch.IconOpacity);
	}

	private static bool HasIconDisplay(WidgetAppearancePatch patch)
	{
		return patch.IconFit is not null
			|| patch.IconZoom is not null
			|| patch.IconOffsetX is not null
			|| patch.IconOffsetY is not null
			|| patch.IconOpacity is not null;
	}

	private static bool TryGetState(JsonObject data, string stateId, bool create, out JsonObject stateObject)
	{
		if (data["states"] is not JsonArray states)
		{
			if (!create)
			{
				stateObject = [];
				return false;
			}

			states = [];
			data["states"] = states;
		}

		foreach (var node in states)
		{
			if (node is not JsonObject entry
				|| entry["id"] is not JsonValue idValue
				|| !idValue.TryGetValue<string>(out var id)
				|| !string.Equals(id, stateId, StringComparison.Ordinal))
			{
				continue;
			}

			if (entry["appearance"] is JsonObject existingAppearance)
			{
				stateObject = existingAppearance;
				return true;
			}

			if (!create)
			{
				stateObject = [];
				return false;
			}

			var appearance = new JsonObject();
			entry["appearance"] = appearance;
			stateObject = appearance;
			return true;
		}

		if (!create)
		{
			stateObject = [];
			return false;
		}

		// The target state id is not in the array yet - should not normally happen, since
		// ResolveStates only ever returns live ids, but creating it defensively is safer than
		// silently dropping an appearance change.
		var newAppearance = new JsonObject();
		states.Add(new JsonObject
		{
			["id"] = JsonValue.Create(stateId),
			["label"] = JsonValue.Create(stateId),
			["appearance"] = newAppearance
		});
		stateObject = newAppearance;
		return true;
	}

	private static bool SetIfPresent(JsonObject target, string key, string? value)
	{
		if (value is null)
		{
			return false;
		}

		var node = value.Length == 0 ? null : JsonValue.Create(value);
		if (NodesEqual(target[key], node))
		{
			return false;
		}

		target[key] = node;
		return true;
	}

	private static bool SetIfPresent(JsonObject target, string key, double? value)
	{
		if (value is null)
		{
			return false;
		}

		var node = JsonValue.Create(value.Value);
		if (NodesEqual(target[key], node))
		{
			return false;
		}

		target[key] = node;
		return true;
	}

	private static bool SetIfPresent(JsonObject target, string key, bool? value)
	{
		if (value is null)
		{
			return false;
		}

		var node = JsonValue.Create(value.Value);
		if (NodesEqual(target[key], node))
		{
			return false;
		}

		target[key] = node;
		return true;
	}

	private static bool NodesEqual(JsonNode? left, JsonNode? right)
	{
		if (left is null || right is null)
		{
			return left is null && right is null;
		}

		return string.Equals(left.ToJsonString(), right.ToJsonString(), StringComparison.Ordinal);
	}

	private static string? ReadString(JsonObject data, string key)
	{
		return data[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
	}

	private static bool IsStateMode(JsonObject data)
	{
		return data["stateMode"] is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;
	}
}
