using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeck.Localization;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using MacroDeckHost.Application.Actions;
using MacroDeckHost.Application.Plugins.Capabilities.Adapters.Actions;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Widgets.ActionButton;

namespace MacroDeckHost.Tests.UnitTests.Widgets.Ui;

/// <summary>
/// The Action Button widget's <c>widget-config</c> tree (issue #791/#837): every root and per-state key the
/// shipped v2 schema declares, states addressed by their own stable id and never by position, the
/// stateMode-driven split between root and per-state appearance, the provider-driven unavailability rules,
/// and the provider's decline of a foreign widget type.
/// </summary>
[TestFixture]
public class ActionButtonWidgetConfigTests
{
	private const string MoveStateUp = "root.properties.state-row.manageState.moveStateUp";

	private const string MoveStateDown = "root.properties.state-row.manageState.moveStateDown";

	private static readonly object _twoStates = new
	{
		stateMode = true,
		states = new object[]
		{
			new { id = "off", label = "Off" },
			new { id = "on", label = "On" }
		}
	};

	[Test]
	public void Editing_every_root_control_still_validates_against_the_shipped_schema()
	{
		var host = Render(new { });

		host.ById("label").Change("Press me");
		host.ById("fontFaceId").Change("inter-400");
		host.ById("fontSize").Change(20d);
		host.ById("labelXPreset").Change("left");
		host.ById("labelYPreset").Change("top");
		host.ById("labelColor").Change("#111111");
		host.ById("labelBoxColor").Change("#444444");
		host.ById("labelShadow").Change(false);
		host.ById("labelOutlineColor").Change("#555555");
		host.ById("labelOutlineWidth").Change(2.5d);
		host.ById("labelBoxBorderColor").Change("#666666");
		host.ById("labelBoxBorderWidth").Change(5d);
		host.ById("backgroundColor").Change("#222222");
		host.ById("icon").Change(new { type = "icon-pack", reference = "bolt" });
		host.ById("iconDisplay")
			.Change(new { fit = "cover", zoom = 150d, offsetX = 10d, offsetY = -10d, opacity = 80d });
		host.ById("iconColor").Change("#333333");
		host.ById("border.style").Change("comet");
		host.ById("border.color").Change("#00ff00");

		var composed = ComposeRoot(host);

		AssertValidatesAgainstSchema(composed);

		Assert.Multiple(() =>
		{
			Assert.That(composed.GetProperty("label").GetString(), Is.EqualTo("Press me"));
			Assert.That(composed.GetProperty("fontFaceId").GetString(), Is.EqualTo("inter-400"));
			Assert.That(composed.GetProperty("fontSize").GetDouble(), Is.EqualTo(20));
			Assert.That(composed.GetProperty("labelX").GetDouble(), Is.Zero);
			Assert.That(composed.GetProperty("labelY").GetDouble(), Is.Zero);
			Assert.That(composed.GetProperty("labelColor").GetString(), Is.EqualTo("#111111"));
			Assert.That(composed.GetProperty("labelBoxColor").GetString(), Is.EqualTo("#444444"));
			Assert.That(composed.GetProperty("labelShadow").GetBoolean(), Is.False);
			Assert.That(composed.GetProperty("labelOutlineColor").GetString(), Is.EqualTo("#555555"));
			Assert.That(composed.GetProperty("labelOutlineWidth").GetDouble(), Is.EqualTo(2.5));
			Assert.That(composed.GetProperty("labelBoxBorderColor").GetString(), Is.EqualTo("#666666"));
			Assert.That(composed.GetProperty("labelBoxBorderWidth").GetDouble(), Is.EqualTo(5));
			Assert.That(composed.GetProperty("backgroundColor").GetString(), Is.EqualTo("#222222"));
			Assert.That(composed.GetProperty("icon").GetProperty("reference").GetString(), Is.EqualTo("bolt"));
			Assert.That(composed.GetProperty("iconDisplay").GetProperty("zoom").GetDouble(), Is.EqualTo(150));
			Assert.That(composed.GetProperty("iconColor").GetString(), Is.EqualTo("#333333"));
			Assert.That(composed.GetProperty("border").GetProperty("style").GetString(), Is.EqualTo("comet"));
			Assert.That(composed.GetProperty("border").GetProperty("color").GetString(), Is.EqualTo("#00ff00"));
		});
	}

	[Test]
	public void Icon_colour_is_offered_only_once_an_icon_is_set()
	{
		var host = Render(new { });

		Assert.That(host.FindById("iconColor"), Is.Null);

		host.ById("icon").Change(new { type = "icon-pack", reference = "bolt" });

		Assert.That(host.FindById("iconColor"), Is.Not.Null);
	}

	[Test]
	public void The_icon_display_preview_draws_the_icon_in_the_chosen_colour()
	{
		var host = Render(new { });

		host.ById("icon").Change(new { type = "icon-pack", reference = "bolt" });
		host.ById("iconColor").Change("#ff00ff");

		Assert.That(host.ById("iconDisplay").Text(UiConfigProperties.Tint), Is.EqualTo("#ff00ff"));
	}

	[Test]
	public void A_second_icon_offers_its_layer_colour_and_framing_once_set_and_validates_against_the_schema()
	{
		var host = Render(new { });
		host.ById("icon").Change(new { type = "icon-pack", reference = "bolt" });
		host.ById("iconPicker").Change("secondary");

		Assert.Multiple(() =>
		{
			Assert.That(host.FindById("secondaryIconPlacement"), Is.Null);
			Assert.That(host.FindById("secondaryIconColor"), Is.Null);
			Assert.That(host.FindById("secondaryIconDisplay"), Is.Null);
		});

		host.ById("secondaryIcon").Change(new { type = "icon-pack", reference = "badge" });
		host.ById("secondaryIconPlacement").Change("behind");
		host.ById("secondaryIconColor").Change("#ff00ff");
		host.ById("secondaryIconDisplay")
			.Change(new { fit = "cover", zoom = 50d, offsetX = 30d, offsetY = -20d, opacity = 60d });

		var composed = ComposeRoot(host);
		AssertValidatesAgainstSchema(composed);

		Assert.Multiple(() =>
		{
			Assert.That(composed.GetProperty("secondaryIcon").GetProperty("reference").GetString(),
				Is.EqualTo("badge"));
			Assert.That(composed.GetProperty("secondaryIconPlacement").GetString(), Is.EqualTo("behind"));
			Assert.That(composed.GetProperty("secondaryIconColor").GetString(), Is.EqualTo("#ff00ff"));
			Assert.That(composed.GetProperty("secondaryIconDisplay").GetProperty("zoom").GetDouble(), Is.EqualTo(50));
			Assert.That(composed.GetProperty("secondaryIconDisplay").GetProperty("offsetX").GetDouble(),
				Is.EqualTo(30));
			Assert.That(composed.GetProperty("icon").GetProperty("reference").GetString(), Is.EqualTo("bolt"));
			Assert.That(composed.TryGetProperty("iconColor", out var iconColor) ? iconColor.GetString() : null,
				Is.Null.Or.Empty,
				"the second icon's colour never tints the first");
			Assert.That(host.ById("secondaryIconDisplay").Text(UiConfigProperties.Tint), Is.EqualTo("#ff00ff"));
		});
	}

	[Test]
	public void The_icon_picker_shows_one_icon_at_a_time_and_keeps_the_other()
	{
		var host = Render(new
		{
			icon = new { type = "icon-pack", reference = "bolt" },
			secondaryIcon = new { type = "icon-pack", reference = "badge" }
		});

		var first = (Icon: host.FindById("icon"), Second: host.FindById("secondaryIcon"));
		host.ById("iconPicker").Change("secondary");
		var second = (Icon: host.FindById("icon"), Second: host.FindById("secondaryIcon"));
		var composed = ComposeRoot(host);

		Assert.Multiple(() =>
		{
			Assert.That(first.Icon, Is.Not.Null);
			Assert.That(first.Second, Is.Null);
			Assert.That(second.Icon, Is.Null);
			Assert.That(second.Second, Is.Not.Null);
			Assert.That(host.ById("iconPicker").Text(UiConfigProperties.Value), Is.EqualTo("secondary"));
			Assert.That(composed.GetProperty("icon").GetProperty("reference").GetString(), Is.EqualTo("bolt"));
			Assert.That(composed.GetProperty("secondaryIcon").GetProperty("reference").GetString(),
				Is.EqualTo("badge"));
		});
	}

	[Test]
	public void A_state_second_icon_is_stored_on_that_state_only()
	{
		var host = Render(_twoStates);

		host.ById("activeStateId").Change("on");
		host.ById("states.on.appearance.iconPicker").Change("secondary");
		host.ById("states.on.appearance.secondaryIcon").Change(new { type = "icon-pack", reference = "badge" });
		host.ById("states.on.appearance.secondaryIconPlacement").Change("behind");
		host.ById("states.on.appearance.secondaryIconDisplay").Change(new { zoom = 50d });

		var states = ReadStates(host);
		var on = states.First(s => Id(s) == "on").GetProperty("appearance");
		var off = states.First(s => Id(s) == "off");

		Assert.Multiple(() =>
		{
			Assert.That(on.GetProperty("secondaryIcon").GetProperty("reference").GetString(), Is.EqualTo("badge"));
			Assert.That(on.GetProperty("secondaryIconPlacement").GetString(), Is.EqualTo("behind"));
			Assert.That(on.GetProperty("secondaryIconDisplay").GetProperty("zoom").GetDouble(), Is.EqualTo(50));
			Assert.That(off.TryGetProperty("appearance", out _), Is.False);
		});
	}

	[Test]
	public void A_state_icon_colour_is_stored_on_that_state_only()
	{
		var host = Render(_twoStates);

		host.ById("activeStateId").Change("on");
		host.ById("states.on.appearance.icon").Change(new { type = "icon-pack", reference = "bolt" });
		host.ById("states.on.appearance.iconColor").Change("#ff00ff");

		var states = ReadStates(host);
		var on = states.First(s => Id(s) == "on");
		var off = states.First(s => Id(s) == "off");

		Assert.Multiple(() =>
		{
			Assert.That(on.GetProperty("appearance").GetProperty("iconColor").GetString(), Is.EqualTo("#ff00ff"));
			Assert.That(off.TryGetProperty("appearance", out _), Is.False);
		});
	}

	[Test]
	public void States_round_trip_by_id_through_edit_reorder_and_delete()
	{
		var host = Render(_twoStates);

		// Edit "on"'s appearance - selecting it first, the way the state picker is meant to be used.
		host.ById("activeStateId").Change("on");
		host.ById("states.on.appearance.backgroundColor").Change("#ff0000");
		host.ById("states.on.appearance.label").Change("On label");

		var beforeReorder = ReadStates(host);
		var offBeforeReorder = beforeReorder.First(s => Id(s) == "off");
		var onAfterEdit = beforeReorder.First(s => Id(s) == "on");

		Assert.That(onAfterEdit.GetProperty("appearance").GetProperty("backgroundColor").GetString(),
			Is.EqualTo("#ff0000"));
		Assert.That(offBeforeReorder.TryGetProperty("appearance", out _), Is.False, "'off' was never edited.");

		// Reorder: "on" first. The whole-array binding is what a drag-reorder renderer would drive.
		var reordered = new JsonArray
		{
			JsonNode.Parse(onAfterEdit.GetRawText()), JsonNode.Parse(offBeforeReorder.GetRawText())
		};
		host.ById("states").Change(JsonSerializer.Deserialize<JsonElement>(reordered.ToJsonString()));

		var afterReorder = ReadStates(host);

		Assert.Multiple(() =>
		{
			Assert.That(Id(afterReorder[0]), Is.EqualTo("on"));
			Assert.That(Id(afterReorder[1]), Is.EqualTo("off"));
			Assert.That(afterReorder[0].GetProperty("appearance").GetProperty("backgroundColor").GetString(),
				Is.EqualTo("#ff0000"));
			Assert.That(JsonNode.DeepEquals(JsonNode.Parse(afterReorder[1].GetRawText()),
					JsonNode.Parse(offBeforeReorder.GetRawText())),
				Is.True,
				"'off' must be untouched and carry no new key.");
		});

		// The resulting draft as a whole still validates.
		AssertValidatesAgainstSchema(ComposeRootWithStates(host));

		// Delete "on" - still the selected state, via the state row's "Manage this state" menu.
		host.ById("root.properties.state-row.manageState.deleteState").Activate();

		var afterDelete = ReadStates(host);
		Assert.That(afterDelete.Select(Id), Is.EqualTo(new[] { "off" }));
	}

