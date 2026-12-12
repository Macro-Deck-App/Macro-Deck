using System.Text.Json;
using MacroDeck.Plugin.Protocol.Capabilities.DeviceProvider;
using MacroDeck.Plugin.Protocol.Serialization;

namespace MacroDeck.Plugin.Protocol.Tests.UnitTests.Capabilities;

[TestFixture]
public class DeviceSurfaceSecondaryIconWireCompatibilityTests
{
	[Test]
	public void A_provider_that_predates_the_second_icon_still_reads_the_first_icon()
	{
		var appearance = new DeviceSurfaceAppearanceDto
		{
			IconId = "icon-1",
			IconVersion = "sha256:icon",
			IconZoom = 150,
			SecondaryIconId = "badge-1",
			SecondaryIconVersion = "sha256:badge",
			SecondaryIconZoom = 50,
			SecondaryIconPlacement = "behind"
		};

		var asOldProvider = JsonSerializer.Deserialize<AppearanceBeforeSecondaryIcon>(
			JsonSerializer.Serialize(appearance, PluginProtocolJson.Options),
			PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(asOldProvider.IconId, Is.EqualTo("icon-1"));
			Assert.That(asOldProvider.IconVersion, Is.EqualTo("sha256:icon"));
			Assert.That(asOldProvider.IconZoom, Is.EqualTo(150));
		});
	}

	[Test]
	public void An_appearance_from_a_host_that_predates_the_second_icon_has_none()
	{
		const string json = """{"iconId":"icon-1","iconZoom":150}""";

		var dto = JsonSerializer.Deserialize<DeviceSurfaceAppearanceDto>(json, PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(dto.IconId, Is.EqualTo("icon-1"));
			Assert.That(dto.SecondaryIconId, Is.Null);
			Assert.That(dto.SecondaryIconPlacement, Is.Null);
		});
	}

	[Test]
	public void The_second_icon_travels_under_its_frozen_wire_names()
	{
		var json = JsonSerializer.SerializeToElement(new DeviceSurfaceAppearanceDto
			{
				SecondaryIconId = "badge-1",
				SecondaryIconVersion = "sha256:badge",
				SecondaryIconFit = "cover",
				SecondaryIconZoom = 50,
				SecondaryIconOffsetX = 30,
				SecondaryIconOffsetY = -20,
				SecondaryIconOpacity = 60,
				SecondaryIconPlacement = "behind"
			},
			PluginProtocolJson.Options);

		Assert.Multiple(() =>
		{
			Assert.That(json.GetProperty("secondaryIconId").GetString(), Is.EqualTo("badge-1"));
			Assert.That(json.GetProperty("secondaryIconVersion").GetString(), Is.EqualTo("sha256:badge"));
			Assert.That(json.GetProperty("secondaryIconFit").GetString(), Is.EqualTo("cover"));
			Assert.That(json.GetProperty("secondaryIconZoom").GetDouble(), Is.EqualTo(50));
			Assert.That(json.GetProperty("secondaryIconOffsetX").GetDouble(), Is.EqualTo(30));
			Assert.That(json.GetProperty("secondaryIconOffsetY").GetDouble(), Is.EqualTo(-20));
			Assert.That(json.GetProperty("secondaryIconOpacity").GetDouble(), Is.EqualTo(60));
			Assert.That(json.GetProperty("secondaryIconPlacement").GetString(), Is.EqualTo("behind"));
		});
	}

	private sealed record AppearanceBeforeSecondaryIcon
	{
		public string? IconId { get; init; }

		public string? IconVersion { get; init; }

		public double? IconZoom { get; init; }
	}
}
