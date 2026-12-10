using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeck.Localization;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Widgets.Slider;

internal static class SliderStateColorsField
{
	public static UiElement[] Build(JsonElement data, Func<bool> hasIcon)
	{
		var enabled = new UiState<bool>(data.ValueKind == JsonValueKind.Object
			&& data.TryGetProperty(SliderStateColors.EnabledKey, out var stored)
			&& stored.ValueKind == JsonValueKind.True);
		var states = new UiState<List<JsonObject>>(ReadStates(data));
		var mapping = new UiState<JsonObject>(ReadMapping(data));

		void Append()
		{
			if (states.Value.Count >= SliderStateColors.MaxStates)
			{
				return;
			}

			states.Value = [.. states.Value, new JsonObject { ["id"] = Guid.NewGuid().ToString("N") }];
		}

		void Remove(string id)
		{
			states.Value = states.Value.Where(state => IdOf(state) != id).ToList();
			mapping.Value = WithoutState(mapping.Value, id);
		}

		bool IsMapped(string id)
		{
			return Text(mapping.Value, "fallbackStateId") == id
				|| mapping.Value["rules"] is JsonArray rules
				&& rules.Any(rule => Text(rule as JsonObject, "stateId") == id);
		}

		LocalizedText LabelOf(string id)
		{
			return states.Value.FirstOrDefault(state => IdOf(state) == id) is { } state
				&& NameOf(state) is { Length: > 0 } name
					? name
					: NumberedName(states.Value, id);
		}

		IReadOnlyList<UiOption> StateOptions()
		{
			return
			[
				.. states.Value.Select(state => UiOption.Of(IdOf(state),
					NameOf(state) is { Length: > 0 } name ? name : NumberedName(states.Value, IdOf(state)))),
				UiOption.Of(SliderStateColors.DefaultStateId, AppStrings.Widgets.Slider.DefaultState())
			];
		}

		return
		[
			new UiBooleanInput
			{
				Key = SliderStateColors.EnabledKey,
				Label = AppStrings.Widgets.Slider.StateColors(),
				Description = AppStrings.Widgets.Slider.StateColorsDescription(),
				Binding = Bind.To(enabled)
			},
			new UiWhen
			{
				Key = "stateColors-when",
				Condition = () => enabled.Value,
				Content = () => new UiFragment
				{
					Key = "stateColors-fields",
					Children =
					[
						new UiArrayInput
						{
							Key = SliderStateColors.StatesKey,
							Binding = Bind.Custom(() => Serialize(states.Value),
								value => states.Value = Deserialize(value)),
							Children =
							[
								new UiRepeat<JsonObject>
								{
									Key = "stateColorItems",
									Items = UiValue.From(() => (IReadOnlyList<JsonObject>)states.Value),
									KeySelector = IdOf,
									Template = (state, _) => StateRow(states,
										IdOf(state),
										hasIcon,
										IsMapped,
										LabelOf,
										Remove)
								}
							]
						},
						new UiWhen
						{
							Key = "addStateColor-when",
							Condition = () => states.Value.Count < SliderStateColors.MaxStates,
							Content = () => new UiConfigButton
							{
								Key = "addStateColor",
								Label = AppStrings.Widgets.Editor.AddState(),
								Icon = "plus",
								IconWithLabel = true,
								Events = [UiEventHandler.On(UiConfigEvents.Activate, Append)]
							}
						},
						new UiStateMappingEditorInput
						{
							Key = SliderStateColors.MappingKey,
							Binding = Bind.Custom(() => ToElement(mapping.Value),
								value => mapping.Value = ReadMappingValue(value)),
							States = UiValue.From(StateOptions)
						}
					]
				}
			}
		];
	}

	private static UiObjectInput StateRow(
		UiState<List<JsonObject>> states,
		string id,
		Func<bool> hasIcon,
		Func<string, bool> isMapped,
		Func<string, LocalizedText> labelOf,
		Action<string> remove)
	{
		return new UiObjectInput
		{
			Key = id,
			Children =
			[
				new UiConfigStack
				{
					Key = $"card-{id}",
					Variant = UiStackVariants.Card,
					Gap = UiStackGaps.Small,
					Children =
					[
						new UiConfigStack
						{
							Key = $"name-{id}",
							Direction = "horizontal",
							Wrap = false,
							Align = UiStackAlignments.Center,
							Children =
							[
								new UiStringInput
								{
									Key = "name",
									HideLabel = true,
									RowWeight = 1,
									Label = AppStrings.Widgets.Editor.StateNamePlaceholder(),
									Placeholder = UiText.FromLocalized(() => NumberedName(states.Value, id)),
									LiteralOnly = true,
									Binding = Field(states, id, "name")
								},
								new UiWhen
								{
									Key = $"delete-when-{id}",
									Condition = () => !isMapped(id),
									Content = () => new UiConfigButton
									{
										Key = "delete",
										Label = MacroDeckStrings.Common.Delete(),
										Icon = "trash",
										Events = [UiEventHandler.On(UiConfigEvents.Activate, () => remove(id))]
									}
								},
								new UiWhen
								{
									Key = $"delete-mapped-when-{id}",
									Condition = () => isMapped(id),
									Content = () => new UiConfigButton
									{
										Key = "delete",
										Label = MacroDeckStrings.Common.Delete(),
										Icon = "trash",
										ConfirmTitle = AppStrings.Widgets.Editor.RemoveStateHeading(),
										ConfirmMessage = UiText.FromLocalized(()
											=> AppStrings.Widgets.Editor.RemoveStateConfirm(labelOf(id))),
										ConfirmLabel = MacroDeckStrings.Common.Remove(),
										ConfirmDanger = true,
										Events = [UiEventHandler.On(UiConfigEvents.Activate, () => remove(id))]
									}
								}
							]
						},
						new UiConfigStack
						{
							Key = $"colors-{id}",
							Direction = "horizontal",
							Wrap = false,
							Children =
							[
								new UiColorInput
								{
									Key = "color",
									AllowVariables = true,
									RowWeight = 1,
									Label = AppStrings.Widgets.Slider.StateColor(),
									Binding = Field(states, id, "color"),
									SupportsReset = true,
									DefaultValue = string.Empty
								},
								new UiWhen
								{
									Key = $"iconColor-when-{id}",
									Condition = hasIcon,
									Content = () => new UiColorInput
									{
										Key = "iconColor",
										AllowVariables = true,
										RowWeight = 1,
										Label = AppStrings.Widgets.Editor.IconColor(),
										Binding = Field(states, id, "iconColor"),
										SupportsReset = true,
										DefaultValue = string.Empty
									}
								}
							]
						}
					]
				}
			]
		};
	}