	[Test]
	public void Moving_a_state_changes_the_stored_order_and_keeps_every_look_and_the_selection()
	{
		var host = Render(new
		{
			stateMode = true,
			states = new object[]
			{
				new { id = "a", label = "A", appearance = new { backgroundColor = "#aa0000" } },
				new { id = "b", label = "B", appearance = new { backgroundColor = "#00bb00" } },
				new { id = "c", label = "C", appearance = new { backgroundColor = "#0000cc" } }
			},
			activeStateId = "c"
		});
		var before = ReadStates(host).ToDictionary(Id, state => state.GetRawText());

		host.ById(MoveStateUp).Activate();

		Assert.That(ReadStates(host).Select(Id), Is.EqualTo(new[] { "a", "c", "b" }));

		host.ById(MoveStateUp).Activate();

		Assert.Multiple(() =>
		{
			Assert.That(ReadStates(host).Select(Id), Is.EqualTo(new[] { "c", "a", "b" }));
			Assert.That(host.ById("activeStateId").Text(UiConfigProperties.Value), Is.EqualTo("c"));
			Assert.That(host.ById("activeStateId")
					.Property(UiConfigProperties.Options)!.Value.EnumerateArray()
					.Select(option => option.GetProperty("value").GetString()),
				Is.EqualTo(new[] { "c", "a", "b" }));
			Assert.That(OfferedFlowStates(host).Select(state => state.Value), Is.EqualTo(new[] { "c", "a", "b" }));
			Assert.That(ReadStates(host).ToDictionary(Id, state => state.GetRawText()), Is.EquivalentTo(before));
		});

		host.ById(MoveStateDown).Activate();

		Assert.That(ReadStates(host).Select(Id), Is.EqualTo(new[] { "a", "c", "b" }));
		AssertValidatesAgainstSchema(ComposeRootWithStates(host));
	}

	[Test]
	public void The_first_state_cannot_move_up_and_the_last_cannot_move_down()
	{
		var host = Render(_twoStates);

		Assert.Multiple(() =>
		{
			Assert.That(host.ById(MoveStateUp).Flag(UiConfigProperties.Disabled), Is.True);
			Assert.That(host.ById(MoveStateDown).Flag(UiConfigProperties.Disabled), Is.False);
		});

		host.ById(MoveStateUp).Raise(UiConfigEvents.Activate);

		Assert.That(ReadStates(host).Select(Id), Is.EqualTo(new[] { "off", "on" }));

		host.ById("activeStateId").Change("on");

		Assert.Multiple(() =>
		{
			Assert.That(host.ById(MoveStateUp).Flag(UiConfigProperties.Disabled), Is.False);
			Assert.That(host.ById(MoveStateDown).Flag(UiConfigProperties.Disabled), Is.True);
		});

		host.ById(MoveStateDown).Raise(UiConfigEvents.Activate);

		Assert.That(ReadStates(host).Select(Id), Is.EqualTo(new[] { "off", "on" }));
	}

	[Test]
	public void A_button_without_a_stored_current_state_stays_on_its_former_first_state_when_that_one_moves()
	{
		var host = Render(_twoStates);

		host.ById(MoveStateDown).Activate();

		Assert.Multiple(() =>
		{
			Assert.That(ReadStates(host).Select(Id), Is.EqualTo(new[] { "on", "off" }));
			Assert.That(host.ById("activeStateId").Text(UiConfigProperties.Value), Is.EqualTo("off"));
		});
	}

	[Test]
	public void Cycling_follows_the_order_the_states_were_moved_into()
	{
		var host = Render(StatesData(3));
		host.ById(MoveStateDown).Activate();

		var data = new JsonObject
		{
			["stateMode"] = true,
			["states"] = JsonNode.Parse(host.ById("states").Property(UiConfigProperties.Value)!.Value.GetRawText()),
			["activeStateId"] = host.ById("activeStateId").Text(UiConfigProperties.Value)
		};

		Assert.That(Enumerable.Range(0, 3).Select(_ => ActionButtonStateJson.AdvanceState(data)).ToList(),
			Is.EqualTo(new[] { "s2", "s1", "s0" }));
	}

	[Test]
	public void Moving_a_state_leaves_the_state_mapping_as_it_is()
	{
		var host = Render(new
		{
			stateMode = true,
			states = new object[] { new { id = "off", label = "Off" }, new { id = "on", label = "On" } },
			stateMapping = new
			{
				rules = new object[] { new { id = "r1", stateId = "on", when = new { } } }, fallbackStateId = "off"
			}
		});
		var before = host.ById("stateMapping").Property(UiConfigProperties.Value)!.Value.GetRawText();

		host.ById(MoveStateDown).Activate();

		Assert.Multiple(() =>
		{
			Assert.That(ReadStates(host).Select(Id), Is.EqualTo(new[] { "on", "off" }));
			Assert.That(host.ById("stateMapping").Property(UiConfigProperties.Value)!.Value.GetRawText(),
				Is.EqualTo(before));
		});
	}

	[Test]
	public void Deleting_a_state_removes_it_from_state_mapping_rules_and_the_fallback()
	{
		var host = Render(new
		{
			stateMode = true,
			states = new object[] { new { id = "off", label = "Off" }, new { id = "on", label = "On" } },
			stateMapping = new
			{
				rules = new object[] { new { id = "r1", stateId = "on", when = new { } } }, fallbackStateId = "on"
			}
		});

		host.ById("activeStateId").Change("on");
		host.ById("root.properties.state-row.manageState.deleteState").Activate();

		var mapping = host.ById("stateMapping").Property(UiConfigProperties.Value)!.Value;
		var stillReferencesOn = mapping.GetProperty("rules")
			.EnumerateArray()
			.Any(r => r.GetProperty("stateId").GetString() == "on");

		Assert.That(stillReferencesOn, Is.False);
		Assert.That(mapping.GetProperty("fallbackStateId").GetString(), Is.Not.EqualTo("on"));
	}

	[Test]
	public void Turning_on_state_mode_seeds_a_red_Off_and_green_On_pair_when_the_button_has_no_states()
	{
		var host = Render(new { stateMode = false, label = "Mute" });

		host.ById("stateMode").Change(true);

		var states = ReadStates(host);

		Assert.Multiple(() =>
		{
			Assert.That(states.Select(Id), Is.EqualTo(new[] { "off", "on" }));
			Assert.That(states.Select(s => s.GetProperty("label").GetString()), Is.EqualTo(new[] { "Off", "On" }));
			Assert.That(host.ById("activeStateId").Text(UiConfigProperties.Value), Is.EqualTo("off"));
			Assert.That(states.Select(Background), Is.EqualTo(new[] { "#ef4444", "#16a34a" }));

			// Both inherit the caption the button already had, so gaining states never blanks its label.
			Assert.That(states.Select(s => s.GetProperty("appearance").GetProperty("label").GetString()),
				Is.EqualTo(new[] { "Mute", "Mute" }));
		});
	}

	[Test]
	public void Turning_on_state_mode_seeds_red_Off_even_when_the_button_had_its_own_background()
	{
		var host = Render(new { stateMode = false, label = "Mute", backgroundColor = "#123456" });

		host.ById("stateMode").Change(true);

		Assert.That(ReadStates(host).Select(Background), Is.EqualTo(new[] { "#ef4444", "#16a34a" }));
	}

	private static string? Background(JsonElement state)
	{
		return state.GetProperty("appearance").GetProperty("backgroundColor").GetString();
	}

	// Turning state mode off leaves the states dormant in the stored data rather than deleting them, so
	// turning it back on must read them back instead of overwriting the user's work with the defaults.
	[Test]
	public void Turning_state_mode_on_again_keeps_the_states_the_button_already_has()
	{
		var host = Render(new
		{
			stateMode = false,
			states = new object[] { new { id = "s1", label = "Armed" }, new { id = "s2", label = "Idle" } }
		});

		host.ById("stateMode").Change(true);

		Assert.That(ReadStates(host).Select(s => s.GetProperty("label").GetString()),
			Is.EqualTo(new[] { "Armed", "Idle" }));
	}

	[Test]
	public void Appearance_writes_root_keys_when_stateMode_is_off_and_per_state_keys_when_it_is_on()
	{
		var offHost = Render(new { stateMode = false });

		offHost.ById("label").Change("Root label");
		offHost.ById("backgroundColor").Change("#abcdef");

		Assert.Multiple(() =>
		{
			Assert.That(ComposeRoot(offHost).GetProperty("label").GetString(), Is.EqualTo("Root label"));
			Assert.That(offHost.FindById("states"), Is.Null, "No state list while stateMode is off.");
		});

		var onHost = Render(_twoStates);

		onHost.ById("states.off.appearance.backgroundColor").Change("#123456");

		Assert.Multiple(() =>
		{
			Assert.That(onHost.FindById("label"),
				Is.Null,
				"The root appearance fields are gone while stateMode is on.");

			var off = ReadStates(onHost).First(s => Id(s) == "off");
			Assert.That(off.GetProperty("appearance").GetProperty("backgroundColor").GetString(),
				Is.EqualTo("#123456"));
		});
	}

