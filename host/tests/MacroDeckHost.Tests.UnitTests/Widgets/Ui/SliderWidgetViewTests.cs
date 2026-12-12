using System.Text.Json;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using MacroDeck.Ui.Components;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Widgets.Slider;

namespace MacroDeckHost.Tests.UnitTests.Widgets.Ui;

[TestFixture]
public class SliderWidgetViewTests
{
	private static readonly IReadOnlyList<UiEventHandler> _boundEvents =
	[
		UiEventHandler.On(UiComponentEvents.Adjust, _ => UiEventOutcome.Accepted),
		UiEventHandler.On(UiComponentEvents.Change, _ => UiEventOutcome.Accepted)
	];

	private static readonly string[] _bothEventNames = ["adjust", "change"];

	private static readonly string[] _verticalChildIds = ["slider.header", "slider.track", "slider.value"];

	[Test]
	public void Label_and_value_are_shown_exactly_when_showLabel_and_showValue_are_set()
	{
		var both = Render(new { label = "Vol", showLabel = true, showValue = true, action = Action() });
		var neither = Render(new { label = "Vol", showLabel = false, showValue = false, action = Action() });

		Assert.Multiple(() =>
		{
			Assert.That(both.FindById("slider.header.lead.label"), Is.Not.Null);
			Assert.That(both.FindById("slider.header.value"), Is.Not.Null);
			Assert.That(neither.FindById("slider.header"),
				Is.Null,
				"neither an icon nor a label nor a value leaves nothing for the header to hold");
		});
	}

	[Test]
	public void An_unbound_slider_is_a_065_level_with_no_events_property()
	{
		var host = Render(new { });

		var track = host.ById("slider.track");

		Assert.Multiple(() =>
		{
			Assert.That(track.Number("level"), Is.EqualTo(0.65).Within(1e-9));
			Assert.That(track.HasProperty("events"), Is.False);
		});
	}

	[Test]
	public void A_bound_slider_declares_both_event_names()
	{
		var host = Render(new { action = Action() }, _boundEvents);

		var events = host.ById("slider.track").Property("events");

		Assert.That(events, Is.Not.Null);

		var names = events!.Value.EnumerateArray().Select(e => e.GetString()).ToList();

		Assert.That(names, Is.EquivalentTo(_bothEventNames));
	}

	[Test]
	public void A_configured_hex_colour_reaches_levelColor_while_a_theme_token_and_garbage_do_not()
	{
		var configured = Render(new { color = "#123ABC" });
		var themed = Render(new { color = "var(--color-accent)" });
		var garbage = Render(new { color = "not-a-colour" });

		Assert.Multiple(() =>
		{
			Assert.That(configured.ById("slider.track").Text("levelColor"), Is.EqualTo("#123abc"));
			Assert.That(themed.ById("slider.track").HasProperty("levelColor"),
				Is.False,
				"the retired client's CSS-variable token means unset, not a literal colour");
			Assert.That(garbage.ById("slider.track").HasProperty("levelColor"), Is.False);
		});
	}

	[Test]
	public void A_named_css_colour_normalises_to_its_hex_value()
	{
		var host = Render(new { color = "red" });

		Assert.That(host.ById("slider.track").Text("levelColor"), Is.EqualTo("#ff0000"));
	}

	[Test]
	public void Vertical_orientation_sets_direction_and_puts_the_value_last()
	{
		var host = Render(new
		{
			orientation = "vertical", label = "Vol", showLabel = true, showValue = true, action = Action()
		});

		var slider = host.ById("slider");
		var track = host.ById("slider.track");

		Assert.Multiple(() =>
		{
			Assert.That(track.Text("direction"), Is.EqualTo("vertical"));
			Assert.That(slider.Children.Select(c => c.Id), Is.EqualTo(_verticalChildIds));
			Assert.That(host.FindById("slider.header.value"),
				Is.Null,
				"in vertical orientation the value sits below the track, not beside the label");
		});
	}

	[Test]
	public void The_track_carries_a_range_bar_fallback_with_both_colours_set()
	{
		var host = Render(new { color = "#112233" });
		var fallback = host.ById("slider.track").Fallback;

		Assert.That(fallback, Is.Not.Null);
		Assert.Multiple(() =>
		{
			Assert.That(fallback!.Type, Is.EqualTo(UiComponents.RangeBar));
			Assert.That(fallback.Text("startColor"), Is.EqualTo("#112233"));
			Assert.That(fallback.Text("endColor"), Is.EqualTo("#112233"));
		});
	}

	[Test]
	public void The_range_bar_fallback_uses_the_brand_accent_when_no_colour_is_configured()
	{
		var host = Render(new { });
		var fallback = host.ById("slider.track").Fallback!;

		Assert.Multiple(() =>
		{
			Assert.That(fallback.Text("startColor"), Is.EqualTo("#2196f3"));
			Assert.That(fallback.Text("endColor"), Is.EqualTo("#2196f3"));
		});
	}

