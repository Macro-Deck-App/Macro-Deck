using MacroDeck.Sdk.Devices;

namespace MacroDeck.Sdk.Tests.UnitTests;

[TestFixture]
public class DeviceDescriptorCompatibilityTests
{
	[Test]
	public void The_original_constructor_and_deconstruction_still_work_and_leave_kind_and_icon_unset()
	{
		var descriptor = new DeviceDescriptor("SERIAL-1",
			"Stream Deck",
			"XL",
			"Elgato",
			"layout",
			null,
			DevicePresence.Offline,
			null);

		var (id, name, model, manufacturer, layout, capabilities, presence, metadata) = descriptor;

		Assert.Multiple(() =>
		{
			Assert.That((id, name, model, manufacturer, layout),
				Is.EqualTo(("SERIAL-1", "Stream Deck", "XL", "Elgato", "layout")));
			Assert.That(capabilities, Is.Null);
			Assert.That(presence, Is.EqualTo(DevicePresence.Offline));
			Assert.That(metadata, Is.Null);
			Assert.That(descriptor.Kind, Is.Null);
			Assert.That(descriptor.Icon, Is.Null);
		});
	}

	[TestCase(DeviceIcon.Png, 1, true)]
	[TestCase(DeviceIcon.Webp, DeviceIcon.MaxBytes, true)]
	[TestCase(DeviceIcon.Jpeg, DeviceIcon.MaxBytes + 1, false)]
	[TestCase(DeviceIcon.Png, 0, false)]
	[TestCase("image/svg+xml", 10, false)]
	public void An_icon_is_valid_only_when_it_is_a_small_raster_image(string contentType, int length, bool valid)
	{
		var icon = new DeviceIcon { ContentType = contentType, Data = new byte[length] };

		Assert.That(icon.IsValid, Is.EqualTo(valid));
	}
}
