using MacroDeck.Sdk.Devices;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;

namespace MacroDeckHost.Tests.UnitTests.Devices.Surfaces;

[TestFixture]
internal sealed class DeviceSurfaceSecondaryIconTests
{
	private const string BadgeId = "0198cccc-1111-2222-3333-444444444444";

	private DeviceSurfaceFixture _fixture = null!;

	[SetUp]
	public void SetUp()
	{
		_fixture = new DeviceSurfaceFixture();
		_fixture.Icons.Add(new IconEntity
		{
			Id = Guid.Parse(BadgeId),
			PackId = Guid.Empty,
			Name = "badge",
			MasterContentHash = "sha256:badge",
			ProcessingState = IconProcessingState.Ready
		});
	}

	[TearDown]
	public void TearDown()
	{
		_fixture.Dispose();
	}

	[Test]
	public async Task A_button_reaches_a_provider_with_its_second_icon_framing_and_layer()
	{
		var button = DeviceSurfaceFixture.Button("w1", 0, 0);
		button.Data = $$$"""
						 {"secondaryIcon":{"type":"icon-pack","reference":"{{{BadgeId}}}"},
						  "secondaryIconDisplay":{"fit":"cover","zoom":50,"offsetX":30,"offsetY":-20,"opacity":60},
						  "secondaryIconPlacement":"behind"}
						 """;
		_fixture.Home.Widgets.Add(button);

		var appearance = await OpenAsync();

		Assert.Multiple(() =>
		{
			Assert.That(appearance.IconId, Is.Null, "the second icon never stands in for a missing first one");
			Assert.That(appearance.SecondaryIconId, Is.EqualTo(BadgeId));
			Assert.That(appearance.SecondaryIconVersion, Is.EqualTo("sha256:badge"));
			Assert.That(appearance.SecondaryIconFit, Is.EqualTo("cover"));
			Assert.That(appearance.SecondaryIconZoom, Is.EqualTo(50));
			Assert.That(appearance.SecondaryIconOffsetX, Is.EqualTo(30));
			Assert.That(appearance.SecondaryIconOffsetY, Is.EqualTo(-20));
			Assert.That(appearance.SecondaryIconOpacity, Is.EqualTo(60));
			Assert.That(appearance.SecondaryIconPlacement, Is.EqualTo("behind"));
		});
	}

	[Test]
	public async Task A_state_without_a_second_icon_shows_none_even_when_the_button_root_has_one()
	{
		var button = DeviceSurfaceFixture.Button("w1", 0, 0);
		button.Data = $$$"""
						 {"stateMode":true,"activeStateId":"off",
						  "secondaryIcon":{"type":"icon-pack","reference":"{{{BadgeId}}}"},
						  "secondaryIconDisplay":{"zoom":50},
						  "states":[{"id":"off","label":"Off","appearance":{}},{"id":"on","label":"On","appearance":{}}]}
						 """;
		_fixture.Home.Widgets.Add(button);

		var appearance = await OpenAsync();

		Assert.Multiple(() =>
		{
			Assert.That(appearance.SecondaryIconId, Is.Null);
			Assert.That(appearance.SecondaryIconVersion, Is.Null);
			Assert.That(appearance.SecondaryIconZoom, Is.Null);
			Assert.That(appearance.SecondaryIconPlacement, Is.Null);
		});
	}

	[Test]
	public async Task A_button_without_a_second_icon_carries_no_second_icon_fields()
	{
		_fixture.Home.Widgets.Add(DeviceSurfaceFixture.Button("w1", 0, 0, label: "Plain"));

		var appearance = await OpenAsync();

		Assert.Multiple(() =>
		{
			Assert.That(appearance.SecondaryIconId, Is.Null);
			Assert.That(appearance.SecondaryIconPlacement, Is.Null);
		});
	}

	private async Task<DeviceSurfaceAppearance> OpenAsync()
	{
		var deviceId = await _fixture.OpenDeviceAsync();

		return _fixture.Provider.Latest(deviceId).Widgets.Single().Appearance!;
	}
}
