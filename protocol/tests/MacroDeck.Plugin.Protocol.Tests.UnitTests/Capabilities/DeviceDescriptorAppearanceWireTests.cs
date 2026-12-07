using System.Text.Json;
using MacroDeck.Plugin.Protocol.Capabilities.DeviceProvider;
using MacroDeck.Plugin.Protocol.Serialization;

namespace MacroDeck.Plugin.Protocol.Tests.UnitTests.Capabilities;

[TestFixture]
public class DeviceDescriptorAppearanceWireTests
{
	[Test]
	public void A_descriptor_from_a_plugin_that_predates_kind_and_icon_reads_with_neither()
	{
		const string json = """{"id":"SERIAL-1","name":"Stream Deck","presence":"Online"}""";

		var dto = JsonSerializer.Deserialize<DeviceDescriptorDto>(json, PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(dto.Kind, Is.Null);
			Assert.That(dto.Icon, Is.Null);
		});
	}

	[Test]
	public void Kind_and_icon_round_trip_with_the_icon_bytes_as_base64()
	{
		var dto = new DeviceDescriptorDto
		{
			Id = "SERIAL-1",
			Name = "Stream Deck",
			Kind = "deck",
			Icon = new DeviceIconDto { ContentType = "image/png", Data = [1, 2, 3] }
		};

		var json = JsonSerializer.Serialize(dto, PluginProtocolJson.Options);
		var back = JsonSerializer.Deserialize<DeviceDescriptorDto>(json, PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(json, Does.Contain("\"data\":\"AQID\""));
			Assert.That(back.Kind, Is.EqualTo("deck"));
			Assert.That(back.Icon!.Data, Is.EqualTo(new byte[] { 1, 2, 3 }));
		});
	}
}
