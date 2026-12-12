using System.Text.Json;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Serialization;

namespace MacroDeck.Plugin.Protocol.Tests.UnitTests.Callbacks;

[TestFixture]
public class WidgetAppearanceWireTests
{
	private static readonly int[] _backgroundColorOnly = [0];

	[Test]
	public void A_patch_from_a_plugin_that_predates_the_icon_color_leaves_it_unchanged()
	{
		var args = JsonSerializer.Deserialize<WidgetsApplyArgumentsV2>(
			"""{"widgetId":"w1","patch":{"backgroundColor":"#123456"},"stateIds":["current"],"clearProperties":[0]}""",
			PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(args.Patch.BackgroundColor, Is.EqualTo("#123456"));
			Assert.That(args.Patch.IconColor, Is.Null);
			Assert.That(args.ClearProperties, Is.EqualTo(_backgroundColorOnly));
		});
	}

	[Test]
	public void The_icon_color_travels_under_its_frozen_wire_name()
	{
		var json = JsonSerializer.SerializeToElement(new WidgetAppearancePatchDto { IconColor = "#ef4444" },
			PluginProtocolJson.Options);

		var roundTripped = json.Deserialize<WidgetAppearancePatchDto>(PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(json.GetProperty("iconColor").GetString(), Is.EqualTo("#ef4444"));
			Assert.That(roundTripped.IconColor, Is.EqualTo("#ef4444"));
		});
	}

	[Test]
	public void A_patch_from_a_plugin_that_predates_the_icon_appearance_leaves_it_unchanged()
	{
		var args = JsonSerializer.Deserialize<WidgetsApplyArgumentsV2>(
			"""{"widgetId":"w1","patch":{"iconId":"i1","iconColor":"#ef4444"},"stateIds":["current"],"clearProperties":[]}""",
			PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(args.Patch.IconId, Is.EqualTo("i1"));
			Assert.That(args.Patch.IconColor, Is.EqualTo("#ef4444"));
			Assert.That(args.Patch.IconAppearance, Is.Null);
		});
	}

	[Test]
	public void The_icon_appearance_travels_under_its_frozen_wire_name()
	{
		var json = JsonSerializer.SerializeToElement(
			new WidgetAppearancePatchDto { IconAppearance = "colorScheme=dark;motion=static" },
			PluginProtocolJson.Options);

		var roundTripped = json.Deserialize<WidgetAppearancePatchDto>(PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(json.GetProperty("iconAppearance").GetString(), Is.EqualTo("colorScheme=dark;motion=static"));
			Assert.That(roundTripped.IconAppearance, Is.EqualTo("colorScheme=dark;motion=static"));
		});
	}

	[Test]
	public void A_patch_from_a_plugin_that_predates_the_second_icon_leaves_it_unchanged()
	{
		var args = JsonSerializer.Deserialize<WidgetsApplyArgumentsV2>(
			"""{"widgetId":"w1","patch":{"iconId":"i1"},"stateIds":["current"],"clearProperties":[]}""",
			PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(args.Patch.SecondaryIconId, Is.Null);
			Assert.That(args.Patch.SecondaryIconFit, Is.Null);
			Assert.That(args.Patch.SecondaryIconZoom, Is.Null);
			Assert.That(args.Patch.SecondaryIconOffsetX, Is.Null);
			Assert.That(args.Patch.SecondaryIconOffsetY, Is.Null);
			Assert.That(args.Patch.SecondaryIconOpacity, Is.Null);
			Assert.That(args.Patch.SecondaryIconColor, Is.Null);
			Assert.That(args.Patch.SecondaryIconPlacement, Is.Null);
		});
	}

	[Test]
	public void The_second_icon_travels_under_its_frozen_wire_names()
	{
		var json = JsonSerializer.SerializeToElement(new WidgetAppearancePatchDto
			{
				SecondaryIconId = "badge",
				SecondaryIconFit = "cover",
				SecondaryIconZoom = 50,
				SecondaryIconOffsetX = 30,
				SecondaryIconOffsetY = -20,
				SecondaryIconOpacity = 60,
				SecondaryIconColor = "#ef4444",
				SecondaryIconPlacement = "behind"
			},
			PluginProtocolJson.Options);

		var roundTripped = json.Deserialize<WidgetAppearancePatchDto>(PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(json.GetProperty("secondaryIconId").GetString(), Is.EqualTo("badge"));
			Assert.That(json.GetProperty("secondaryIconFit").GetString(), Is.EqualTo("cover"));
			Assert.That(json.GetProperty("secondaryIconZoom").GetDouble(), Is.EqualTo(50));
			Assert.That(json.GetProperty("secondaryIconOffsetX").GetDouble(), Is.EqualTo(30));
			Assert.That(json.GetProperty("secondaryIconOffsetY").GetDouble(), Is.EqualTo(-20));
			Assert.That(json.GetProperty("secondaryIconOpacity").GetDouble(), Is.EqualTo(60));
			Assert.That(json.GetProperty("secondaryIconColor").GetString(), Is.EqualTo("#ef4444"));
			Assert.That(json.GetProperty("secondaryIconPlacement").GetString(), Is.EqualTo("behind"));
			Assert.That(roundTripped.SecondaryIconId, Is.EqualTo("badge"));
			Assert.That(roundTripped.SecondaryIconZoom, Is.EqualTo(50));
			Assert.That(roundTripped.SecondaryIconPlacement, Is.EqualTo("behind"));
		});
	}
}
