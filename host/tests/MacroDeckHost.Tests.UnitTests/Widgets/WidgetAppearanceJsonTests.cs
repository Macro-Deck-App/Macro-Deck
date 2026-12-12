using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Domain.Widgets;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Widgets.Clock;
using MacroDeckHost.Widgets.Battery;
using MacroDeckHost.Widgets.Gauges;
using MacroDeckHost.Widgets.HistoryGraph;
using MacroDeckHost.Widgets.MusicPlayer;
using MacroDeckHost.Widgets.Slider;
using MacroDeckHost.Widgets.Timers;
using MacroDeckHost.Widgets.Weather;

namespace MacroDeckHost.Tests.UnitTests.Widgets;

[TestFixture]
public class WidgetAppearanceJsonTests
{
	private static readonly string[] _offThenOn = ["off", "on"];
	private static readonly string[] _offOnly = ["off"];

	[Test]
	public void ToggleButton_WritesTheSelectedState()
	{
		var data = Parse(
			"""{"stateMode":true,"states":[{"id":"off","label":"Off","appearance":{}},{"id":"on","label":"On","appearance":{}}]}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { Label = "Live" },
			["on"]);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.True);
			Assert.That(Appearance(data, "on")!["label"]!.GetValue<string>(), Is.EqualTo("Live"));
			Assert.That(Appearance(data, "off")!["label"], Is.Null);
		});
	}

	[Test]
	public void ToggleButton_RestylingAState_LeavesTheLegacyAliasUntouched()
	{
		// A stray offState alias that happens to coexist with the current array shape (defensive: the
		// state-mode branch only ever touches states[i].appearance, never a legacy alias key).
		var data = Parse(
			"""{"stateMode":true,"states":[{"id":"off","label":"Off","appearance":{}},{"id":"on","label":"On","appearance":{}}],"offState":{"label":"stale"}}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { Label = "fresh" },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(Appearance(data, "off")!["label"]!.GetValue<string>(), Is.EqualTo("fresh"));
			Assert.That(data["offState"]!["label"]!.GetValue<string>(), Is.EqualTo("stale"));
		});
	}

	[Test]
	public void MomentaryButton_WritesTheFlatFields()
	{
		var data = Parse("""{"mode":"momentary"}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { Label = "Go", BackgroundColor = "#123456" },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(data["label"]!.GetValue<string>(), Is.EqualTo("Go"));
			Assert.That(data["backgroundColor"]!.GetValue<string>(), Is.EqualTo("#123456"));
			Assert.That(data["states"], Is.Null);
		});
	}

	[Test]
	public void MomentaryButton_WritesTheIconAndFramingFlat_WithoutCreatingStates()
	{
		var data = Parse("""{"mode":"momentary"}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { IconId = "icon-1", IconZoom = 250 },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.True);
			Assert.That(data["icon"]!["type"]!.GetValue<string>(), Is.EqualTo("icon-pack"));
			Assert.That(data["icon"]!["reference"]!.GetValue<string>(), Is.EqualTo("icon-1"));
			Assert.That(data.ContainsKey("iconId"), Is.False, "writing always emits icon and removes iconId");
			Assert.That(data["iconDisplay"]!["zoom"]!.GetValue<double>(), Is.EqualTo(250));
			Assert.That(data["states"], Is.Null);
		});
	}

	[Test]
	public void MomentaryButton_RestylingTheIcon_HoistsAnyLegacyIconOffTheOffState()
	{
		// A leftover array-shaped states entry (e.g. left behind by disabling State Mode) still carries
		// an icon on its appearance; restyling a momentary button's icon hoists it out.
		var data = Parse("""{"states":[{"id":"off","label":"Off","appearance":{"iconId":"icon-old"}}]}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { IconId = "icon-new" },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(data["icon"]!["reference"]!.GetValue<string>(), Is.EqualTo("icon-new"));
			Assert.That(Appearance(data, "off")!.ContainsKey("iconId"), Is.False);
			Assert.That(Appearance(data, "off")!.ContainsKey("icon"), Is.False);
		});
	}

	[Test]
	public void ToggleButton_WritesTheIconFramingOntoTheSelectedState()
	{
		var data = Parse(
			"""{"stateMode":true,"states":[{"id":"off","label":"Off","appearance":{}},{"id":"on","label":"On","appearance":{}}]}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { IconFit = "cover", IconZoom = 250, IconOpacity = 40 },
			["on"]);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.True);
			Assert.That(Appearance(data, "on")!["iconDisplay"]!["fit"]!.GetValue<string>(), Is.EqualTo("cover"));
			Assert.That(Appearance(data, "on")!["iconDisplay"]!["zoom"]!.GetValue<double>(), Is.EqualTo(250));
			Assert.That(Appearance(data, "on")!["iconDisplay"]!["opacity"]!.GetValue<double>(), Is.EqualTo(40));
			Assert.That(Appearance(data, "off")!["iconDisplay"], Is.Null);
			Assert.That(data["onState"], Is.Null);
		});
	}

	[Test]
	public void IconFraming_LeavesTheFieldsThePatchDoesNotCarry()
	{
		var data = Parse(
			"""{"stateMode":true,"states":[{"id":"off","label":"Off","appearance":{"iconDisplay":{"fit":"cover","zoom":200}}},{"id":"on","label":"On","appearance":{}}]}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { IconOpacity = 50 },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(Appearance(data, "off")!["iconDisplay"]!["fit"]!.GetValue<string>(), Is.EqualTo("cover"));
			Assert.That(Appearance(data, "off")!["iconDisplay"]!["zoom"]!.GetValue<double>(), Is.EqualTo(200));
			Assert.That(Appearance(data, "off")!["iconDisplay"]!["opacity"]!.GetValue<double>(), Is.EqualTo(50));
		});
	}

	[Test]
	public void IconFraming_IsDroppedForATypeThatDoesNotRenderIt()
	{
		var data = Parse("""{"iconId":"icon-1"}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.Slider,
			new WidgetAppearancePatch { IconFit = "cover" },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.False);
			Assert.That(data["iconDisplay"], Is.Null);
		});
	}

	[Test]
	public void ClearingTheIconFraming_RemovesTheWholeObject()
	{
		var toggle = Parse(
			"""{"stateMode":true,"states":[{"id":"off","label":"Off","appearance":{}},{"id":"on","label":"On","appearance":{"iconDisplay":{"fit":"cover"}}}]}""");
		var momentary = Parse("""{"states":[{"id":"off","label":"Off","appearance":{"iconDisplay":{"zoom":300}}}]}""");

		var toggleCleared = WidgetAppearanceJson.ClearProperty(toggle,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.IconDisplay,
			"on");
		var momentaryCleared = WidgetAppearanceJson.ClearProperty(momentary,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.IconDisplay,
			"off");

		Assert.Multiple(() =>
		{
			Assert.That(toggleCleared, Is.True);
			Assert.That(Appearance(toggle, "on")!["iconDisplay"], Is.Null);
			Assert.That(momentaryCleared, Is.True);
			Assert.That(Appearance(momentary, "off")!["iconDisplay"], Is.Null);
		});
	}

	[Test]
	public void MomentaryButton_ClearingIconOrIconDisplay_RemovesTheRootKey()
	{
		var forIcon = Parse("""{"mode":"momentary","iconId":"i","iconDisplay":{"zoom":300}}""");
		var forDisplay = Parse("""{"mode":"momentary","iconId":"i","iconDisplay":{"zoom":300}}""");

		var iconCleared = WidgetAppearanceJson.ClearProperty(forIcon,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.Icon,
			"off");
		var displayCleared = WidgetAppearanceJson.ClearProperty(forDisplay,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.IconDisplay,
			"off");

		Assert.Multiple(() =>
		{
			Assert.That(iconCleared, Is.True);
			Assert.That(forIcon["iconId"], Is.Null);
			Assert.That(displayCleared, Is.True);
			Assert.That(forDisplay["iconDisplay"], Is.Null);
		});
	}

	[Test]
	public void MomentaryButton_ClearingIcon_AlsoRemovesTheLegacyOffStateCopy()
	{
		var data = Parse("""{"states":[{"id":"off","label":"Off","appearance":{"iconId":"i"}}]}""");

		var cleared = WidgetAppearanceJson.ClearProperty(data,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.Icon,
			"off");

		Assert.Multiple(() =>
		{
			Assert.That(cleared, Is.True);
			Assert.That(data["iconId"], Is.Null);
			Assert.That(Appearance(data, "off")!.ContainsKey("iconId"), Is.False);
		});
	}

	[Test]
	public void MomentaryButton_WritesTheIconColorFlat()
	{
		var data = Parse("""{"mode":"momentary","icon":{"type":"icon-pack","reference":"i"}}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { IconColor = "#ef4444" },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.True);
			Assert.That(data["iconColor"]!.GetValue<string>(), Is.EqualTo("#ef4444"));
			Assert.That(data["states"], Is.Null);
		});
	}

	[Test]
	public void ToggleButton_WritesTheIconColorOntoTheSelectedStateOnly()
	{
		var data = Parse(
			"""{"stateMode":true,"iconColor":"#00ff00","states":[{"id":"off","label":"Off","appearance":{}},{"id":"on","label":"On","appearance":{}}]}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { IconColor = "#ef4444" },
			["on"]);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.True);
			Assert.That(Appearance(data, "on")!["iconColor"]!.GetValue<string>(), Is.EqualTo("#ef4444"));
			Assert.That(Appearance(data, "off")!["iconColor"], Is.Null);
			Assert.That(data["iconColor"]!.GetValue<string>(), Is.EqualTo("#00ff00"));
		});
	}

	[Test]
	public void MomentaryButton_ColoringTheIcon_HoistsTheLegacyIconWithIt()
	{
		var data = Parse("""{"states":[{"id":"off","label":"Off","appearance":{"iconId":"icon-old"}}]}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { IconColor = "#ef4444" },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(data["icon"]!["reference"]!.GetValue<string>(), Is.EqualTo("icon-old"));
			Assert.That(data["iconColor"]!.GetValue<string>(), Is.EqualTo("#ef4444"));
			Assert.That(Appearance(data, "off")!.ContainsKey("iconId"), Is.False);
		});
	}

	[Test]
	public void IconColor_IsDroppedForATypeThatDoesNotRenderIt()
	{
		var data = Parse("""{"iconId":"icon-1"}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.Slider,
			new WidgetAppearancePatch { IconColor = "#ef4444" },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.False);
			Assert.That(data["iconColor"], Is.Null);
		});
	}

	[Test]
	public void EmptyIconColor_ClearsIt()
	{
		var data = Parse("""{"mode":"momentary","iconId":"i","iconColor":"#ef4444"}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { IconColor = string.Empty },
			["off"]);

		Assert.That(data["iconColor"], Is.Null);
	}

	[Test]
	public void ClearingTheIconColor_RemovesItFromTheStateOrTheRootAndTheLegacyCopy()
	{
		var toggle = Parse(
			"""{"stateMode":true,"states":[{"id":"off","label":"Off","appearance":{"iconColor":"#111111"}},{"id":"on","label":"On","appearance":{"iconColor":"#222222"}}]}""");
		var momentary = Parse(
			"""{"iconColor":"#333333","states":[{"id":"off","label":"Off","appearance":{"iconColor":"#444444"}}]}""");

		var toggleCleared = WidgetAppearanceJson.ClearProperty(toggle,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.IconColor,
			"on");
		var momentaryCleared = WidgetAppearanceJson.ClearProperty(momentary,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.IconColor,
			"off");

		Assert.Multiple(() =>
		{
			Assert.That(toggleCleared, Is.True);
			Assert.That(Appearance(toggle, "on")!.ContainsKey("iconColor"), Is.False);
			Assert.That(Appearance(toggle, "off")!["iconColor"]!.GetValue<string>(), Is.EqualTo("#111111"));
			Assert.That(momentaryCleared, Is.True);
			Assert.That(momentary.ContainsKey("iconColor"), Is.False);
			Assert.That(Appearance(momentary, "off")!.ContainsKey("iconColor"), Is.False);
		});
	}

	[TestCase(WidgetTypeIds.ActionButton)]
	[TestCase(WidgetTypeIds.Slider)]
	public void PinningAnAppearance_WritesItOnTheIconAndKeepsTheIcon(string type)
	{
		var data = Parse("""{"mode":"momentary","icon":{"type":"icon-pack","reference":"i"}}""");

		var changed = WidgetAppearanceJson.Apply(data,
			type,
			new WidgetAppearancePatch { IconAppearance = "colorScheme=dark;motion=static" },
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.True);
			Assert.That(data["icon"]!["type"]!.GetValue<string>(), Is.EqualTo("icon-pack"));
			Assert.That(data["icon"]!["reference"]!.GetValue<string>(), Is.EqualTo("i"));
			Assert.That(data["icon"]!["appearance"]!.GetValue<string>(), Is.EqualTo("colorScheme=dark;motion=static"));
		});
	}

	[Test]
	public void ToggleButton_PinsTheIconOfTheSelectedStateOnly()
	{
		var data = Parse(
			"""{"stateMode":true,"states":[{"id":"off","label":"Off","appearance":{"icon":{"type":"icon-pack","reference":"a"}}},{"id":"on","label":"On","appearance":{"icon":{"type":"icon-pack","reference":"b"}}}]}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { IconAppearance = "default" },
			["on"]);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.True);
			Assert.That(Appearance(data, "on")!["icon"]!["appearance"]!.GetValue<string>(), Is.EqualTo("default"));
			Assert.That(Appearance(data, "off")!["icon"]!["appearance"], Is.Null);
		});
	}

	[Test]
	public void MomentaryButton_PinningALegacyIcon_HoistsItAndStoresTheTypedShape()
	{
		var data = Parse("""{"states":[{"id":"off","label":"Off","appearance":{"iconId":"icon-old"}}]}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { IconAppearance = "colorScheme=dark" },
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(data["icon"]!["reference"]!.GetValue<string>(), Is.EqualTo("icon-old"));
			Assert.That(data["icon"]!["appearance"]!.GetValue<string>(), Is.EqualTo("colorScheme=dark"));
			Assert.That(data.ContainsKey("iconId"), Is.False);
			Assert.That(Appearance(data, "off")!.ContainsKey("iconId"), Is.False);
		});
	}

	[TestCase(WidgetTypeIds.ActionButton, """{"mode":"momentary","label":"Mic"}""")]
	[TestCase(WidgetTypeIds.Clock, """{"icon":{"type":"icon-pack","reference":"i"}}""")]
	public void PinningAnAppearance_WithoutAnIconToPin_ChangesNothing(string type, string json)
	{
		var data = Parse(json);
		var before = data.ToJsonString();

		var changed = WidgetAppearanceJson.Apply(data,
			type,
			new WidgetAppearancePatch { IconAppearance = "colorScheme=dark" },
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.False);
			Assert.That(data.ToJsonString(), Is.EqualTo(before));
		});
	}

	[Test]
	public void ClearingOrEmptyingTheIconAppearance_ReturnsToAutomaticAndKeepsTheIcon()
	{
		const string pinned
			= """{"mode":"momentary","icon":{"type":"icon-pack","reference":"i","appearance":"motion=static"}}""";
		var cleared = Parse(pinned);
		var emptied = Parse(pinned);

		var clearChanged = WidgetAppearanceJson.ClearProperty(cleared,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.IconAppearance,
			"off");
		WidgetAppearanceJson.Apply(emptied,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { IconAppearance = string.Empty },
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(clearChanged, Is.True);
			Assert.That(cleared["icon"]!.AsObject().ContainsKey("appearance"), Is.False);
			Assert.That(cleared["icon"]!["reference"]!.GetValue<string>(), Is.EqualTo("i"));
			Assert.That(emptied["icon"]!.AsObject().ContainsKey("appearance"), Is.False);
			Assert.That(emptied["icon"]!["reference"]!.GetValue<string>(), Is.EqualTo("i"));
		});
	}

	[Test]
	public void NoMode_DefaultsToMomentaryBehaviour()
	{
		var data = Parse("{}");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { Label = "Go", IconId = "i" },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.True);
			Assert.That(data["states"], Is.Null);
			Assert.That(data["label"]!.GetValue<string>(), Is.EqualTo("Go"));
			Assert.That(data["icon"]!["reference"]!.GetValue<string>(), Is.EqualTo("i"));
		});
	}

	[Test]
	public void Border_IsWrittenAsANestedObject()
	{
		var data = Parse("""{"mode":"momentary"}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.Clock,
			new WidgetAppearancePatch { BorderStyle = "blink", BorderColor = "#ff0000" },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(data["border"]!["style"]!.GetValue<string>(), Is.EqualTo("blink"));
			Assert.That(data["border"]!["color"]!.GetValue<string>(), Is.EqualTo("#ff0000"));
		});
	}

	[Test]
	public void PropertyTheTypeDoesNotRender_IsDropped()
	{
		var data = Parse("{}");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.Clock,
			new WidgetAppearancePatch { Label = "nope" },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.False);
			Assert.That(data["label"], Is.Null);
		});
	}

	[TestCase(WidgetTypeIds.Clock, "#123456")]
	[TestCase(WidgetTypeIds.Weather, "#123456")]
	[TestCase(WidgetTypeIds.HistoryGraph, "#123456")]
	[TestCase(WidgetTypeIds.MusicPlayer, "#123456")]
	[TestCase(WidgetTypeIds.Clock, "transparent")]
	[TestCase(WidgetTypeIds.Weather, "transparent")]
	[TestCase(WidgetTypeIds.HistoryGraph, "transparent")]
	[TestCase(WidgetTypeIds.MusicPlayer, "transparent")]
	[TestCase(WidgetTypeIds.Countdown, "#123456")]
	[TestCase(WidgetTypeIds.Stopwatch, "transparent")]
	[TestCase(WidgetTypeIds.Gauges, "#123456")]
	[TestCase(WidgetTypeIds.Gauges, "transparent")]
	[TestCase(WidgetTypeIds.Battery, "#123456")]
	[TestCase(WidgetTypeIds.Battery, "transparent")]
	public void BackgroundColor_IsStoredWhereTheWidgetPaintsItFrom(string type, string color)
	{
		var data = Parse("""{"border":{"style":"static"}}""");

		var changed = WidgetAppearanceJson.Apply(data,
			type,
			new WidgetAppearancePatch { BackgroundColor = color },
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(WidgetAppearanceJson.SupportedProperties(type),
				Does.Contain(WidgetAppearanceProperty.BackgroundColor));
			Assert.That(changed, Is.True);
			Assert.That(PaintedBackground(type, data), Is.EqualTo(color));
			Assert.That(data["border"]!["style"]!.GetValue<string>(), Is.EqualTo("static"));
		});
	}

	[TestCase(WidgetTypeIds.Clock)]
	[TestCase(WidgetTypeIds.Weather)]
	[TestCase(WidgetTypeIds.HistoryGraph)]
	[TestCase(WidgetTypeIds.MusicPlayer)]
	[TestCase(WidgetTypeIds.Countdown)]
	[TestCase(WidgetTypeIds.Stopwatch)]
	[TestCase(WidgetTypeIds.Gauges)]
	[TestCase(WidgetTypeIds.Battery)]
	public void ResettingTheBackgroundColor_ReturnsTheWidgetToItsDefault(string type)
	{
		var data = Parse("""{"backgroundColor":"transparent","border":{"style":"static"}}""");

		var cleared = WidgetAppearanceJson.ClearProperty(data, type, WidgetAppearanceProperty.BackgroundColor, "off");

		Assert.Multiple(() =>
		{
			Assert.That(cleared, Is.True);
			Assert.That(data["backgroundColor"], Is.Null);
			Assert.That(PaintedBackground(type, data), Is.Null);
			Assert.That(data["border"], Is.Not.Null);
		});
	}

	[Test]
	public void HistoryGraph_TakesItsLabelAsTheCardTitle()
	{
		var data = Parse("{}");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.HistoryGraph,
			new WidgetAppearancePatch { Label = "CPU" },
			["off"]);

		Assert.That(data["title"]!.GetValue<string>(), Is.EqualTo("CPU"));
	}

	[Test]
	public void AccentColor_LandsWhereEachWidgetReadsItsColourFrom()
	{
		var slider = Parse("{}");
		var graph = Parse("{}");
		var patch = new WidgetAppearancePatch { AccentColor = "#ef4444" };

		var sliderChanged = WidgetAppearanceJson.Apply(slider, WidgetTypeIds.Slider, patch, _offOnly);
		var graphChanged = WidgetAppearanceJson.Apply(graph, WidgetTypeIds.HistoryGraph, patch, _offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(sliderChanged, Is.True);
			Assert.That(graphChanged, Is.True);
			Assert.That(SliderWidgetData.Parse(Element(slider)).Color, Is.EqualTo("#ef4444"));
			Assert.That(HistoryGraphWidgetData.Parse(Element(graph)).AccentColor, Is.EqualTo("#ef4444"));
		});
	}

	[Test]
	public void AccentColor_IsDroppedByAnActionButton()
	{
		var data = Parse("""{"mode":"momentary"}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { AccentColor = "#ef4444" },
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.False);
			Assert.That(data.ToJsonString(), Does.Not.Contain("#ef4444"));
		});
	}

	[Test]
	public void ClearingTheAccentColor_ReturnsEachWidgetToTheThemeAccentAndKeepsTheRest()
	{
		var slider = Parse("""{"color":"#ef4444","backgroundColor":"#111111"}""");
		var graph = Parse("""{"accentColor":"#ef4444","title":"CPU"}""");

		var sliderCleared = WidgetAppearanceJson.ClearProperty(slider,
			WidgetTypeIds.Slider,
			WidgetAppearanceProperty.AccentColor,
			"off");
		var graphCleared = WidgetAppearanceJson.ClearProperty(graph,
			WidgetTypeIds.HistoryGraph,
			WidgetAppearanceProperty.AccentColor,
			"off");

		Assert.Multiple(() =>
		{
			Assert.That(sliderCleared, Is.True);
			Assert.That(graphCleared, Is.True);
			Assert.That(SliderWidgetData.Parse(Element(slider)).Color, Is.Null);
			Assert.That(slider["backgroundColor"]!.GetValue<string>(), Is.EqualTo("#111111"));
			Assert.That(HistoryGraphWidgetData.Parse(Element(graph)).AccentColor, Is.Null);
			Assert.That(graph["title"]!.GetValue<string>(), Is.EqualTo("CPU"));
		});
	}

	[Test]
	public void EmptyString_ClearsTheProperty()
	{
		var data = Parse("""{"mode":"momentary","label":"old"}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { Label = string.Empty },
			["off"]);

		Assert.That(data["label"], Is.Null);
	}

	[Test]
	public void Font_StoresTheFaceId()
	{
		var data = Parse("""{"mode":"momentary"}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { FontFaceId = "roboto-700-5-upright" },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.True);
			Assert.That(data["fontFaceId"]!.GetValue<string>(), Is.EqualTo("roboto-700-5-upright"));
		});
	}

	[Test]
	public void Font_EveryFontFieldNull_LeavesTheStoredFontUntouched()
	{
		var data = Parse("""{"mode":"momentary","fontFaceId":"existing-400-5-upright","fontSize":20}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { Label = "Go" },
			["off"]);

		Assert.Multiple(() =>
		{
			Assert.That(data["fontFaceId"]!.GetValue<string>(), Is.EqualTo("existing-400-5-upright"));
			Assert.That(data["fontSize"]!.GetValue<double>(), Is.EqualTo(20));
		});
	}

	[Test]
	public void WritingTheValueItAlreadyHas_ReportsNoChange()
	{
		var data = Parse("""{"mode":"momentary","label":"same"}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { Label = "same" },
			["off"]);

		Assert.That(changed, Is.False);
	}

	// Exercises the pre-existing selector-based resolver, not yet migrated to state ids.
#pragma warning disable CS0618
	[TestCase(true, WidgetStateSelector.Current, "on")]
	[TestCase(false, WidgetStateSelector.Current, "off")]
	[TestCase(false, WidgetStateSelector.On, "on")]
	[TestCase(true, WidgetStateSelector.Off, "off")]
	public void ToggleButton_ResolvesTheSelectorAgainstTheShownState(
		bool toggled,
		WidgetStateSelector selector,
		string expected)
	{
		var data = Parse($$"""{"mode":"toggle","isToggled":{{(toggled ? "true" : "false")}}}""");

		Assert.That(WidgetAppearanceJson.ResolveStates(data, WidgetTypeIds.ActionButton, ToStateIds(selector)),
			Is.EqualTo(new[] { expected }));
	}

	[Test]
	public void ToggleButton_Both_ResolvesToTheTwoStates()
	{
		var data = Parse("""{"mode":"toggle"}""");

		Assert.That(
			WidgetAppearanceJson.ResolveStates(data, WidgetTypeIds.ActionButton, ToStateIds(WidgetStateSelector.Both)),
			Is.EqualTo(_offThenOn));
	}

	[TestCase(WidgetStateSelector.On)]
	[TestCase(WidgetStateSelector.Both)]
	[TestCase(WidgetStateSelector.Current)]
	public void SingleStateWidget_CollapsesEverySelector(WidgetStateSelector selector)
	{
		var data = Parse("{}");

		Assert.Multiple(() =>
		{
			Assert.That(WidgetAppearanceJson.ResolveStates(data, WidgetTypeIds.Slider, ToStateIds(selector)),
				Is.EqualTo(_offOnly));
			Assert.That(WidgetAppearanceJson.ResolveStates(data, WidgetTypeIds.ActionButton, ToStateIds(selector)),
				Is.EqualTo(_offOnly));
		});
	}

	private static IReadOnlyCollection<string> ToStateIds(WidgetStateSelector selector)
	{
		return selector switch
		{
			WidgetStateSelector.On => ["on"],
			WidgetStateSelector.Off => ["off"],
			WidgetStateSelector.Both => [WidgetStates.All],
			_ => [WidgetStates.Current]
		};
	}
#pragma warning restore CS0618

	[Test]
	public void A_patch_without_a_label_number_changes_the_primary_label_and_leaves_the_extra_labels()
	{
		var data = Parse("""{"label":"Main","extraLabels":[{"id":"a","label":"Second"}]}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { Label = "Changed", LabelColor = "#ff0000" },
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(data["label"]!.GetValue<string>(), Is.EqualTo("Changed"));
			Assert.That(data["labelColor"]!.GetValue<string>(), Is.EqualTo("#ff0000"));
			Assert.That(ExtraLabel(data, 0)["label"]!.GetValue<string>(), Is.EqualTo("Second"));
			Assert.That(ExtraLabel(data, 0)["labelColor"], Is.Null);
		});
	}

	[Test]
	public void A_numbered_patch_changes_that_label_and_leaves_the_primary_label()
	{
		var data = Parse("""{"label":"Main","extraLabels":[{"id":"a","label":"Second"}]}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch
			{
				LabelNumber = 2,
				Label = "Changed",
				FontSize = 22,
				LabelPosition = "top",
				BackgroundColor = "#101010"
			},
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.True);
			Assert.That(data["label"]!.GetValue<string>(), Is.EqualTo("Main"));
			Assert.That(data["fontSize"], Is.Null);
			Assert.That(ExtraLabel(data, 0)["id"]!.GetValue<string>(), Is.EqualTo("a"));
			Assert.That(ExtraLabel(data, 0)["label"]!.GetValue<string>(), Is.EqualTo("Changed"));
			Assert.That(ExtraLabel(data, 0)["fontSize"]!.GetValue<double>(), Is.EqualTo(22));
			Assert.That(ExtraLabel(data, 0)["labelPosition"]!.GetValue<string>(), Is.EqualTo("top"));
			Assert.That(ExtraLabel(data, 0)["backgroundColor"], Is.Null);
			Assert.That(data["backgroundColor"]!.GetValue<string>(), Is.EqualTo("#101010"));
		});
	}

	[Test]
	public void A_numbered_patch_creates_the_label_and_every_label_before_it()
	{
		var data = Parse("""{"label":"Main"}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { LabelNumber = 3, Label = "Third" },
			_offOnly);

		var labels = data["extraLabels"]!.AsArray();

		Assert.Multiple(() =>
		{
			Assert.That(labels, Has.Count.EqualTo(2));
			Assert.That(labels[0]!["label"], Is.Null);
			Assert.That(labels[1]!["label"]!.GetValue<string>(), Is.EqualTo("Third"));
			Assert.That(labels.Select(label => label!["id"]!.GetValue<string>()), Is.Unique);
		});
	}

	[Test]
	public void A_numbered_patch_on_a_state_button_changes_that_states_own_label()
	{
		var data = Parse(
			"""{"stateMode":true,"states":[{"id":"off","label":"Off","appearance":{}},{"id":"on","label":"On","appearance":{}}]}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { LabelNumber = 2, Label = "Live" },
			["on"]);

		Assert.Multiple(() =>
		{
			Assert.That(ExtraLabel(Appearance(data, "on")!, 0)["label"]!.GetValue<string>(), Is.EqualTo("Live"));
			Assert.That(Appearance(data, "off")!["extraLabels"], Is.Null);
			Assert.That(data["extraLabels"], Is.Null);
		});
	}

	[Test]
	public void Clearing_a_numbered_label_resets_that_label_only()
	{
		var data = Parse(
			"""{"label":"Main","labelColor":"#111111","extraLabels":[{"id":"a","label":"Second","labelColor":"#222222","fontSize":30}]}""");

		var cleared = WidgetAppearanceJson.ClearProperty(data,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.LabelColor,
			"off",
			null,
			2);
		var missing = WidgetAppearanceJson.ClearProperty(data,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.Font,
			"off",
			null,
			4);

		Assert.Multiple(() =>
		{
			Assert.That(cleared, Is.True);
			Assert.That(missing, Is.False);
			Assert.That(data["labelColor"]!.GetValue<string>(), Is.EqualTo("#111111"));
			Assert.That(ExtraLabel(data, 0)["labelColor"], Is.Null);
			Assert.That(ExtraLabel(data, 0)["fontSize"]!.GetValue<double>(), Is.EqualTo(30));
		});
	}

	[Test]
	public void A_patched_alignment_is_a_preset_and_replaces_the_free_position_on_its_axis_only()
	{
		var data = Parse(
			"""{"label":"Main","labelX":20,"labelY":70,"extraLabels":[{"id":"a","label":"Second","labelX":33}]}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { TextAlign = "right" },
			_offOnly);
		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { LabelNumber = 2, TextAlign = "left" },
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(data["textAlign"]!.GetValue<string>(), Is.EqualTo("right"));
			Assert.That(data["labelX"], Is.Null);
			Assert.That(data["labelY"]!.GetValue<double>(), Is.EqualTo(70));
			Assert.That(ExtraLabel(data, 0)["textAlign"]!.GetValue<string>(), Is.EqualTo("left"));
			Assert.That(ExtraLabel(data, 0)["labelX"], Is.Null);
		});
	}

	[Test]
	public void Clearing_the_font_of_another_widget_type_leaves_its_own_keys_of_the_same_name_alone()
	{
		var provider = Parse("""{"label":"Gauge","fontSize":20,"textAlign":"left","labelX":3,"labelY":4}""");
		var slider = Parse("""{"label":"Volume","labelX":3,"labelY":4}""");

		var cleared = WidgetAppearanceJson.ClearProperty(provider,
			"acme.gauge",
			WidgetAppearanceProperty.Font,
			"off",
			[WidgetAppearanceProperty.Font]);
		WidgetAppearanceJson.ClearProperty(slider, WidgetTypeIds.Slider, WidgetAppearanceProperty.Font, "off");

		Assert.Multiple(() =>
		{
			Assert.That(cleared, Is.True);
			Assert.That(provider["fontSize"], Is.Null);
			Assert.That(provider["textAlign"], Is.Null);
			Assert.That(provider["labelX"]!.GetValue<double>(), Is.EqualTo(3));
			Assert.That(provider["labelY"]!.GetValue<double>(), Is.EqualTo(4));
			Assert.That(slider["labelX"]!.GetValue<double>(), Is.EqualTo(3));
			Assert.That(slider["labelY"]!.GetValue<double>(), Is.EqualTo(4));
		});
	}

	[Test]
	public void MomentaryButton_WritesTheSecondIconFlat_WithoutTouchingTheFirst()
	{
		var data = Parse("""{"icon":{"type":"icon-pack","reference":"first"},"iconDisplay":{"zoom":200}}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch
			{
				SecondaryIconId = "badge",
				SecondaryIconZoom = 50,
				SecondaryIconOffsetX = 30,
				SecondaryIconColor = "#ff0000",
				SecondaryIconPlacement = "Behind"
			},
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.True);
			Assert.That(data["secondaryIcon"]!["reference"]!.GetValue<string>(), Is.EqualTo("badge"));
			Assert.That(data["secondaryIconDisplay"]!["zoom"]!.GetValue<double>(), Is.EqualTo(50));
			Assert.That(data["secondaryIconDisplay"]!["offsetX"]!.GetValue<double>(), Is.EqualTo(30));
			Assert.That(data["secondaryIconColor"]!.GetValue<string>(), Is.EqualTo("#ff0000"));
			Assert.That(data["secondaryIconPlacement"]!.GetValue<string>(), Is.EqualTo("behind"));
			Assert.That(data["icon"]!["reference"]!.GetValue<string>(), Is.EqualTo("first"));
			Assert.That(data["iconDisplay"]!["zoom"]!.GetValue<double>(), Is.EqualTo(200));
			Assert.That(data["states"], Is.Null);
		});
	}

	[Test]
	public void ToggleButton_WritesTheSecondIconOntoTheSelectedStateOnly()
	{
		var data = Parse(
			"""{"stateMode":true,"states":[{"id":"off","label":"Off","appearance":{}},{"id":"on","label":"On","appearance":{}}]}""");

		WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { SecondaryIconId = "badge", SecondaryIconPlacement = "sideways" },
			["on"]);

		Assert.Multiple(() =>
		{
			Assert.That(Appearance(data, "on")!["secondaryIcon"]!["reference"]!.GetValue<string>(),
				Is.EqualTo("badge"));
			Assert.That(Appearance(data, "on")!["secondaryIconPlacement"]!.GetValue<string>(),
				Is.EqualTo("front"),
				"a placement the host does not know is stored as the default");
			Assert.That(Appearance(data, "off")!["secondaryIcon"], Is.Null);
			Assert.That(data["secondaryIcon"], Is.Null);
		});
	}

	[Test]
	public void TheSecondIcon_IsDroppedForATypeThatDoesNotRenderIt()
	{
		var data = Parse("""{"iconId":"icon-1"}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.Slider,
			new WidgetAppearancePatch { SecondaryIconId = "badge", SecondaryIconColor = "#ff0000" },
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.False);
			Assert.That(data["secondaryIcon"], Is.Null);
			Assert.That(data["secondaryIconColor"], Is.Null);
		});
	}

	[Test]
	public void ClearingTheSecondIconProperties_RemovesOnlyWhatEachOneOwns()
	{
		var data = Parse("""
						 {"icon":{"type":"icon-pack","reference":"first"},"iconColor":"#00ff00",
						 "secondaryIcon":{"type":"icon-pack","reference":"badge"},"secondaryIconColor":"#ff0000",
						 "secondaryIconPlacement":"behind","secondaryIconDisplay":{"zoom":50}}
						 """);

		var displayCleared = WidgetAppearanceJson.ClearProperty(data,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.SecondaryIconDisplay,
			"off");

		Assert.Multiple(() =>
		{
			Assert.That(displayCleared, Is.True);
			Assert.That(data["secondaryIconDisplay"], Is.Null);
			Assert.That(data["secondaryIconPlacement"], Is.Null, "the layer returns to its default with the framing");
			Assert.That(data["secondaryIcon"], Is.Not.Null);
		});

		WidgetAppearanceJson.ClearProperty(data,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.SecondaryIconColor,
			"off");
		WidgetAppearanceJson.ClearProperty(data,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.SecondaryIcon,
			"off");

		Assert.Multiple(() =>
		{
			Assert.That(data["secondaryIconColor"], Is.Null);
			Assert.That(data["secondaryIcon"], Is.Null);
			Assert.That(data["icon"], Is.Not.Null);
			Assert.That(data["iconColor"]!.GetValue<string>(), Is.EqualTo("#00ff00"));
		});
	}

	[Test]
	public void The_second_icon_keeps_its_own_appearance_pin()
	{
		var data = Parse("""
						 {"icon":{"type":"icon-pack","reference":"first","appearance":"variant=outlined"},
						 "secondaryIcon":{"type":"icon-pack","reference":"badge"}}
						 """);

		var pinned = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { SecondaryIconAppearance = "colorScheme=dark" },
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(pinned, Is.True);
			Assert.That(data["secondaryIcon"]!["reference"]!.GetValue<string>(), Is.EqualTo("badge"));
			Assert.That(data["secondaryIcon"]!["appearance"]!.GetValue<string>(), Is.EqualTo("colorScheme=dark"));
			Assert.That(data["icon"]!["appearance"]!.GetValue<string>(), Is.EqualTo("variant=outlined"));
		});

		var cleared = WidgetAppearanceJson.ClearProperty(data,
			WidgetTypeIds.ActionButton,
			WidgetAppearanceProperty.SecondaryIconAppearance,
			"off");

		Assert.Multiple(() =>
		{
			Assert.That(cleared, Is.True);
			Assert.That(data["secondaryIcon"]!["appearance"], Is.Null);
			Assert.That(data["secondaryIcon"]!["reference"]!.GetValue<string>(), Is.EqualTo("badge"));
			Assert.That(data["icon"]!["appearance"]!.GetValue<string>(), Is.EqualTo("variant=outlined"));
		});
	}

	[Test]
	public void Pinning_the_appearance_of_a_missing_second_icon_changes_nothing()
	{
		var data = Parse("""{"icon":{"type":"icon-pack","reference":"first"}}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { SecondaryIconAppearance = "colorScheme=dark" },
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.False);
			Assert.That(data["secondaryIcon"], Is.Null);
		});
	}

	[Test]
	public void EmptySecondIconId_RemovesTheSecondIcon()
	{
		var data = Parse("""{"secondaryIcon":{"type":"icon-pack","reference":"badge"}}""");

		var changed = WidgetAppearanceJson.Apply(data,
			WidgetTypeIds.ActionButton,
			new WidgetAppearancePatch { SecondaryIconId = string.Empty },
			_offOnly);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.True);
			Assert.That(data.ContainsKey("secondaryIcon"), Is.False);
		});
	}

	private static JsonObject ExtraLabel(JsonObject target, int index)
	{
		return target["extraLabels"]!.AsArray()[index]!.AsObject();
	}

	private static JsonObject Parse(string json)
	{
		return WidgetAppearanceJson.ParseDataBag(json);
	}

	private static JsonElement Element(JsonObject data)
	{
		return JsonSerializer.SerializeToElement(data);
	}

	/// <summary>Looks up a state's appearance object by id in the current array shape.</summary>
	private static JsonObject? Appearance(JsonObject data, string stateId)
	{
		return data["states"]!.AsArray()
			.OfType<JsonObject>()
			.FirstOrDefault(entry => entry["id"]!.GetValue<string>() == stateId)?["appearance"]
			?.AsObject();
	}

	private static string? PaintedBackground(string type, JsonObject data)
	{
		return type switch
		{
			WidgetTypeIds.Clock => ClockWidgetData.Parse(Element(data)).BackgroundColor,
			WidgetTypeIds.Weather => WeatherWidgetData.Parse(Element(data)).BackgroundColor,
			WidgetTypeIds.HistoryGraph => HistoryGraphWidgetData.Parse(Element(data)).BackgroundColor,
			WidgetTypeIds.MusicPlayer => MusicPlayerWidgetData.Parse(Element(data)).BackgroundColor,
			WidgetTypeIds.Countdown or WidgetTypeIds.Stopwatch => TimerWidgetSettings.Parse(Element(data))
				.BackgroundColor,
			WidgetTypeIds.Gauges => GaugesWidgetData.Parse(Element(data)).BackgroundColor,
			WidgetTypeIds.Battery => BatteryWidgetData.Parse(Element(data)).BackgroundColor,
			_ => throw new ArgumentOutOfRangeException(nameof(type))
		};
	}
}
