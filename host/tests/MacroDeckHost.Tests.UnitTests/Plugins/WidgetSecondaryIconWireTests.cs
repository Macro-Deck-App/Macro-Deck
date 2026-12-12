using System.Text.Json;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Plugins.Capabilities.Callbacks;

namespace MacroDeckHost.Tests.UnitTests.Plugins;

[TestFixture]
public class WidgetSecondaryIconWireTests
{
	private const string Patch = """
								 {"secondaryIconId":"badge","secondaryIconFit":"cover","secondaryIconZoom":40,
								 "secondaryIconOffsetX":30,"secondaryIconOffsetY":-30,"secondaryIconOpacity":80,
								 "secondaryIconColor":"#ff0000","secondaryIconPlacement":"behind",
								 "secondaryIconAppearance":"colorScheme=dark"}
								 """;

	private static readonly WidgetAppearancePatch _expected = new()
	{
		SecondaryIconId = "badge",
		SecondaryIconFit = "cover",
		SecondaryIconZoom = 40,
		SecondaryIconOffsetX = 30,
		SecondaryIconOffsetY = -30,
		SecondaryIconOpacity = 80,
		SecondaryIconColor = "#ff0000",
		SecondaryIconPlacement = "behind",
		SecondaryIconAppearance = "colorScheme=dark"
	};

	private static readonly WidgetAppearanceProperty[] _cleared =
	[
		WidgetAppearanceProperty.SecondaryIcon, WidgetAppearanceProperty.SecondaryIconDisplay,
		WidgetAppearanceProperty.SecondaryIconColor, WidgetAppearanceProperty.SecondaryIconAppearance
	];

	[Test]
	public void A_v2_apply_carries_the_second_icon_and_its_resets_into_the_host_request()
	{
		var arguments = JsonSerializer.Deserialize<WidgetsApplyArgumentsV2>(
			$$"""{"widgetId":"w1","patch":{{Patch}},"stateIds":[],"clearProperties":[11,12,13,14]}""",
			PluginProtocolJson.Options)!;

		var request = WidgetStateWireCompatibility.ToApplyRequest(arguments);

		Assert.Multiple(() =>
		{
			Assert.That(request.Patch, Is.EqualTo(_expected));
			Assert.That(request.ClearProperties, Is.EqualTo(_cleared));
		});
	}

	[Test]
	public void A_v1_apply_carries_the_second_icon_and_its_resets_into_the_host_request()
	{
		var arguments = JsonSerializer.Deserialize<WidgetsApplyArgumentsV1>(
			$$"""{"widgetId":"w1","patch":{{Patch}},"state":0,"clearProperties":[11,12,13,14]}""",
			PluginProtocolJson.Options)!;

		var request = WidgetStateWireCompatibility.ToApplyRequest(arguments, []);

		Assert.Multiple(() =>
		{
			Assert.That(request.Patch, Is.EqualTo(_expected));
			Assert.That(request.ClearProperties, Is.EqualTo(_cleared));
		});
	}
}