	private static LocalizedString NumberedName(List<JsonObject> states, string id)
	{
		var number = states.FindIndex(state => IdOf(state) == id) + 1;

		return AppStrings.Widgets.Slider.StateNumber(number.ToString(CultureInfo.InvariantCulture));
	}

	private static string Text(JsonObject? state, string field)
	{
		return state?[field] is JsonValue value && value.TryGetValue<string>(out var text) ? text : string.Empty;
	}

	private static UiBinding<string> Field(UiState<List<JsonObject>> states, string id, string field)
	{
		return Bind.Custom(() => Text(states.Value.FirstOrDefault(state => IdOf(state) == id), field),
			value => states.Value = states.Value
				.Select(state =>
				{
					if (IdOf(state) != id)
					{
						return state;
					}

					var copy = (JsonObject)state.DeepClone();

					if (string.IsNullOrEmpty(value))
					{
						copy.Remove(field);
					}
					else
					{
						copy[field] = value;
					}

					return copy;
				})
				.ToList());
	}

	private static string IdOf(JsonObject state)
	{
		return Text(state, "id");
	}

	private static string NameOf(JsonObject state)
	{
		return Text(state, "name").Trim();
	}

	internal static List<JsonObject> ReadStates(JsonElement data)
	{
		if (data.ValueKind != JsonValueKind.Object
			|| !data.TryGetProperty(SliderStateColors.StatesKey, out var stored)
			|| stored.ValueKind != JsonValueKind.Array)
		{
			return [];
		}

		var result = new List<JsonObject>();
		var seen = new HashSet<string>(StringComparer.Ordinal) { SliderStateColors.DefaultStateId };

		foreach (var item in stored.EnumerateArray().Take(SliderStateColors.MaxStates))
		{
			if (JsonNode.Parse(item.GetRawText()) is not JsonObject state)
			{
				continue;
			}

			if (IdOf(state) is not { Length: > 0 } id || !seen.Add(id))
			{
				state["id"] = Guid.NewGuid().ToString("N");
				seen.Add(IdOf(state));
			}

			result.Add(state);
		}

		return result;
	}

	private static JsonObject ReadMapping(JsonElement data)
	{
		return data.ValueKind == JsonValueKind.Object
			&& data.TryGetProperty(SliderStateColors.MappingKey, out var stored)
				? ReadMappingValue(stored)
				: ReadMappingValue(default);
	}

	private static JsonObject ReadMappingValue(JsonElement value)
	{
		var mapping = value.ValueKind == JsonValueKind.Object && JsonNode.Parse(value.GetRawText()) is JsonObject read
			? read
			: new JsonObject();

		if (mapping["rules"] is not JsonArray)
		{
			mapping["rules"] = new JsonArray();
		}

		if (mapping["fallbackStateId"] is not JsonValue fallback
			|| !fallback.TryGetValue<string>(out var id)
			|| id.Length == 0)
		{
			mapping["fallbackStateId"] = SliderStateColors.DefaultStateId;
		}

		return mapping;
	}

	internal static JsonObject WithoutState(JsonObject mapping, string stateId)
	{
		var copy = (JsonObject)mapping.DeepClone();

		if (copy["rules"] is JsonArray rules)
		{
			copy["rules"] = new JsonArray([
				.. rules.Where(rule => !(rule?["stateId"] is JsonValue value
						&& value.TryGetValue<string>(out var id)
						&& id == stateId))
					.Select(rule => rule?.DeepClone())
			]);
		}

		if (copy["fallbackStateId"] is JsonValue fallback
			&& fallback.TryGetValue<string>(out var fallbackId)
			&& fallbackId == stateId)
		{
			copy["fallbackStateId"] = SliderStateColors.DefaultStateId;
		}

		return copy;
	}

	private static JsonElement ToElement(JsonNode node)
	{
		return JsonElement.Parse(node.ToJsonString());
	}

	private static JsonElement Serialize(IReadOnlyList<JsonObject> states)
	{
		return ToElement(new JsonArray([.. states.Select(state => state.DeepClone())]));
	}

	private static List<JsonObject> Deserialize(JsonElement value)
	{
		return value.ValueKind == JsonValueKind.Array
			? ReadStates(ToElement(new JsonObject
				{ [SliderStateColors.StatesKey] = JsonNode.Parse(value.GetRawText()) }))
			: [];
	}
}