	[Test]
	public void A_variable_only_slider_computes_its_level_from_the_readout_like_an_action_bound_one()
	{
		var config = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new { valueVariable = "vol" }));
		var state = new UiState<SliderWidgetReadout>(new SliderWidgetReadout(true, 0, 100, 1, 75));
		var element = SliderWidgetView.Build(config, state, null, _boundEvents);
		var host = UiTestHost.Render(element,
			new UiSurface { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared });

		var track = host.ById("slider.track");

		Assert.Multiple(() =>
		{
			Assert.That(track.Number("level"), Is.EqualTo(0.75).Within(1e-9));
			Assert.That(track.HasProperty("events"),
				Is.True,
				"a variable-only slider is bound, so the unbound-preview level must not apply");
		});
	}

	[TestCase(100, 0, TestName = "MinAboveMax")]
	[TestCase(50, 50, TestName = "MinEqualsMax")]
	public void ComputeLevel_never_divides_by_zero_on_a_degenerate_configured_range(double min, double max)
	{
		var level = SliderWidgetView.ComputeLevel(new SliderWidgetReadout(true, min, max, 0, 75));

		Assert.That(double.IsFinite(level), Is.True);
		Assert.That(level, Is.EqualTo(0));
	}

	[Test]
	public void ComputeStepFraction_is_null_when_the_configured_step_is_zero()
	{
		var fraction = SliderWidgetView.ComputeStepFraction(new SliderWidgetReadout(true, 0, 100, 0, 50));

		Assert.That(fraction, Is.Null);
	}

	[Test]
	public void Relative_interaction_reaches_the_track_and_absolute_or_absent_leaves_the_key_out()
	{
		var relative = Render(new { interaction = "relative", valueVariable = "vol" }, _boundEvents);
		var absolute = Render(new { interaction = "absolute", valueVariable = "vol" }, _boundEvents);
		var absent = Render(new { valueVariable = "vol" }, _boundEvents);

		Assert.Multiple(() =>
		{
			Assert.That(relative.ById("slider.track").Text("interaction"),
				Is.EqualTo(UiComponentSliderInteractions.Relative));
			Assert.That(absolute.ById("slider.track").HasProperty("interaction"), Is.False);
			Assert.That(absent.ById("slider.track").HasProperty("interaction"), Is.False);
		});
	}

	[Test]
	public void Fill_from_center_or_a_value_reaches_the_track_and_its_fallback()
	{
		var center = Render(new { fillOrigin = "center", valueVariable = "vol" }, _boundEvents);
		var value = Render(new { fillOrigin = "value", fillOriginValue = 25, valueVariable = "vol" }, _boundEvents);

		Assert.Multiple(() =>
		{
			Assert.That(center.ById("slider.track").Number("origin"), Is.EqualTo(0.5).Within(1e-9));
			Assert.That(center.ById("slider.track").Fallback!.Number("start"), Is.EqualTo(0.42).Within(1e-9));
			Assert.That(center.ById("slider.track").Fallback!.Number("end"), Is.EqualTo(0.5).Within(1e-9));
			Assert.That(value.ById("slider.track").Number("origin"), Is.EqualTo(0.25).Within(1e-9));
			Assert.That(value.ById("slider.track").Fallback!.Number("start"), Is.EqualTo(0.25).Within(1e-9));
			Assert.That(value.ById("slider.track").Fallback!.Number("end"), Is.EqualTo(0.42).Within(1e-9));
		});
	}

	[Test]
	public void Fill_from_the_start_leaves_the_origin_out_and_the_fallback_starts_at_zero()
	{
		var start = Render(new { fillOrigin = "start", valueVariable = "vol" }, _boundEvents);
		var absent = Render(new { valueVariable = "vol" }, _boundEvents);
		var unknown = Render(new { fillOrigin = "middle", valueVariable = "vol" }, _boundEvents);

		Assert.Multiple(() =>
		{
			foreach (var host in new[] { start, absent, unknown })
			{
				Assert.That(host.ById("slider.track").HasProperty("origin"), Is.False);
				Assert.That(host.ById("slider.track").Fallback!.Number("start"), Is.Zero);
				Assert.That(host.ById("slider.track").Fallback!.Number("end"), Is.EqualTo(0.42).Within(1e-9));
			}
		});
	}

	[TestCase(-40, null, TestName = "BelowTheMinimum")]
	[TestCase(0, null, TestName = "AtTheMinimum")]
	[TestCase(150, 1.0, TestName = "AboveTheMaximum")]
	[TestCase(80, 0.8, TestName = "InsideTheRange")]
	public void A_custom_fill_value_is_clamped_to_the_range(double value, double? expected)
	{
		var config = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new
		{
			fillOrigin = "value", fillOriginValue = value, valueVariable = "vol"
		}));

		var origin = SliderWidgetView.ComputeOrigin(config, new SliderWidgetReadout(true, 0, 100, 1, 42));

		Assert.That(origin, Is.EqualTo(expected).Within(1e-9));
	}

	[Test]
	public void A_fill_origin_gives_no_origin_without_a_value_or_a_range()
	{
		var center = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new
		{
			fillOrigin = "center", valueVariable = "vol"
		}));
		var missing = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new
		{
			fillOrigin = "value", valueVariable = "vol"
		}));
		var degenerate = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new
		{
			fillOrigin = "value", fillOriginValue = 10, valueVariable = "vol"
		}));

		Assert.Multiple(() =>
		{
			Assert.That(SliderWidgetView.ComputeOrigin(missing, new SliderWidgetReadout(true, 0, 100, 1, 42)),
				Is.Null);
			Assert.That(SliderWidgetView.ComputeOrigin(degenerate, new SliderWidgetReadout(true, 50, 50, 1, 50)),
				Is.Null);
			Assert.That(SliderWidgetView.ComputeOrigin(center, new SliderWidgetReadout(true, 50, 50, 1, 50)),
				Is.Null);
			Assert.That(SliderWidgetView.ComputeOrigin(center, SliderWidgetReadout.Empty), Is.Null);
		});
	}

	[Test]
	public void An_unbound_slider_maps_a_custom_fill_value_onto_its_configured_range()
	{
		var config = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new
		{
			fillOrigin = "value", fillOriginValue = 0, min = -100, max = 100
		}));

		var origin = SliderWidgetView.ComputeOrigin(config, SliderWidgetReadout.Empty);

		Assert.That(origin, Is.EqualTo(0.5).Within(1e-9));
	}

	/// <summary>ADR 0081 removed the Slider's action binding, but stored widget data still carries the
	/// block. Parsing has to read the variable binding out of such a document and ignore the leftover
	/// rather than fail on it.</summary>
	[Test]
	public void Parse_reads_the_variable_binding_and_its_range_past_a_leftover_action_block()
	{
		var config = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new
		{
			valueVariable = "vol", min = -60, max = 0, step = 0.5, action = Action()
		}));

		Assert.Multiple(() =>
		{
			Assert.That(config.ValueVariable, Is.EqualTo("vol"));
			Assert.That(config.Min, Is.EqualTo(-60));
			Assert.That(config.Max, Is.EqualTo(0));
			Assert.That(config.Step, Is.EqualTo(0.5));
		});
	}

	[Test]
	public void Min_max_and_step_default_so_a_pre_existing_action_only_widget_still_parses_unchanged()
	{
		// Widget data saved before this feature existed - an action block and no variable key at all.
		var config = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new { action = Action() }));

		Assert.Multiple(() =>
		{
			Assert.That(config.ValueVariable, Is.Null);
			Assert.That(config.Min, Is.EqualTo(0));
			Assert.That(config.Max, Is.EqualTo(100));
			Assert.That(config.Step, Is.EqualTo(1));
		});
	}

	[Test]
	public void The_stored_json_validates_against_the_slider_schema_with_and_without_the_new_keys()
	{
		var provider = new WidgetDataSchemaProvider(new WidgetTypeRegistry(new RecordingMediator()));

		Assert.That(provider.TryGet(WidgetTypeIds.Slider, out var schema), Is.True);

		var withVariable = """
						   {"valueVariable":"vol","min":-60,"max":0,"step":0.5,"action":{"integrationId":"i","actionId":"a"}}
						   """;
		var legacy = """{"action":{"integrationId":"i","actionId":"a"}}""";

		using var withVariableDocument = JsonDocument.Parse(withVariable);
		using var legacyDocument = JsonDocument.Parse(legacy);

		Assert.Multiple(() =>
		{
			Assert.That(WidgetDataSchema.Validate(schema!, withVariableDocument.RootElement), Is.Empty);
			Assert.That(WidgetDataSchema.Validate(schema!, legacyDocument.RootElement),
				Is.Empty,
				"a client that does not know the new keys must still validate the widget it saved");
		});
	}

	[Test]
	public void A_custom_step_is_off_unless_the_widget_stored_it_on()
	{
		Assert.Multiple(() =>
		{
			Assert.That(SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new { step = 5 })).CustomStep,
				Is.False);
			Assert.That(SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new { step = 5, customStep = true }))
					.CustomStep,
				Is.True);
		});
	}

	[TestCase("horizontal")]
	[TestCase("vertical")]
	public void The_icon_is_drawn_in_the_configured_colour_in_either_orientation(string orientation)
	{
		var host = Render(new { orientation, iconColor = "#ef4444" }, icon: _icon);

		Assert.That(host.ById("slider.header.lead.icon").Text("tint"), Is.EqualTo("#ef4444"));
	}

	[TestCase(null)]
	[TestCase("var(--color-accent)")]
	[TestCase("")]
	public void An_icon_without_a_valid_colour_keeps_its_own_colours(string? iconColor)
	{
		var host = Render(new { iconColor }, icon: _icon);

		Assert.That(host.ById("slider.header.lead.icon").HasProperty("tint"), Is.False);
	}

	[Test]
	public void The_icon_colour_is_read_from_the_stored_iconColor_key()
	{
		var config = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new { iconColor = "#ef4444" }));

		Assert.That(config.IconColor, Is.EqualTo("#ef4444"));
	}

	[Test]
	public void Without_a_text_size_the_label_and_value_keep_their_default_size()
	{
		var host = Render(new { label = "Vol", showLabel = true, showValue = true });

		Assert.Multiple(() =>
		{
			Assert.That(Basis(host.ById("slider.header.lead.label"), "size"), Is.EqualTo(0.11).Within(1e-9));
			Assert.That(Basis(host.ById("slider.header.lead.label"), "minSize"), Is.EqualTo(0.075).Within(1e-9));
			Assert.That(Basis(host.ById("slider.header.value"), "size"), Is.EqualTo(0.12).Within(1e-9));
			Assert.That(Basis(host.ById("slider.header.value"), "minSize"), Is.EqualTo(0.08).Within(1e-9));
		});
	}

	[TestCase("horizontal", "slider.header.value")]
	[TestCase("vertical", "slider.value")]
	public void A_text_size_scales_the_label_and_value_together(string orientation, string valueId)
	{
		var host = Render(new { orientation, label = "Vol", showLabel = true, showValue = true, textSize = 24 });

		Assert.Multiple(() =>
		{
			Assert.That(Basis(host.ById("slider.header.lead.label"), "size"), Is.EqualTo(0.22).Within(1e-9));
			Assert.That(Basis(host.ById(valueId), "size"), Is.EqualTo(0.24).Within(1e-9));
			Assert.That(Basis(host.ById(valueId), "minSize"), Is.EqualTo(0.16).Within(1e-9));
		});
	}

	[TestCase("horizontal", "slider.header.value")]
	[TestCase("vertical", "slider.value")]
	public void A_font_face_draws_the_label_and_value_in_it(string orientation, string valueId)
	{
		var styled = Render(new
			{ orientation, label = "Vol", showLabel = true, showValue = true, fontFaceId = "acme-400" });
		var inherited = Render(new { orientation, label = "Vol", showLabel = true, showValue = true });

		Assert.Multiple(() =>
		{
			Assert.That(styled.ById("slider.header.lead.label").Text("fontFace"), Is.EqualTo("acme-400"));
			Assert.That(styled.ById(valueId).Text("fontFace"), Is.EqualTo("acme-400"));
			Assert.That(inherited.ById("slider.header.lead.label").HasProperty("fontFace"), Is.False);
			Assert.That(inherited.ById(valueId).HasProperty("fontFace"), Is.False);
		});
	}

	[TestCase(0, 1)]
	[TestCase(-5, 1)]
	[TestCase(500, 100)]
	public void A_text_size_outside_the_editor_range_is_clamped(double stored, double expected)
	{
		var config = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new { textSize = stored }));

		Assert.That(config.TextSizePercent, Is.EqualTo(expected));
	}

	[Test]
	public void A_text_size_that_is_not_a_number_falls_back_to_the_default()
	{
		var config = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new { textSize = "huge" }));

		Assert.That(config.TextSizePercent, Is.EqualTo(SliderWidgetData.DefaultTextSizePercent));
	}

	private static double Basis(UiTestNode node, string property)
	{
		var value = node.Property(property)!.Value;

		return value.ValueKind == JsonValueKind.Number ? value.GetDouble() : value.GetProperty("basis").GetDouble();
	}

	private static readonly UiResource _icon = new() { ResourceId = "icon-1" };

	private static object Action()
	{
		return new { integrationId = "integration", actionId = "action" };
	}

	private static UiTestHost Render(
		object data,
		IReadOnlyList<UiEventHandler>? events = null,
		UiResource? icon = null)
	{
		var config = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(data));
		var state = new UiState<SliderWidgetReadout>(new SliderWidgetReadout(true, 0, 100, 0, 42));
		var element = SliderWidgetView.Build(config, state, icon, events ?? []);

		return UiTestHost.Render(element,
			new UiSurface { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared });
	}
}