	[Test]
	public void A_button_without_extra_labels_offers_only_its_primary_label_and_submits_no_label_list()
	{
		var host = Render(new { stateMode = false, label = "Main" });

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("labelPicker").Text(UiConfigProperties.Value), Is.EqualTo("0"));
			Assert.That(host.ById("label").Text(UiConfigProperties.Value), Is.EqualTo("Main"));
			Assert.That(host.ById("extraLabels").Property(UiConfigProperties.Value)?.ValueKind,
				Is.Not.EqualTo(JsonValueKind.Array));
			Assert.That(HasSuffix(host, ".removeLabel"), Is.False);
		});
	}

	[Test]
	public void A_label_is_placed_freely_and_the_former_alignments_are_presets_of_that_position()
	{
		var host = Render(new { stateMode = false, label = "Main", textAlign = "right", labelPosition = "top" });

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("labelX").Number(UiConfigProperties.Value), Is.EqualTo(100));
			Assert.That(host.ById("labelY").Number(UiConfigProperties.Value), Is.Zero);
			Assert.That(host.ById("labelXPreset").Text(UiConfigProperties.Value), Is.EqualTo("right"));
			Assert.That(host.ById("labelYPreset").Text(UiConfigProperties.Value), Is.EqualTo("top"));
		});

		host.ById("labelX").Change(15);
		host.ById("labelYPreset").Change("bottom");

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("labelX").Number(UiConfigProperties.Value), Is.EqualTo(15));
			Assert.That(host.ById("labelXPreset").Text(UiConfigProperties.Value),
				Is.Empty,
				"15 is none of the presets");
			Assert.That(host.ById("labelY").Number(UiConfigProperties.Value), Is.EqualTo(100));
			Assert.That(host.ById("labelYPreset").Text(UiConfigProperties.Value), Is.EqualTo("bottom"));
		});
	}

	[Test]
	public void An_added_label_is_edited_on_its_own_and_validates_against_the_shipped_schema()
	{
		var host = Render(new { stateMode = false, label = "Main", labelColor = "#00ff00" });

		BySuffix(host, ".addLabel").Activate();
		var id = ReadExtraLabels(host).Single().GetProperty("id").GetString();
		host.ById($"extraLabels.{id}.label").Change("Second");
		host.ById($"extraLabels.{id}.labelYPreset").Change("bottom");
		host.ById($"extraLabels.{id}.labelX").Change(12);
		host.ById($"extraLabels.{id}.fontSize").Change(20);

		var label = ReadExtraLabels(host).Single();

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("labelPicker").Text(UiConfigProperties.Value), Is.EqualTo("1"));
			Assert.That(host.FindById("label"), Is.Null, "Only the picked label's form is shown.");
			Assert.That(label.GetProperty("label").GetString(), Is.EqualTo("Second"));
			Assert.That(label.GetProperty("labelY").GetDouble(), Is.EqualTo(100));
			Assert.That(label.GetProperty("labelX").GetDouble(), Is.EqualTo(12));
			Assert.That(label.GetProperty("fontSize").GetDouble(), Is.EqualTo(20));
			Assert.That(label.TryGetProperty("labelColor", out _), Is.False);
		});

		host.ById("labelPicker").Change("0");

		Assert.That(host.ById("label").Text(UiConfigProperties.Value), Is.EqualTo("Main"));

		var composed = new JsonObject
		{
			["label"] = host.ById("label").Text(UiConfigProperties.Value),
			["labelX"] = host.ById("labelX").Number(UiConfigProperties.Value),
			["extraLabels"]
				= JsonNode.Parse(host.ById("extraLabels").Property(UiConfigProperties.Value)!.Value.GetRawText())
		};
		AssertValidatesAgainstSchema(JsonSerializer.Deserialize<JsonElement>(composed.ToJsonString()));
	}

	[Test]
	public void A_button_takes_three_extra_labels_and_a_removed_one_leaves_the_others()
	{
		var host = Render(new
		{
			stateMode = false,
			label = "Main",
			extraLabels = new object[]
			{
				new { id = "a", label = "Two" }, new { id = "b", label = "Three" }, new { id = "c", label = "Four" }
			}
		});

		Assert.That(HasSuffix(host, ".addLabel"), Is.False, "Four labels is the limit.");

		host.ById("labelPicker").Change("2");
		BySuffix(host, ".removeLabel").Activate();

		Assert.Multiple(() =>
		{
			Assert.That(ReadExtraLabels(host).Select(label => label.GetProperty("label").GetString()),
				Is.EqualTo(new[] { "Two", "Four" }));
			Assert.That(HasSuffix(host, ".addLabel"), Is.True);
			Assert.That(host.ById("labelPicker").Text(UiConfigProperties.Value), Is.EqualTo("1"));
			Assert.That(host.ById("extraLabels.a.label").Text(UiConfigProperties.Value), Is.EqualTo("Two"));
		});
	}

	[Test]
	public void Resetting_the_position_section_returns_the_selected_label_to_the_centre_and_keeps_its_text_and_style()
	{
		var host = Render(new
		{
			stateMode = false,
			label = "Main",
			labelColor = "#00ff00",
			labelX = 20,
			labelY = 85,
			extraLabels = new object[] { new { id = "a", label = "Two", fontSize = 22, labelX = 0, labelY = 0 } }
		});

		Section(host, "place").Raise(UiConfigEvents.Reset);
		host.ById("labelPicker").Change("1");
		Section(host, "place").Raise(UiConfigEvents.Reset);
		var extra = ReadExtraLabels(host).Single();
		host.ById("labelPicker").Change("0");

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("labelX").Number(UiConfigProperties.Value), Is.EqualTo(50));
			Assert.That(host.ById("labelY").Number(UiConfigProperties.Value), Is.EqualTo(50));
			Assert.That(host.ById("labelXPreset").Text(UiConfigProperties.Value), Is.EqualTo("center"));
			Assert.That(host.ById("label").Text(UiConfigProperties.Value), Is.EqualTo("Main"));
			Assert.That(host.ById("labelColor").Text(UiConfigProperties.Value), Is.EqualTo("#00ff00"));
			Assert.That(ActionButtonLabelJson.ReadX(JsonNode.Parse(extra.GetRawText())!.AsObject()) ?? 50,
				Is.EqualTo(50));
			Assert.That(ActionButtonLabelJson.ReadY(JsonNode.Parse(extra.GetRawText())!.AsObject()) ?? 50,
				Is.EqualTo(50));
			Assert.That(extra.GetProperty("label").GetString(), Is.EqualTo("Two"));
			Assert.That(extra.GetProperty("fontSize").GetDouble(), Is.EqualTo(22));
		});
	}

	[Test]
	public void A_label_whose_stored_id_is_very_long_can_still_be_edited()
	{
		var longId = new string('a', 64);
		var host = Render(new
		{
			stateMode = true,
			activeStateId = Guid.Empty.ToString("N"),
			states = new object[]
			{
				new
				{
					id = Guid.Empty.ToString("N"),
					label = "Generated",
					appearance = new { extraLabels = new object[] { new { id = longId, label = "Two" } } }
				}
			}
		});

		host.ById($"states.{Guid.Empty:N}.appearance.labelPicker").Change("1");

		Assert.That(DescendantIds(host.Root), Has.All.Matches<string>(id => id!.Length <= 128));
	}

	[Test]
	public void The_longest_state_and_label_ids_a_widget_may_store_can_still_be_edited()
	{
		var stateId = new string('s', 64);
		var host = Render(new
		{
			stateMode = true,
			activeStateId = stateId,
			states = new object[]
			{
				new
				{
					id = stateId,
					label = "Provided",
					appearance = new
					{
						labelOutlineColor = "#ff0000",
						labelBoxBorderColor = "#ff0000",
						extraLabels = new object[]
						{
							new
							{
								id = new string('l', 12),
								label = "Two",
								labelOutlineColor = "#ff0000",
								labelBoxBorderColor = "#00ff00"
							}
						}
					}
				},
				new { id = "other", label = "Other", appearance = new { } }
			}
		});

		host.ById($"states.{stateId}.appearance.labelPicker").Change("1");

		Assert.Multiple(() =>
		{
			Assert.That(DescendantIds(host.Root), Has.All.Matches<string>(id => id!.Length <= 128));
			Assert.That(DescendantIds(host.Root), Is.Unique);
		});
	}

	[Test]
	public void A_state_with_a_generated_id_still_gets_the_whole_label_menu()
	{
		var stateId = Guid.NewGuid().ToString("N");
		var host = Render(new
		{
			stateMode = true,
			activeStateId = stateId,
			states = new object[] { new { id = stateId, label = "Generated" }, new { id = "other", label = "Other" } }
		});

		BySuffix(host, ".copyLabel").Activate();

		Assert.Multiple(() =>
		{
			Assert.That(HasSuffix(host, ".duplicateLabel"), Is.True);
			Assert.That(HasSuffix(host, ".replaceLabel"), Is.True);
			Assert.That(DescendantIds(host.Root), Has.All.Matches<string>(id => id!.Length <= 128));
		});
	}

	[Test]
	public void Duplicating_a_label_adds_a_complete_copy_as_a_new_label_until_the_button_is_full()
	{
		var host = Render(new
		{
			stateMode = false,
			label = "Main",
			labelColor = "#00ff00",
			fontSize = 22,
			textAlign = "right",
			labelY = 30,
			extraLabels = new object[] { new { id = "a", label = "Two", labelX = 10 } }
		});

		BySuffix(host, ".duplicateLabel").Activate();
		var copyOfPrimary = ReadExtraLabels(host)[1];

		host.ById("labelPicker").Change("1");
		BySuffix(host, ".duplicateLabel").Activate();
		var labels = ReadExtraLabels(host);

		Assert.Multiple(() =>
		{
			Assert.That(copyOfPrimary.GetProperty("label").GetString(), Is.EqualTo("Main"));
			Assert.That(copyOfPrimary.GetProperty("labelColor").GetString(), Is.EqualTo("#00ff00"));
			Assert.That(copyOfPrimary.GetProperty("fontSize").GetDouble(), Is.EqualTo(22));
			Assert.That(copyOfPrimary.GetProperty("labelX").GetDouble(), Is.EqualTo(100));
			Assert.That(copyOfPrimary.GetProperty("labelY").GetDouble(), Is.EqualTo(30));
			Assert.That(labels, Has.Count.EqualTo(3));
			Assert.That(labels[2].GetProperty("label").GetString(), Is.EqualTo("Two"));
			Assert.That(labels[2].GetProperty("labelX").GetDouble(), Is.EqualTo(10));
			Assert.That(labels.Select(label => label.GetProperty("id").GetString()), Is.Unique);
			Assert.That(host.ById("labelPicker").Text(UiConfigProperties.Value), Is.EqualTo("3"));
			Assert.That(HasSuffix(host, ".duplicateLabel"), Is.False, "Four labels is the limit.");
		});
	}

	[Test]
	public void A_copied_label_is_pasted_into_another_button_as_a_new_label_or_over_the_selected_one()
	{
		var clipboard = new ActionButtonLabelClipboard();
		var source = Render(new
			{
				stateMode = false,
				label = "Main",
				extraLabels = new object[]
					{ new { id = "a", label = "CPU {{ vars.cpu }}", labelColor = "#ff0000", labelY = 90 } }
			},
			clipboard: clipboard);
		var empty = Render(new { stateMode = false, label = "Other" });

		Assert.That(HasSuffix(empty, ".pasteLabel"), Is.False, "Nothing was copied yet.");

		source.ById("labelPicker").Change("1");
		BySuffix(source, ".copyLabel").Activate();

		var asNew = Render(new { stateMode = false, label = "Target" }, clipboard: clipboard);
		BySuffix(asNew, ".pasteLabel").Activate();

		var replaced = Render(new { stateMode = false, label = "Target", labelColor = "#0000ff", fontSize = 40 },
			clipboard: clipboard);
		BySuffix(replaced, ".replaceLabel").Activate();

		var pasted = ReadExtraLabels(asNew).Single();

		Assert.Multiple(() =>
		{
			Assert.That(pasted.GetProperty("label").GetString(), Is.EqualTo("CPU {{ vars.cpu }}"));
			Assert.That(pasted.GetProperty("labelColor").GetString(), Is.EqualTo("#ff0000"));
			Assert.That(pasted.GetProperty("labelY").GetDouble(), Is.EqualTo(90));
			Assert.That(pasted.GetProperty("id").GetString(), Is.Not.EqualTo("a"));
			Assert.That(asNew.FindById("label"), Is.Null, "the pasted label is the one being edited");
			Assert.That(replaced.ById("label").Text(UiConfigProperties.Value), Is.EqualTo("CPU {{ vars.cpu }}"));
			Assert.That(replaced.ById("labelColor").Text(UiConfigProperties.Value), Is.EqualTo("#ff0000"));
			Assert.That(replaced.ById("fontSize").Number(UiConfigProperties.Value), Is.EqualTo(14));
			Assert.That(replaced.ById("labelY").Number(UiConfigProperties.Value), Is.EqualTo(90));
		});
	}

	[Test]
	public void Replacing_a_states_label_with_a_copied_one_takes_the_copied_look_and_not_the_buttons()
	{
		var clipboard = new ActionButtonLabelClipboard();
		var host = Render(new
			{
				stateMode = true,
				activeStateId = "off",
				labelColor = "#00ff00",
				fontSize = 30,
				labelShadow = false,
				states = new object[]
				{
					new
					{
						id = "off",
						label = "Off",
						appearance = new
						{
							label = "Off", extraLabels = new object[] { new { id = "a", label = "Plain", labelY = 80 } }
						}
					},
					new { id = "on", label = "On" }
				}
			},
			clipboard: clipboard);

		host.ById("states.off.appearance.labelPicker").Change("1");
		BySuffix(host, ".copyLabel").Activate();
		host.ById("states.off.appearance.labelPicker").Change("0");
		BySuffix(host, ".replaceLabel").Activate();

		var appearance = ReadStates(host).First(state => Id(state) == "off").GetProperty("appearance");
		var resolved = ActionButtonWidgetData
			.Parse(JsonSerializer.SerializeToElement(new
			{
				stateMode = true,
				labelColor = "#00ff00",
				fontSize = 30,
				labelShadow = false,
				states = new object[] { new { id = "off", label = "Off", appearance } }
			}))
			.Resolve("off");

		Assert.Multiple(() =>
		{
			Assert.That(resolved.Label, Is.EqualTo("Plain"));
			Assert.That(resolved.LabelColor, Is.EqualTo("#ffffff"));
			Assert.That(resolved.FontSizePercent, Is.EqualTo(14));
			Assert.That(resolved.LabelShadow, Is.True);
			Assert.That(resolved.LabelY, Is.EqualTo(80));
		});
	}

	[Test]
	public void Each_state_gets_its_own_extra_labels()
	{
		var host = Render(_twoStates);

		BySuffix(host, ".addLabel").Activate();
		var off = ReadStates(host).First(state => Id(state) == "off");
		var id = off.GetProperty("appearance").GetProperty("extraLabels")[0].GetProperty("id").GetString();
		host.ById($"states.off.appearance.extraLabels.{id}.label").Change("Only off");

		var states = ReadStates(host);

		Assert.Multiple(() =>
		{
			Assert.That(states.First(state => Id(state) == "off")
					.GetProperty("appearance")
					.GetProperty("extraLabels")[0]
					.GetProperty("label")
					.GetString(),
				Is.EqualTo("Only off"));
			Assert.That(states.First(state => Id(state) == "on").TryGetProperty("appearance", out var on)
				&& on.TryGetProperty("extraLabels", out _),
				Is.False);
		});
	}

	[Test]
	public void State_mapping_is_a_single_high_level_control_offering_the_current_states()
	{
		var host = Render(_twoStates);

		var node = host.ById("stateMapping");

		Assert.That(node.Type, Is.EqualTo(UiConfigPrimitives.StateMappingEditor));

		var offeredStateIds = node.Property(UiConfigProperties.States)!.Value.EnumerateArray()
			.Select(option => option.GetProperty("value").GetString())
			.ToList();

		Assert.That(offeredStateIds, Is.EquivalentTo(new[] { "off", "on" }));

		var mapping = new
		{
			rules = new object[] { new { id = "r1", stateId = "on", when = new { } } }, fallbackStateId = "off"
		};
		node.Change(mapping);

		Assert.Multiple(() =>
		{
			var value = host.ById("stateMapping").Property(UiConfigProperties.Value)!.Value;
			Assert.That(value.GetProperty("rules").GetArrayLength(), Is.EqualTo(1));
			Assert.That(value.GetProperty("fallbackStateId").GetString(), Is.EqualTo("off"));
			AssertValidatesAgainstSchema(ComposeRootWithStates(host));
		});
	}

	[Test]
	public void Delete_is_unavailable_below_two_states()
	{
		var soloHost = Render(new
		{
			stateMode = true, states = new object[] { new { id = "solo", label = "Solo" } }
		});
		var twoStateHost = Render(_twoStates);

		Assert.Multiple(() =>
		{
			Assert.That(soloHost.FindById("root.properties.state-row.manageState.deleteState"), Is.Null);
			Assert.That(twoStateHost.FindById("root.properties.state-row.manageState.deleteState"), Is.Not.Null);
		});
	}

	[Test]
	public void A_state_provider_owns_the_state_set_but_each_provided_state_stays_selectable_and_styleable()
	{
		var host = Render(new
		{
			stateMode = true,
			states = new object[] { new { id = "muted", label = "Muted" }, new { id = "unmuted", label = "Unmuted" } },
			activeStateId = "muted",
			stateProvider = new { blockId = "b1", integrationId = "int", actionId = "act", actionLabel = "Mute" },
			flows = FlowWith("b1")
		});

		host.ById("activeStateId").Change("unmuted");
		host.ById("states.unmuted.appearance.backgroundColor").Change("#123456");

		var unmuted = ReadStates(host).Single(state => Id(state) == "unmuted");

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("activeStateId").Text(UiConfigProperties.Value), Is.EqualTo("unmuted"));
			Assert.That(unmuted.GetProperty("appearance").GetProperty("backgroundColor").GetString(),
				Is.EqualTo("#123456"));
			Assert.That(host.FindById("root.properties.state-row.addState"), Is.Null);
			Assert.That(host.FindById("root.properties.state-row.manageState"), Is.Null);
			Assert.That(host.FindById("states.unmuted.label"), Is.Null);
			Assert.That(host.FindById("stateMapping"), Is.Null);
			Assert.That(host.FindById("cycleStatesOnPress"), Is.Null);
			Assert.That(host.FindById("root.properties.stateProviderStatus.removeStateProvider"), Is.Not.Null);
		});
	}

	[Test]
	public void The_icon_control_is_locked_while_an_icon_provider_is_set()
	{
		var offHost = Render(new
		{
			stateMode = false, iconProvider = new { blockId = "b1", integrationId = "int", actionId = "act" },
			flows = FlowWith("b1")
		});

		var onHost = Render(new
		{
			stateMode = true,
			states = new object[] { new { id = "off", label = "Off" }, new { id = "on", label = "On" } },
			iconProvider = new { blockId = "b1", integrationId = "int", actionId = "act" },
			flows = FlowWith("b1")
		});

		Assert.Multiple(() =>
		{
			Assert.That(offHost.ById("icon").Flag(UiConfigProperties.Disabled), Is.True);
			Assert.That(onHost.ById("states.off.appearance.icon").Flag(UiConfigProperties.Disabled), Is.True);
			Assert.That(Render(new { }).ById("icon").Flag(UiConfigProperties.Disabled), Is.Not.True);
		});
	}

	[Test]
	public void Removing_a_state_provider_restores_the_manual_state_backup()
	{
		var host = Render(new
		{
			stateMode = true,
			states = new object[] { new { id = "muted", label = "Muted" }, new { id = "unmuted", label = "Unmuted" } },
			stateProvider = new { blockId = "b1", integrationId = "int", actionId = "act", actionLabel = "Mute" },
			flows = FlowWith("b1"),
			manualStateBackup = new
			{
				states = new object[]
				{
					new { id = "off", label = "Off", appearance = new { backgroundColor = "#000000" } },
					new { id = "on", label = "On" }
				},
				activeStateId = "off"
			}
		});

		host.ById("root.properties.stateProviderStatus.removeStateProvider").Activate();

		var restored = ReadStates(host);

		Assert.Multiple(() =>
		{
			Assert.That(restored.Select(Id), Is.EqualTo(new[] { "off", "on" }));
			Assert.That(restored[0].GetProperty("appearance").GetProperty("backgroundColor").GetString(),
				Is.EqualTo("#000000"));
			Assert.That(host.FindById("root.properties.stateProviderStatus.removeStateProvider"),
				Is.Null,
				"No provider is active any more.");
		});
	}

	[Test]
	public void Removing_a_state_provider_brings_back_the_manual_mapping_rules()
	{
		var host = Render(new
		{
			stateMode = true,
			states = new object[] { new { id = "muted", label = "Muted" }, new { id = "unmuted", label = "Unmuted" } },
			stateProvider = new { blockId = "b1", integrationId = "int", actionId = "act", actionLabel = "Mute" },
			flows = FlowWith("b1"),
			manualStateBackup = new
			{
				states = new object[] { new { id = "off", label = "Off" }, new { id = "on", label = "On" } },
				stateMapping = new
				{
					rules = new object[] { new { id = "r1", stateId = "on", when = new { } } },
					fallbackStateId = "off"
				},
				activeStateId = "off"
			}
		});

		host.ById("root.properties.stateProviderStatus.removeStateProvider").Activate();

		var mapping = host.ById("stateMapping").Property(UiConfigProperties.Value)!.Value;

		Assert.Multiple(() =>
		{
			Assert.That(mapping.GetProperty("rules").EnumerateArray().Select(r => r.GetProperty("stateId").GetString()),
				Is.EqualTo(new[] { "on" }));
			Assert.That(mapping.GetProperty("fallbackStateId").GetString(), Is.EqualTo("off"));
		});
	}

	[Test]
	public void A_state_with_no_border_of_its_own_shows_the_off_style_rather_than_nothing()
	{
		// An enumerated control whose value matches no option renders with nothing selected, which reads
		// as broken rather than as "no border" - the root section's own border names "off" for the same
		// reason.
		var host = Render(_twoStates);

		Assert.That(host.ById("states.off.appearance.border.style").Text(UiConfigProperties.Value),
			Is.EqualTo("off"));
	}

	// Issue #673: a button with hundreds of states stops being editable at all, so the editor stops
	// offering to add one at the limit.
	[Test]
	public void A_state_can_still_be_added_one_below_the_limit()
	{
		var host = Render(StatesData(ActionButtonStateModel.MaxStates - 1));

		Assert.Multiple(() =>
		{
			Assert.That(host.FindById("root.properties.state-row.addState"), Is.Not.Null);
			Assert.That(host.FindById("root.properties.state-limit"), Is.Null);
		});
	}

	[Test]
	public void At_the_limit_no_state_can_be_added_and_the_editor_says_why()
	{
		var host = Render(StatesData(ActionButtonStateModel.MaxStates));

		Assert.Multiple(() =>
		{
			Assert.That(host.FindById("root.properties.state-row.addState"), Is.Null);
			Assert.That(host.FindById("root.properties.state-limit"), Is.Not.Null);
		});
	}

	// The transition is the part that can actually break: one dispatch adds a state, removes the add
	// control and inserts the notice, and UiTestHost applies that patch under the client's own rules.
	[Test]
	public void Adding_the_last_allowed_state_removes_the_add_control_and_shows_the_notice()
	{
		var host = Render(StatesData(ActionButtonStateModel.MaxStates - 1));

		host.ById("root.properties.state-row.addState").Activate();

		Assert.Multiple(() =>
		{
			Assert.That(ReadStates(host), Has.Count.EqualTo(ActionButtonStateModel.MaxStates));
			Assert.That(host.FindById("root.properties.state-row.addState"), Is.Null);
			Assert.That(host.FindById("root.properties.state-limit"), Is.Not.Null);
		});
	}

	// A button configured before the limit existed keeps opening, with its states intact: the limit is
	// enforced where states are created, never on the way in.
	[Test]
	public void A_button_stored_far_over_the_limit_still_builds_its_editor()
	{
		var host = Render(StatesData(400));

		Assert.Multiple(() =>
		{
			Assert.That(ReadStates(host), Has.Count.EqualTo(400));
			Assert.That(host.FindById("root.properties.state-row.addState"), Is.Null);
			Assert.That(host.FindById("root.properties.state-limit"), Is.Not.Null);
			Assert.That(host.FindById("activeStateId"), Is.Not.Null);
		});
	}

	[Test]
	public void Adding_a_state_selects_it_and_produces_a_patch_the_renderer_can_apply()
	{
		// UiTestHost applies every patch the view produces with the same duplicate-id rule the client's
		// applyUiPatch enforces, so this fails outright if the arriving state's chrome shares an id with
		// the state it is replacing - a patch inserts before it removes.
		var host = Render(_twoStates);

		host.ById("root.properties.state-row.addState").Activate();

		var stateIds = ReadStates(host).Select(Id).ToList();

		Assert.Multiple(() =>
		{
			Assert.That(stateIds, Has.Count.EqualTo(3));
			Assert.That(stateIds.Take(2), Is.EqualTo(new[] { "off", "on" }), "the existing states are untouched");
			Assert.That(host.ById("activeStateId").Text(UiConfigProperties.Value),
				Is.EqualTo(stateIds[2]),
				"the new state is the one being edited");
			Assert.That(host.FindById($"states.{stateIds[2]}.appearance"),
				Is.Not.Null,
				"and it is the state whose appearance form is showing");
		});
	}

	[Test]
	public void Selecting_another_state_moves_the_appearance_form_without_a_duplicate_id()
	{
		var host = Render(_twoStates);

		host.ById("activeStateId").Change("on");

		Assert.Multiple(() =>
		{
			Assert.That(host.FindById("states.on.appearance"), Is.Not.Null);
			Assert.That(host.FindById("states.off.appearance"), Is.Null);
		});
	}

	[Test]
	public void Cycle_states_on_tap_is_offered_only_while_nothing_else_governs_the_state()
	{
		var manual = Render(_twoStates);
		var singleState = Render(new { stateMode = false });
		var mapped = Render(new
		{
			stateMode = true,
			states = new object[] { new { id = "off", label = "Off" }, new { id = "on", label = "On" } },
			stateMapping = new
			{
				rules = new object[] { new { id = "r1", stateId = "on", when = new { } } }, fallbackStateId = "off"
			}
		});
		var provided = Render(new
		{
			stateMode = true,
			states = new object[] { new { id = "off", label = "Off" }, new { id = "on", label = "On" } },
			stateProvider = new { blockId = "b1", integrationId = "int", actionId = "act", actionLabel = "Mute" },
			flows = FlowWith("b1")
		});

		Assert.Multiple(() =>
		{
			Assert.That(manual.FindById("cycleStatesOnPress"), Is.Not.Null);
			Assert.That(singleState.FindById("cycleStatesOnPress"), Is.Null);
			Assert.That(mapped.FindById("cycleStatesOnPress"), Is.Null, "A mapping is authoritative for the state.");
			Assert.That(provided.FindById("cycleStatesOnPress"), Is.Null, "A provider is authoritative for the state.");
		});
	}

	[Test]
	public void Cycle_states_on_tap_starts_on_and_composes_the_turned_off_choice_as_a_boolean()
	{
		var host = Render(_twoStates);

		Assert.That(host.ById("cycleStatesOnPress").Property(UiConfigProperties.Value)!.Value.GetBoolean(),
			Is.True,
			"a button that has never said otherwise cycles on tap");

		host.ById("cycleStatesOnPress").Change(false);

		var composed = ComposeRootWithStates(host);

		Assert.Multiple(() =>
		{
			Assert.That(composed.GetProperty("cycleStatesOnPress").GetBoolean(), Is.False);
			AssertValidatesAgainstSchema(composed);
		});
	}

	[Test]
	public void The_actions_editor_offers_the_states_being_drafted_rather_than_only_the_saved_ones()
	{
		// The host's own options endpoint answers a "Set Button State" block from stored widget data, so
		// an edit made in this session is invisible to it until Save - the editor carries the draft list
		// on the actions node instead.
		var host = Render(_twoStates);
		host.ById("activeStateId").Change("on");
		host.ById("root.properties.state-row.manageState.renameState").Raise(UiConfigEvents.Activate, "Recording");

		Assert.Multiple(() =>
		{
			Assert.That(OfferedFlowStates(host).Select(o => o.Value), Is.EqualTo(new[] { "off", "on" }));
			Assert.That(OfferedFlowStates(host).Select(o => o.Label), Is.EqualTo(new[] { "Off", "Recording" }));
		});
	}

	[Test]
	public void The_actions_editor_offers_no_states_while_the_button_has_a_single_appearance()
	{
		var host = Render(new { stateMode = false });

		Assert.That(OfferedFlowStates(host), Is.Empty);
	}

	[Test]
	public void OnStateChange_is_among_the_actions_editors_triggers_only_when_stateMode_is_on()
	{
		var off = Render(new { stateMode = false });
		var on = Render(_twoStates);

		Assert.Multiple(() =>
		{
			Assert.That(TriggersOf(off), Does.Not.Contain("onStateChange"));
			Assert.That(TriggersOf(on), Does.Contain("onStateChange"));
			Assert.That(TriggersOf(on), Is.SupersetOf(TriggersOf(off)), "Turning it on only adds a trigger.");
		});
	}

	[Test]
	public void Appearance_controls_sit_under_three_tabs_with_no_cross_tab_leakage()
	{
		var host = Render(new { });

		var tabs = host.SingleByType(UiConfigPrimitives.Tabs);

		Assert.That(tabs.Children, Has.Count.EqualTo(3));
		Assert.That(tabs.Children.Select(t => t.Type), Is.All.EqualTo(UiConfigPrimitives.Tab));

		var labelTab = tabs.Children.First(t => DescendantIds(t).Contains("label"));
		var backgroundTab = tabs.Children.First(t => DescendantIds(t).Contains("backgroundColor"));
		var borderTab = tabs.Children.First(t => DescendantIds(t).Contains("border"));

		Assert.Multiple(() =>
		{
			Assert.That(labelTab, Is.Not.SameAs(backgroundTab));
			Assert.That(labelTab, Is.Not.SameAs(borderTab));
			Assert.That(backgroundTab, Is.Not.SameAs(borderTab));

			var labelIds = DescendantIds(labelTab);
			Assert.That(labelIds,
				Is.SupersetOf(new[]
				{
					"label", "fontFaceId", "fontSize", "labelX", "labelY", "labelColor", "labelBoxColor",
					"labelShadow", "labelOutlineColor", "labelBoxBorderColor"
				}));
			Assert.That(labelIds, Has.No.Member("backgroundColor"));
			Assert.That(labelIds, Has.No.Member("icon"));
			Assert.That(labelIds, Has.No.Member("border"));

			var backgroundIds = DescendantIds(backgroundTab);
			Assert.That(backgroundIds, Is.SupersetOf(new[] { "backgroundColor", "icon" }));
			Assert.That(backgroundIds, Has.No.Member("label"));
			Assert.That(backgroundIds, Has.No.Member("border"));

			var borderIds = DescendantIds(borderTab);
			Assert.That(borderIds, Does.Contain("border"));
			Assert.That(borderIds, Has.No.Member("label"));
			Assert.That(borderIds, Has.No.Member("backgroundColor"));
			Assert.That(borderIds, Has.No.Member("icon"));
		});
	}

	[Test]
	public void Switching_single_and_multi_state_writes_stateMode_as_a_boolean_and_gates_multi_only_sections()
	{
		var host = Render(new { });

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("stateMode").Type,
				Is.EqualTo(UiConfigPrimitives.Boolean),
				"a choice cannot carry the boolean the schema declares - see issue #837");
			Assert.That(host.ById("stateMode").Flag(UiConfigProperties.Value), Is.False);
			Assert.That(host.FindById("states"), Is.Null);
			Assert.That(host.FindById("stateMapping"), Is.Null);
			Assert.That(TriggersOf(host), Does.Not.Contain("onStateChange"));
		});

		var toMulti = host.ById("stateMode").Change(true);
		Assert.That(toMulti.IsAccepted, Is.True);

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("stateMode").Flag(UiConfigProperties.Value), Is.True);
			Assert.That(host.FindById("states"), Is.Not.Null);
			Assert.That(host.FindById("stateMapping"), Is.Not.Null);
			Assert.That(TriggersOf(host), Does.Contain("onStateChange"));
		});

		host.ById("stateMode").Change(false);

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("stateMode").Flag(UiConfigProperties.Value), Is.False);
			Assert.That(host.FindById("states"), Is.Null);
			Assert.That(host.FindById("stateMapping"), Is.Null);
			Assert.That(TriggersOf(host), Does.Not.Contain("onStateChange"));
		});
	}

	[Test]
	public void Switching_to_multi_state_composes_stateMode_as_a_json_boolean_that_validates_against_the_schema()
	{
		var host = Render(new { });

		host.ById("stateMode").Change(true);

		// The bug this guards against: a segmented choice's own value is the string "multi", which is
		// truthy - so the composed draft has to be checked for its JSON *type*, not merely for whether it
		// is set, or a regression back to a string value would pass unnoticed.
		var stateModeValue = host.ById("stateMode").Property(UiConfigProperties.Value);
		Assert.That(stateModeValue?.ValueKind, Is.EqualTo(JsonValueKind.True));

		var composed = ComposeRootWithStates(host);

		Assert.That(composed.GetProperty("stateMode").ValueKind, Is.EqualTo(JsonValueKind.True));
		AssertValidatesAgainstSchema(composed);
	}

	[Test]
	public void Root_iconDisplay_is_one_node_present_only_once_an_icon_is_set()
	{
		var host = Render(new { });

		Assert.That(host.FindById("iconDisplay"), Is.Null, "No icon yet, so nothing to frame.");

		host.ById("icon").Change(new { type = "icon-pack", reference = "bolt" });

		Assert.That(host.FindById("iconDisplay"), Is.Not.Null);

		host.ById("iconDisplay")
			.Change(new { fit = "cover", zoom = 150d, offsetX = 10d, offsetY = -10d, opacity = 80d });

		var value = host.ById("iconDisplay").Property(UiConfigProperties.Value)!.Value;

		Assert.Multiple(() =>
		{
			Assert.That(value.GetProperty("fit").GetString(), Is.EqualTo("cover"));
			Assert.That(value.GetProperty("zoom").GetDouble(), Is.EqualTo(150));
			Assert.That(value.GetProperty("offsetX").GetDouble(), Is.EqualTo(10));
			Assert.That(value.GetProperty("offsetY").GetDouble(), Is.EqualTo(-10));
			Assert.That(value.GetProperty("opacity").GetDouble(), Is.EqualTo(80));
		});

		AssertValidatesAgainstSchema(ComposeRoot(host));
	}

	[Test]
	public void Per_state_iconDisplay_is_one_node_present_only_once_that_state_has_an_icon()
	{
		var host = Render(_twoStates);
		host.ById("activeStateId").Change("on");

		Assert.That(host.FindById("states.on.appearance.iconDisplay"), Is.Null);
		Assert.That(host.FindById("states.off.appearance.iconDisplay"), Is.Null);

		host.ById("states.on.appearance.icon").Change(new { type = "icon-pack", reference = "bolt" });

		Assert.Multiple(() =>
		{
			Assert.That(host.FindById("states.on.appearance.iconDisplay"), Is.Not.Null);
			Assert.That(host.FindById("states.off.appearance.iconDisplay"), Is.Null, "'off' has no icon of its own.");
		});

		host.ById("states.on.appearance.iconDisplay")
			.Change(new { fit = "cover", zoom = 200d, offsetX = 5d, offsetY = 5d, opacity = 90d });

		var value = host.ById("states.on.appearance.iconDisplay").Property(UiConfigProperties.Value)!.Value;
		Assert.That(value.GetProperty("zoom").GetDouble(), Is.EqualTo(200));
	}

	[Test]
	public void Per_state_iconDisplay_reset_clears_only_that_states_framing()
	{
		var host = Render(TwoFramedStates());
		host.ById("activeStateId").Change("on");

		var result = host.ById("states.on.appearance.iconDisplay").Change(JsonNullElement());

		var value = host.ById("states.on.appearance.iconDisplay").Property(UiConfigProperties.Value)!.Value;
		var states = ComposeRootWithStates(host).GetProperty("states");
		var on = states.EnumerateArray().Single(s => s.GetProperty("id").GetString() == "on");
		var off = states.EnumerateArray().Single(s => s.GetProperty("id").GetString() == "off");
		var storedOnDisplay = JsonNode.Parse(on.GetProperty("appearance").GetProperty("iconDisplay").GetRawText());

		Assert.Multiple(() =>
		{
			Assert.That(result.Outcome, Is.EqualTo(UiDispatchOutcome.Accepted), result.Reason);
			Assert.That(value.GetProperty("fit").GetString(), Is.EqualTo("contain"));
			Assert.That(value.GetProperty("zoom").GetDouble(), Is.EqualTo(100));
			Assert.That(value.GetProperty("offsetX").GetDouble(), Is.EqualTo(0));
			Assert.That(value.GetProperty("offsetY").GetDouble(), Is.EqualTo(0));
			Assert.That(value.GetProperty("opacity").GetDouble(), Is.EqualTo(100));
			Assert.That(ActionButtonIconDisplay.Parse(storedOnDisplay as JsonObject).IsDefault, Is.True);
			Assert.That(off.GetProperty("appearance").GetProperty("iconDisplay").GetProperty("zoom").GetDouble(),
				Is.EqualTo(150));
		});
	}

	[Test]
	public void Per_state_iconDisplay_partial_change_keeps_the_other_stored_fields()
	{
		var host = Render(TwoFramedStates());
		host.ById("activeStateId").Change("on");

		var result = host.ById("states.on.appearance.iconDisplay").Change(new { zoom = 120d });

		var value = host.ById("states.on.appearance.iconDisplay").Property(UiConfigProperties.Value)!.Value;

		Assert.Multiple(() =>
		{
			Assert.That(result.Outcome, Is.EqualTo(UiDispatchOutcome.Accepted), result.Reason);
			Assert.That(value.GetProperty("zoom").GetDouble(), Is.EqualTo(120));
			Assert.That(value.GetProperty("fit").GetString(), Is.EqualTo("cover"));
			Assert.That(value.GetProperty("offsetX").GetDouble(), Is.EqualTo(10));
			Assert.That(value.GetProperty("offsetY").GetDouble(), Is.EqualTo(-10));
			Assert.That(value.GetProperty("opacity").GetDouble(), Is.EqualTo(40));
		});
	}

	[Test]
	public void Root_iconDisplay_reset_returns_the_framing_to_its_defaults()
	{
		var host = Render(new
		{
			icon = new { type = "icon-pack", reference = "bolt" },
			iconDisplay = new { fit = "cover", zoom = 180, offsetX = 10, offsetY = -10, opacity = 40 }
		});

		var result = host.ById("iconDisplay").Change(JsonNullElement());

		var composed = ComposeRoot(host);
		var display = composed.GetProperty("iconDisplay");

		Assert.Multiple(() =>
		{
			Assert.That(result.Outcome, Is.EqualTo(UiDispatchOutcome.Accepted), result.Reason);
			Assert.That(display.GetProperty("fit").GetString(), Is.EqualTo("contain"));
			Assert.That(display.GetProperty("zoom").GetDouble(), Is.EqualTo(100));
			Assert.That(display.GetProperty("offsetX").GetDouble(), Is.EqualTo(0));
			Assert.That(display.GetProperty("offsetY").GetDouble(), Is.EqualTo(0));
			Assert.That(display.GetProperty("opacity").GetDouble(), Is.EqualTo(100));
		});

		AssertValidatesAgainstSchema(composed);
	}

	private static object TwoFramedStates()
	{
		var icon = new { type = "icon-pack", reference = "bolt" };

		return new
		{
			stateMode = true,
			states = new object[]
			{
				new
				{
					id = "off",
					label = "Off",
					appearance = new
					{
						icon,
						iconDisplay = new { fit = "cover", zoom = 150, offsetX = 5, offsetY = 5, opacity = 80 }
					}
				},
				new
				{
					id = "on",
					label = "On",
					appearance = new
					{
						icon,
						iconDisplay = new { fit = "cover", zoom = 180, offsetX = 10, offsetY = -10, opacity = 40 }
					}
				}
			}
		};
	}

	// The harness sends a C# null as an event without payload, while the client's reset sends JSON null.
	private static JsonElement JsonNullElement()
	{
		return JsonElement.Parse("null");
	}

	[Test]
	public void Headings_and_tabs_are_chrome_that_contributes_no_keys()
	{
		var host = Render(new { });

		foreach (var heading in host.ByType(UiConfigPrimitives.Heading))
		{
			Assert.That(heading.HasProperty(UiConfigProperties.Value),
				Is.False,
				$"'{heading.Id}' is a heading - it must never carry a data value.");
		}

		foreach (var tabsOrTab in host.ByType(UiConfigPrimitives.Tabs).Concat(host.ByType(UiConfigPrimitives.Tab)))
		{
			Assert.That(tabsOrTab.HasProperty(UiConfigProperties.Value),
				Is.False,
				$"'{tabsOrTab.Id}' is tab chrome - it must never carry a data value.");
		}

		host.ById("icon").Change(new { type = "icon-pack", reference = "bolt" });
		host.ById("label").Change("Press me");
		host.ById("fontFaceId").Change("inter-400");
		host.ById("backgroundColor").Change("#222222");
		host.ById("iconDisplay")
			.Change(new { fit = "cover", zoom = 150d, offsetX = 10d, offsetY = -10d, opacity = 80d });
		host.ById("border.style").Change("comet");

		var composed = ComposeRoot(host);
		AssertValidatesAgainstSchema(composed);

		Assert.That(composed.EnumerateObject().Select(p => p.Name),
			Is.EquivalentTo(new[]
			{
				"label", "fontFaceId", "fontSize", "labelX", "labelY", "labelColor", "labelBoxColor",
				"labelShadow", "labelOutlineColor", "labelOutlineWidth", "labelBoxBorderColor", "labelBoxBorderWidth",
				"backgroundColor", "icon",
				"iconDisplay", "iconColor", "border"
			}),
			"Only real schema keys should appear in the draft - no heading or tab contributed one.");
	}

	[Test]
	public void The_label_field_does_not_set_literalOnly_so_it_keeps_the_variable_helper()
	{
		var rootHost = Render(new { });
		Assert.That(rootHost.ById("label").HasProperty(UiConfigProperties.LiteralOnly), Is.False);

		var stateHost = Render(_twoStates);
		stateHost.ById("activeStateId").Change("on");
		Assert.That(stateHost.ById("states.on.appearance.label").HasProperty(UiConfigProperties.LiteralOnly), Is.False);
	}

	// ---- font row (issue #837): Font full width, then Style and Size sharing a row -------------------------

	private static readonly FontFaceInfo _interRegular =
		new("inter-400", "Inter", 400, 5, "upright", "Regular", true);

	private static readonly FontFaceInfo _interBold =
		new("inter-700", "Inter", 700, 5, "upright", "Bold", true);

	private static readonly FontFaceInfo _acmeRegular =
		new("acme-400", "Acme", 400, 5, "upright", "Regular", true);

	[Test]
	public void The_font_family_control_is_transient_and_offers_every_family()
	{
		var host = Render(new { fontFaceId = "inter-400" },
			fonts: new FakeFontCatalog(_interRegular, _interBold, _acmeRegular));

		var family = host.ById("fontFamily");

		Assert.Multiple(() =>
		{
			Assert.That(family.Flag(UiConfigProperties.Transient), Is.True);
			Assert.That(family.Text(UiConfigProperties.Value), Is.EqualTo("Inter"));
			var familyNames = family.Property(UiConfigProperties.Options)!.Value.EnumerateArray()
				.Select(o => o.GetProperty("value").GetString())
				.ToList();
			Assert.That(familyNames, Is.EquivalentTo(new[] { "", "Inter", "Acme" }));
		});
	}

	[Test]
	public void Each_family_option_names_its_regular_face_so_the_picker_can_draw_it_in_that_font()
	{
		var host = Render(new { fontFaceId = "inter-400" },
			fonts: new FakeFontCatalog(_interBold, _interRegular, _acmeRegular));

		var previews = host.ById("fontFamily").Property(UiConfigProperties.Options)!.Value.EnumerateArray()
			.Where(o => o.GetProperty("value").GetString() != "")
			.ToDictionary(o => o.GetProperty("value").GetString()!,
				o => o.GetProperty("metadata").GetProperty("fontFaceId").GetString());

		Assert.That(previews,
			Is.EquivalentTo(new Dictionary<string, string?>
			{
				["Inter"] = "inter-400",
				["Acme"] = "acme-400"
			}));
	}

	[Test]
	public void Picking_a_family_resolves_it_to_that_familys_first_real_fontFaceId()
	{
		// The family control's own write never reaches the draft - config-draft.util.spec.ts covers that,
		// client-side, where the skip actually happens (UiInput.Transient). What the host owns is resolving
		// a family choice to a real fontFaceId, which is what this asserts.
		var host = Render(new { fontFaceId = "inter-400" },
			fonts: new FakeFontCatalog(_interRegular, _interBold, _acmeRegular));

		host.ById("fontFamily").Change("Acme");

		Assert.That(host.ById("fontFaceId").Text(UiConfigProperties.Value), Is.EqualTo("acme-400"));

		var composed = ComposeRoot(host);
		Assert.That(composed.GetProperty("fontFaceId").GetString(), Is.EqualTo("acme-400"));
	}

	[Test]
	public void Style_offers_only_the_selected_familys_own_faces()
	{
		var host = Render(new { fontFaceId = "inter-400" },
			fonts: new FakeFontCatalog(_interRegular, _interBold, _acmeRegular));

		var styleOptions = host.ById("fontFaceId").Property(UiConfigProperties.Options)!.Value.EnumerateArray()
			.Select(o => o.GetProperty("value").GetString())
			.ToList();

		Assert.That(styleOptions, Is.EquivalentTo(new[] { "inter-400", "inter-700" }));
	}

	[Test]
	public void Font_starts_on_inherited_and_neither_dropdown_shows_an_unreachable_default()
	{
		var host = Render(new { }, fonts: new FakeFontCatalog(_interRegular, _interBold, _acmeRegular));

		var family = host.ById("fontFamily");
		var firstOption = family.Property(UiConfigProperties.Options)!.Value.EnumerateArray().First();

		Assert.Multiple(() =>
		{
			Assert.That(family.Text(UiConfigProperties.Value), Is.Empty);
			Assert.That(firstOption.GetProperty("value").GetString(), Is.Empty);
			Assert.That(firstOption.GetProperty("label").GetRawText(),
				Does.Contain("Forms.InheritableSetting.Inherited"));
			Assert.That(family.HasProperty(UiConfigProperties.Placeholder), Is.False);
			Assert.That(host.ById("fontFaceId").HasProperty(UiConfigProperties.Placeholder), Is.False);
		});
	}

	[Test]
	public void Choosing_inherited_removes_the_buttons_own_font()
	{
		var host = Render(new { fontFaceId = "inter-400" },
			fonts: new FakeFontCatalog(_interRegular, _interBold, _acmeRegular));

		host.ById("fontFamily").Change("");

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("fontFamily").Text(UiConfigProperties.Value), Is.Empty);
			Assert.That(host.ById("fontFaceId").Text(UiConfigProperties.Value), Is.Empty);
		});
	}

	[Test]
	public void A_font_that_is_no_longer_installed_can_still_be_reset_to_inherited()
	{
		var host = Render(new { fontFaceId = "gone-400" },
			fonts: new FakeFontCatalog(_interRegular, _interBold, _acmeRegular));

		Assert.That(host.ById("fontFamily").Text(UiConfigProperties.Value), Is.Not.Empty);

		host.ById("fontFamily").Change("");

		Assert.That(host.ById("fontFaceId").Text(UiConfigProperties.Value), Is.Empty);
	}

	[Test]
	public void Style_is_disabled_until_a_font_is_chosen()
	{
		var host = Render(new { }, fonts: new FakeFontCatalog(_interRegular, _interBold, _acmeRegular));

		Assert.That(host.ById("fontFaceId").Flag(UiConfigProperties.Disabled), Is.True);

		host.ById("fontFamily").Change("Inter");

		Assert.That(host.ById("fontFaceId").Flag(UiConfigProperties.Disabled), Is.False);
	}

	[Test]
	public void Choosing_inherited_on_a_state_removes_that_states_own_font()
	{
		var host = Render(_twoStates, fonts: new FakeFontCatalog(_interRegular, _interBold, _acmeRegular));
		host.ById("activeStateId").Change("on");
		host.ById("states.on.appearance.fontFamily").Change("Inter");

		host.ById("states.on.appearance.fontFamily").Change("");

		var on = ReadStates(host).First(s => Id(s) == "on");
		var hasOwnFont = on.TryGetProperty("appearance", out var appearance)
			&& appearance.TryGetProperty("fontFaceId", out _);
		Assert.That(hasOwnFont, Is.False);
	}

	// ---- the state row's "Manage this state" menu (issue #837) ----------------------------------------------

	[Test]
	public void The_third_state_row_control_is_a_manage_menu_offering_rename_move_and_delete()
	{
		var host = Render(_twoStates);

		var manage = host.ById("root.properties.state-row.manageState");

		Assert.Multiple(() =>
		{
			Assert.That(manage.Type, Is.EqualTo(UiConfigPrimitives.Menu));
			Assert.That(manage.Text(UiConfigProperties.Icon), Is.EqualTo("dots-vertical"));
			// Label crosses as a localized reference, resolved client-side (S11 in WeatherWidgetViewTests
			// documents the same shape) - asserting the raw reference is what keeps this test from silently
			// passing against whatever English happens to say today.
			Assert.That(manage.Property(UiConfigProperties.Label)!.Value.GetRawText(),
				Is.EqualTo("""{"$localized":{"scope":"macrodeck.app","key":"Widgets.Editor.ManageThisState"}}"""));
			Assert.That(manage.Children.Select(child => child.Id),
				Is.EqualTo(new[]
					{
						"root.properties.state-row.manageState.renameState",
						"root.properties.state-row.manageState.moveStateUp",
						"root.properties.state-row.manageState.moveStateDown",
						"root.properties.state-row.manageState.deleteState"
					})
					.AsCollection);
		});
	}

	[Test]
	public void Rename_asks_for_the_new_name_starting_from_the_current_one_and_delete_asks_before_removing()
	{
		var host = Render(_twoStates);
		host.ById("activeStateId").Change("on");

		var rename = host.ById("root.properties.state-row.manageState.renameState");
		var delete = host.ById("root.properties.state-row.manageState.deleteState");

		Assert.Multiple(() =>
		{
			Assert.That(rename.Text(UiConfigProperties.PromptValue), Is.EqualTo("On"));
			Assert.That(delete.HasProperty(UiConfigProperties.ConfirmMessage), Is.True);
			Assert.That(delete.Flag(UiConfigProperties.ConfirmDanger), Is.True);
		});

		rename.Raise(UiConfigEvents.Activate, "  Recording  ");
		rename.Raise(UiConfigEvents.Activate, "   ");
		host.ById("root.properties.state-row.manageState.renameState").Raise(UiConfigEvents.Activate);

		Assert.That(ReadStates(host).Single(state => Id(state) == "on").GetProperty("label").GetString(),
			Is.EqualTo("Recording"),
			"a blank name or an answer without text leaves the name alone");

		host.ById("root.properties.state-row.manageState.deleteState").Activate();

		Assert.Multiple(() =>
		{
			Assert.That(ReadStates(host).Select(Id), Is.EqualTo(new[] { "off" }));
			Assert.That(host.FindById("root.properties.state-row.manageState.deleteState"),
				Is.Null,
				"a stateful button keeps at least one state");
		});
	}

	// ---- the live state line (issue #837) --------------------------------------------------------------------

	[Test]
	public void The_live_state_line_names_the_state_the_widget_is_actually_showing()
	{
		var host = Render(_twoStates, liveState: new WidgetStateOption("on", LocalizedText.FromLiteral("On")));

		var live = host.ById("root.properties.live-state");

		Assert.Multiple(() =>
		{
			Assert.That(live.Text(UiConfigProperties.Severity), Is.EqualTo("success"));
			// Text crosses as a localized reference with its {name} argument, resolved client-side - see the
			// same raw-reference assertion in WeatherWidgetViewTests's S11.
			Assert.That(live.Property(UiConfigProperties.Text)!.Value.GetRawText(),
				Is.EqualTo(
					"""{"$localized":{"scope":"macrodeck.app","key":"Widgets.Editor.CurrentlyState","arguments":{"name":"On"}}}"""));
		});
	}

	// The list is where a user looks for "which state is it on right now", so the answer is in the list -
	// the line under it only covers the case where the live state is not the one on screen.
	[Test]
	public void The_state_list_marks_the_state_the_widget_is_on_right_now()
	{
		var host = Render(_twoStates, liveState: new WidgetStateOption("on", LocalizedText.FromLiteral("On")));

		var options = host.ById("activeStateId").Property(UiConfigProperties.Options)!.Value;

		// Every option carries the key; only a marked one carries a value under it.
		var badges = options.EnumerateArray()
			.Select(option => (
				Id: option.GetProperty("value").GetString(),
				HasBadge: option.TryGetProperty("badge", out var badge) && badge.ValueKind is not JsonValueKind.Null))
			.ToList();

		Assert.Multiple(() =>
		{
			Assert.That(badges.Single(o => o.Id == "on").HasBadge, Is.True);
			Assert.That(badges.Single(o => o.Id == "off").HasBadge, Is.False);
		});
	}

	// Said twice, it reads as two different facts. The list already badges the live state, so the line is
	// the answer only while the state being edited is a different one.
	[Test]
	public void The_live_state_line_is_absent_while_the_live_state_is_the_one_being_edited()
	{
		var host = Render(_twoStates, liveState: new WidgetStateOption("off", LocalizedText.FromLiteral("Off")));

		Assert.That(host.FindById("root.properties.live-state"), Is.Null);
	}

	[Test]
	public void The_live_state_line_is_absent_without_a_known_live_state_or_outside_multi_state()
	{
		Assert.That(Render(_twoStates).FindById("root.properties.live-state"), Is.Null);
		Assert.That(Render(new { }, liveState: new WidgetStateOption("off", LocalizedText.FromLiteral("Off")))
				.FindById("root.properties.live-state"),
			Is.Null,
			"Single state has no state row at all");
	}

	// ---- the label colour's reset affordance (issue #837) --------------------------------------------------

	[Test]
	public void Label_color_supports_reset_to_unset()
	{
		var host = Render(new { labelColor = "#123456" });

		var labelColor = host.ById("labelColor");

		Assert.Multiple(() =>
		{
			Assert.That(labelColor.Flag(UiConfigProperties.SupportsReset), Is.True);
			Assert.That(labelColor.Text(UiConfigProperties.DefaultValue), Is.EqualTo(string.Empty));
		});
	}

	[Test]
	public void Label_box_color_sits_in_the_label_tab_and_supports_reset_to_unset()
	{
		var host = Render(new { labelBoxColor = "#123456" });

		var labelBoxColor = host.ById("labelBoxColor");

		Assert.Multiple(() =>
		{
			Assert.That(labelBoxColor.Text(UiConfigProperties.Value), Is.EqualTo("#123456"));
			Assert.That(labelBoxColor.Flag(UiConfigProperties.SupportsReset), Is.True);
			Assert.That(labelBoxColor.Text(UiConfigProperties.DefaultValue), Is.EqualTo(string.Empty));
		});
	}

	[Test]
	public void
		A_new_button_starts_with_the_shadow_on_and_offers_outline_widths_up_to_three_and_box_borders_up_to_five()
	{
		var host = Render(new { labelOutlineColor = "#111111", labelBoxBorderColor = "#222222" });

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("labelShadow").Flag(UiConfigProperties.Value), Is.True);
			Assert.That(host.ById("labelOutlineColor").Flag(UiConfigProperties.SupportsReset), Is.True);
			Assert.That(host.ById("labelBoxBorderColor").Flag(UiConfigProperties.SupportsReset), Is.True);
			Assert.That(host.ById("labelOutlineWidth").Number(UiConfigProperties.Max), Is.EqualTo(3));
			Assert.That(host.ById("labelBoxBorderWidth").Number(UiConfigProperties.Max), Is.EqualTo(5));
		});
	}

	[Test]
	public void The_shadow_comes_first_and_each_stroke_width_shares_one_line_with_its_colour()
	{
		var host = Render(new { labelOutlineColor = "#111111", labelBoxBorderColor = "#222222" });
		var labelTab = host.SingleByType(UiConfigPrimitives.Tabs)
			.Children
			.First(t => DescendantIds(t).Contains("label"));
		var order = DescendantIds(labelTab);

		Assert.That(new[] { "labelShadow", "labelColor", "labelOutlineColor", "labelBoxColor", "labelBoxBorderColor" }
				.Select(id => order.IndexOf(id)),
			Is.Ordered.And.All.GreaterThanOrEqualTo(0));

		foreach (var (color, width) in new[]
			{ ("labelOutlineColor", "labelOutlineWidth"), ("labelBoxBorderColor", "labelBoxBorderWidth") })
		{
			var row = ParentOf(labelTab, color)!;

			Assert.Multiple(() =>
			{
				Assert.That(row.Type, Is.EqualTo(UiConfigPrimitives.Stack));
				Assert.That(row.Text(UiConfigProperties.Direction), Is.EqualTo("horizontal"));
				Assert.That(row.Flag(UiConfigProperties.Wrap), Is.False);
				Assert.That(row.Children.Select(c => c.Id), Is.EqualTo(new[] { color, width }));
				Assert.That(host.ById(width).Flag(UiConfigProperties.HideLabel), Is.True);
				Assert.That(host.ById(width).Text(UiConfigProperties.Label), Is.Not.Empty);
			});
		}
	}

	[Test]
	public void A_stroke_width_is_offered_only_while_its_colour_is_set()
	{
		var host = Render(new { labelBoxBorderColor = "#123456" });

		Assert.Multiple(() =>
		{
			Assert.That(host.FindById("labelOutlineWidth"), Is.Null);
			Assert.That(host.FindById("labelBoxBorderWidth"), Is.Not.Null);
		});

		host.ById("labelOutlineColor").Change("#ff0000");
		host.ById("labelBoxBorderColor").Change(string.Empty);

		Assert.Multiple(() =>
		{
			Assert.That(host.FindById("labelOutlineWidth"), Is.Not.Null);
			Assert.That(host.FindById("labelBoxBorderWidth"), Is.Null);
		});
	}

	[Test]
	public void A_section_is_marked_only_while_one_of_its_settings_differs_from_the_default()
	{
		var host = Render(new { stateMode = false, label = "Main" });

		Assert.Multiple(() =>
		{
			Assert.That(Section(host, "type").Flag(UiConfigProperties.Modified), Is.Not.True);
			Assert.That(Section(host, "place").Flag(UiConfigProperties.Modified), Is.Not.True);
			Assert.That(Section(host, "look").Flag(UiConfigProperties.Modified), Is.Not.True);
		});

		host.ById("fontSize").Change(30d);
		host.ById("labelX").Change(10d);

		Assert.Multiple(() =>
		{
			Assert.That(Section(host, "type").Flag(UiConfigProperties.Modified), Is.True);
			Assert.That(Section(host, "place").Flag(UiConfigProperties.Modified), Is.True);
			Assert.That(Section(host, "look").Flag(UiConfigProperties.Modified), Is.Not.True);
		});
	}

	[Test]
	public void Resetting_a_section_restores_only_its_own_settings()
	{
		var host = Render(new
		{
			stateMode = false,
			label = "Main",
			fontSize = 30,
			labelX = 10,
			labelColor = "#00ff00",
			labelOutlineColor = "#ff0000",
			labelOutlineWidth = 3d,
			labelShadow = false
		});

		Section(host, "look").Raise(UiConfigEvents.Reset);

		Assert.Multiple(() =>
		{
			Assert.That(Section(host, "look").Flag(UiConfigProperties.Modified), Is.Not.True);
			Assert.That(host.ById("labelColor").Text(UiConfigProperties.Value), Is.Null.Or.Empty);
			Assert.That(host.ById("labelOutlineColor").Text(UiConfigProperties.Value), Is.Null.Or.Empty);
			Assert.That(host.ById("labelShadow").Flag(UiConfigProperties.Value), Is.True);
			Assert.That(host.ById("label").Text(UiConfigProperties.Value), Is.EqualTo("Main"));
			Assert.That(host.ById("fontSize").Number(UiConfigProperties.Value), Is.EqualTo(30));
			Assert.That(host.ById("labelX").Number(UiConfigProperties.Value), Is.EqualTo(10));
		});

		Section(host, "type").Raise(UiConfigEvents.Reset);

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("fontSize").Number(UiConfigProperties.Value),
				Is.EqualTo(ActionButtonWidgetData.DefaultFontSizePercent));
			Assert.That(host.ById("labelX").Number(UiConfigProperties.Value), Is.EqualTo(10));
		});
	}

	[Test]
	public void Resetting_a_section_of_a_state_makes_it_inherit_the_button_again()
	{
		var host = Render(new
		{
			stateMode = true,
			fontSize = 20,
			labelColor = "#111111",
			states = new object[] { new { id = "off", label = "Off" }, new { id = "on", label = "On" } }
		});
		host.ById("activeStateId").Change("on");

		Assert.That(Section(host, "type").Flag(UiConfigProperties.Modified), Is.Not.True);

		host.ById("states.on.appearance.fontSize").Change(40d);
		host.ById("states.on.appearance.labelColor").Change("#ff0000");

		Assert.That(Section(host, "type").Flag(UiConfigProperties.Modified), Is.True);

		Section(host, "type").Raise(UiConfigEvents.Reset);
		var on = ReadStates(host).First(s => Id(s) == "on").GetProperty("appearance");

		Assert.Multiple(() =>
		{
			Assert.That(on.TryGetProperty("fontSize", out _), Is.False);
			Assert.That(on.GetProperty("labelColor").GetString(), Is.EqualTo("#ff0000"));
			Assert.That(host.ById("states.on.appearance.fontSize").Number(UiConfigProperties.Value), Is.EqualTo(20));
			Assert.That(Section(host, "type").Flag(UiConfigProperties.Modified), Is.Not.True);
			Assert.That(Section(host, "look").Flag(UiConfigProperties.Modified), Is.True);
		});
	}

	[Test]
	public void Resetting_a_section_of_an_additional_label_keeps_its_text_and_position()
	{
		var host = Render(new
		{
			stateMode = false,
			label = "Main",
			extraLabels = new object[]
			{
				new { id = "a", label = "Two", fontSize = 22, labelX = 0, labelY = 100, labelColor = "#00ff00" }
			}
		});
		host.ById("labelPicker").Change("1");

		Section(host, "type").Raise(UiConfigEvents.Reset);
		var extra = ReadExtraLabels(host).Single();

		Assert.Multiple(() =>
		{
			Assert.That(extra.TryGetProperty("fontSize", out _), Is.False);
			Assert.That(extra.GetProperty("label").GetString(), Is.EqualTo("Two"));
			Assert.That(extra.GetProperty("labelX").GetDouble(), Is.EqualTo(0));
			Assert.That(extra.GetProperty("labelY").GetDouble(), Is.EqualTo(100));
			Assert.That(extra.GetProperty("labelColor").GetString(), Is.EqualTo("#00ff00"));
			Assert.That(Section(host, "type").Flag(UiConfigProperties.Modified), Is.Not.True);
			Assert.That(Section(host, "look").Flag(UiConfigProperties.Modified), Is.True);
		});
	}

	[Test]
	public void A_state_shows_the_root_label_style_it_inherits_until_it_overrides_one_part_of_it()
	{
		var host = Render(new
		{
			stateMode = true,
			labelShadow = false,
			labelOutlineColor = "#111111",
			labelOutlineWidth = 2d,
			states = new object[] { new { id = "off", label = "Off" }, new { id = "on", label = "On" } }
		});

		host.ById("activeStateId").Change("on");

		Assert.Multiple(() =>
		{
			Assert.That(host.ById("states.on.appearance.labelShadow").Flag(UiConfigProperties.Value), Is.False);
			Assert.That(host.ById("states.on.appearance.labelOutlineWidth").Number(UiConfigProperties.Value),
				Is.EqualTo(2));
			Assert.That(host.ById("states.on.appearance.labelOutlineWidth").Flag(UiConfigProperties.Disabled),
				Is.Not.True);
			Assert.That(host.FindById("states.on.appearance.labelBoxBorderWidth"), Is.Null);
		});

		host.ById("states.on.appearance.labelOutlineWidth").Change(2.5d);

		var on = ReadStates(host).First(s => Id(s) == "on").GetProperty("appearance");
		var data = JsonSerializer.SerializeToElement(new
		{
			stateMode = true,
			labelOutlineColor = "#111111",
			labelOutlineWidth = 2d,
			states = new object[] { new { id = "on", appearance = JsonNode.Parse(on.GetRawText()) } }
		});
		var resolved = ActionButtonWidgetData.Parse(data).Resolve("on");

		Assert.Multiple(() =>
		{
			Assert.That(on.GetProperty("labelOutlineWidth").GetDouble(), Is.EqualTo(2.5));
			Assert.That(on.TryGetProperty("labelOutlineColor", out _), Is.False);
			Assert.That(resolved.LabelOutlineColor, Is.EqualTo("#111111"));
			Assert.That(resolved.LabelOutlineWidth, Is.EqualTo(2.5));
		});
		AssertValidatesAgainstSchema(ComposeRootWithStates(host));
	}

	[Test]
	public void Background_and_border_colours_support_reset_to_unset()
	{
		var host = Render(new { backgroundColor = "#123456", border = new { style = "static", color = "#654321" } });

		var backgroundColor = host.ById("backgroundColor");
		var borderColor = host.ById("border.color");

		Assert.Multiple(() =>
		{
			Assert.That(backgroundColor.Flag(UiConfigProperties.SupportsReset), Is.True);
			Assert.That(backgroundColor.Text(UiConfigProperties.DefaultValue), Is.EqualTo(string.Empty));
			Assert.That(borderColor.Flag(UiConfigProperties.SupportsReset), Is.True);
			Assert.That(borderColor.Text(UiConfigProperties.DefaultValue), Is.EqualTo(string.Empty));
		});
	}

	[Test]
	public async Task A_config_surface_naming_a_different_widget_type_is_declined()
	{
		// The decline check runs before any of the provider's other collaborators are touched (mirrors
		// SliderWidgetConfigTests's own decline test), so everything but the two it actually reads -
		// IIntegrationRegistry and IFontCatalog - can be null: this session is refused before construction
		// ever gets that far.
		var provider = new ActionButtonWidgetUiProvider(null!,
			null!,
			null!,
			null!,
			null!,
			new WidgetStateSubscriptionTracker(),
			new LabelSubscriptionTracker(),
			new LabelRenderChannel(),
			null!,
			null!,
			null!,
			null!,
			new FakeIntegrationRegistry(),
			new FakeFontCatalog(),
			null!,
			null!,
			TimeProvider.System,
			new Devices.Surfaces.StubIconPackCache());

		var surface = ConfigSurface(WidgetTypeIds.Clock, "{}");

		var session = await provider.CreateSessionAsync(new UiSessionRequest { Surface = surface, UiModelVersion = 1 },
			CancellationToken.None);

		Assert.That(session, Is.Null);
	}

	/// <summary>
	/// The framing preview draws the button, so it has to be shaped like the button: a widget two cells wide
	/// and one tall frames at 2, not at square. The ratio comes from the surface rather than the stored data
	/// because geometry belongs to the deck, and a configuration tree neither reads nor writes it.
	/// </summary>
	[Test]
	public void The_framing_preview_is_shaped_like_the_widget_on_the_deck()
	{
		var stored = new
		{
			icon = new { type = "icon-pack", reference = "bolt" },
			iconDisplay = new { fit = "contain", zoom = 100, offsetX = 0, offsetY = 0, opacity = 100 }
		};

		var wide = Render(stored, 2);
		var square = Render(stored);

		Assert.Multiple(() =>
		{
			Assert.That(wide.ById("iconDisplay").Property(UiConfigProperties.AspectRatio)?.GetDouble(),
				Is.EqualTo(2));
			Assert.That(square.ById("iconDisplay").Property(UiConfigProperties.AspectRatio)?.GetDouble(),
				Is.EqualTo(1));
		});
	}

	// ---- helpers -----------------------------------------------------------------------------------------

	private static UiTestHost Render(
		object data,
		double aspectRatio = 1,
		WidgetStateOption? liveState = null,
		IFontCatalog? fonts = null,
		ActionButtonLabelClipboard? clipboard = null)
	{
		var registry = new FakeIntegrationRegistry();
		var clock = TimeProvider.System;

		return UiTestHost.Render(ActionButtonWidgetConfigView.Build(JsonSerializer.SerializeToElement(data),
			aspectRatio,
			registry,
			fonts ?? new FakeFontCatalog(),
			liveState,
			new ActionButtonConfigContext(new ActionProviderProbe(registry,
					new RemoteIconProviderActionRegistry(null!, null!, null!),
					clock,
					Serilog.Core.Logger.None),
				TestLocalization.Resolver,
				"en",
				clock,
				new Devices.Surfaces.StubIconPackCache(),
				CancellationToken.None) { LabelClipboard = clipboard ?? new ActionButtonLabelClipboard() }));
	}

	private static UiTestNode BySuffix(UiTestHost host, string suffix)
	{
		return host.ById(DescendantIds(host.Root).Single(id => id.EndsWith(suffix, StringComparison.Ordinal)));
	}

	private static UiTestNode Section(UiTestHost host, string name)
	{
		return host.ById(DescendantIds(host.Root)
			.Single(id => id[(id.LastIndexOf('.') + 1)..] is var key
				&& (key == name || key.StartsWith($"{name}-", StringComparison.Ordinal))));
	}

	private static bool HasSuffix(UiTestHost host, string suffix)
	{
		return DescendantIds(host.Root).Any(id => id.EndsWith(suffix, StringComparison.Ordinal));
	}

	private static List<JsonElement> ReadExtraLabels(UiTestHost host, string id = "extraLabels")
	{
		var value = host.ById(id).Property(UiConfigProperties.Value);

		return value is { ValueKind: JsonValueKind.Array } array ? [.. array.EnumerateArray()] : [];
	}

	private static object[] FlowWith(params string[] blockIds)
	{
		return
		[
			new
			{
				id = "flow-1",
				triggerType = "short-press",
				children = blockIds
					.Select(id => new { id, integrationId = "int", actionId = "act", label = string.Empty })
					.ToArray()
			}
		];
	}

	private static object StatesData(int count)
	{
		return new
		{
			stateMode = true,
			states = Enumerable.Range(0, count)
				.Select(i => new { id = $"s{i}", label = $"State {i}" })
				.ToArray()
		};
	}

	private static string Id(JsonElement state)
	{
		return state.GetProperty("id").GetString()!;
	}

	/// <summary>This node's own id plus every descendant's, depth-first - used to check which tab a control
	/// landed in without depending on how deep the chrome nests it.</summary>
	private static List<string> DescendantIds(UiTestNode node)
	{
		var ids = new List<string> { node.Id };

		foreach (var child in node.Children)
		{
			ids.AddRange(DescendantIds(child));
		}

		return ids;
	}

	private static UiTestNode? ParentOf(UiTestNode node, string childId)
	{
		return node.Children.Any(c => c.Id == childId)
			? node
			: node.Children.Select(c => ParentOf(c, childId)).FirstOrDefault(p => p is not null);
	}

	private static List<JsonElement> ReadStates(UiTestHost host)
	{
		var value = host.ById("states").Property(UiConfigProperties.Value);

		return value is { ValueKind: JsonValueKind.Array } array ? [.. array.EnumerateArray()] : [];
	}

	private static List<(string Value, string Label)> OfferedFlowStates(UiTestHost host)
	{
		var states = host.ById("flows").Property(UiConfigProperties.States);

		return states is { ValueKind: JsonValueKind.Array } array
			? array.EnumerateArray()
				.Select(option => (option.GetProperty("value").GetString() ?? string.Empty,
					option.GetProperty("label").GetString() ?? string.Empty))
				.ToList()
			: [];
	}

	private static List<string> TriggersOf(UiTestHost host)
	{
		var triggers = host.ById("flows").Property(UiConfigProperties.Triggers);

		return triggers is { ValueKind: JsonValueKind.Array } array
			? array.EnumerateArray().Select(t => t.GetString() ?? string.Empty).ToList()
			: [];
	}

	private static JsonElement ComposeRoot(UiTestHost host)
	{
		var shownIcon = host.ById("iconPicker").Text(UiConfigProperties.Value);
		host.ById("iconPicker").Change("primary");
		var data = new Dictionary<string, object?>
		{
			["label"] = host.ById("label").Text(UiConfigProperties.Value),
			["fontFaceId"] = host.ById("fontFaceId").Text(UiConfigProperties.Value),
			["fontSize"] = host.ById("fontSize").Number(UiConfigProperties.Value),
			["labelX"] = host.ById("labelX").Number(UiConfigProperties.Value),
			["labelY"] = host.ById("labelY").Number(UiConfigProperties.Value),
			["labelColor"] = host.ById("labelColor").Text(UiConfigProperties.Value),
			["labelBoxColor"] = host.ById("labelBoxColor").Text(UiConfigProperties.Value),
			["labelShadow"] = host.ById("labelShadow").Flag(UiConfigProperties.Value),
			["labelOutlineColor"] = host.ById("labelOutlineColor").Text(UiConfigProperties.Value),
			["labelOutlineWidth"] = host.FindById("labelOutlineWidth")?.Number(UiConfigProperties.Value) ?? 1,
			["labelBoxBorderColor"] = host.ById("labelBoxBorderColor").Text(UiConfigProperties.Value),
			["labelBoxBorderWidth"] = host.FindById("labelBoxBorderWidth")?.Number(UiConfigProperties.Value) ?? 1,
			["backgroundColor"] = host.ById("backgroundColor").Text(UiConfigProperties.Value),
			["icon"] = host.ById("icon").Property(UiConfigProperties.Value),
			["iconDisplay"] = host.FindById("iconDisplay")?.Property(UiConfigProperties.Value),
			["iconColor"] = host.FindById("iconColor")?.Text(UiConfigProperties.Value),
			["border"] = new Dictionary<string, object?>
			{
				["style"] = host.ById("border.style").Text(UiConfigProperties.Value),
				["color"] = host.ById("border.color").Text(UiConfigProperties.Value)
			}
		};

		host.ById("iconPicker").Change("secondary");
		if (host.FindById("secondaryIconPlacement") is not null)
		{
			data["secondaryIcon"] = host.ById("secondaryIcon").Property(UiConfigProperties.Value);
			data["secondaryIconPlacement"] = host.ById("secondaryIconPlacement").Text(UiConfigProperties.Value);
			data["secondaryIconColor"] = host.ById("secondaryIconColor").Text(UiConfigProperties.Value);
			data["secondaryIconDisplay"] = host.ById("secondaryIconDisplay").Property(UiConfigProperties.Value);
		}

		host.ById("iconPicker").Change(shownIcon!);
		return JsonSerializer.SerializeToElement(data);
	}

	private static JsonElement ComposeRootWithStates(UiTestHost host)
	{
		var root = new JsonObject
		{
			// Read from the node's own value, not hard-coded, so a regression back to the segmented
			// control's string value ("multi") shows up here rather than being papered over.
			["stateMode"]
				= JsonNode.Parse(host.ById("stateMode").Property(UiConfigProperties.Value)!.Value.GetRawText()),
			["states"] = JsonNode.Parse(host.ById("states").Property(UiConfigProperties.Value)!.Value.GetRawText())
		};

		if (host.FindById("stateMapping")?.Property(UiConfigProperties.Value) is { } mapping)
		{
			root["stateMapping"] = JsonNode.Parse(mapping.GetRawText());
		}

		if (host.FindById("cycleStatesOnPress")?.Property(UiConfigProperties.Value) is { } cycle)
		{
			root["cycleStatesOnPress"] = JsonNode.Parse(cycle.GetRawText());
		}

		return JsonSerializer.Deserialize<JsonElement>(root.ToJsonString());
	}

	private static void AssertValidatesAgainstSchema(JsonElement composed)
	{
		var provider = new WidgetDataSchemaProvider(new WidgetTypeRegistry(new RecordingMediator()));

		Assert.That(provider.TryGet(WidgetTypeIds.ActionButton, out var schema), Is.True);
		Assert.That(WidgetDataSchema.Validate(schema!, composed), Is.Empty);
	}

	private static UiSurface ConfigSurface(string widgetType, string widgetData)
	{
		return new UiSurface
		{
			Kind = UiSurfaceKinds.Config,
			SessionMode = UiSessionModes.Exclusive,
			Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
			{
				[UiConfigSurfaceAttributes.EntryPoint]
					= JsonSerializer.SerializeToElement(UiConfigEntryPoints.WidgetConfig),
				[UiConfigSurfaceAttributes.WidgetId] = JsonSerializer.SerializeToElement(Guid.NewGuid().ToString()),
				[UiConfigSurfaceAttributes.WidgetType] = JsonSerializer.SerializeToElement(widgetType),
				[UiConfigSurfaceAttributes.WidgetData] = JsonSerializer.Deserialize<JsonElement>(widgetData)
			}
		};
	}

	private sealed class FakeFontCatalog : IFontCatalog
	{
		private readonly List<FontFaceInfo> _faces;

		public FakeFontCatalog(params FontFaceInfo[] faces)
		{
			_faces = faces.ToList();
		}

		public IReadOnlyList<FontFaceInfo> GetFaces()
		{
			return _faces;
		}

		public byte[]? GetFaceFile(string faceId)
		{
			return null;
		}
	}
}
