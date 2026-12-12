using System.Text.Json;
using MacroDeck.Plugin.Hosting.Integrations.HostApis;
using MacroDeck.Plugin.Hosting.Transport;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Capabilities.DeviceProvider;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Devices;
using MacroDeck.Sdk.Widgets;
using HostMapper = MacroDeckHost.Application.Plugins.Capabilities.Mapping.DeviceSurfaceMapper;
using PluginMapper = MacroDeck.Plugin.Hosting.Capabilities.DeviceProvider.DeviceSurfaceMapper;

namespace MacroDeckHost.Tests.PluginContractTests;

[TestFixture]
public class SecondaryIconContractTests
{
	[Test]
	public async Task A_plugins_second_icon_patch_and_its_resets_go_on_the_wire_as_sent()
	{
		var invoker = new CapturingInvoker();
		var connection = new PluginConnectionState { NegotiatedVersion = 2 };
		using var widgets = new RemoteWidgetApi(invoker, connection, new HostStateCache(connection));

		await widgets.ApplyAsync(new WidgetAppearanceRequest
		{
			WidgetId = "w1",
			Patch = new WidgetAppearancePatch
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
			},
			ClearProperties =
			[
				WidgetAppearanceProperty.SecondaryIcon, WidgetAppearanceProperty.SecondaryIconDisplay,
				WidgetAppearanceProperty.SecondaryIconColor, WidgetAppearanceProperty.SecondaryIconAppearance
			]
		});
		var wire = JsonSerializer.Serialize(invoker.LastArguments, PluginProtocolJson.Options);
		var received = JsonSerializer.Deserialize<WidgetsApplyArgumentsV2>(wire, PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(received.Patch,
				Is.EqualTo(new WidgetAppearancePatchDto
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
				}));
			Assert.That(received.ClearProperties, Is.EqualTo(new[] { 11, 12, 13, 14 }));
		});
	}

	[Test]
	public void A_buttons_second_icon_reaches_a_device_provider_as_the_host_built_it()
	{
		var appearance = new DeviceSurfaceAppearance
		{
			IconId = "first",
			SecondaryIconId = "badge",
			SecondaryIconVersion = "v7",
			SecondaryIconFit = "cover",
			SecondaryIconZoom = 40,
			SecondaryIconOffsetX = 30,
			SecondaryIconOffsetY = -30,
			SecondaryIconOpacity = 80,
			SecondaryIconPlacement = "behind"
		};
		var surface = new DeviceSurface
		{
			Revision = 1,
			Profile = new DeviceSurfaceProfile("p", "P"),
			Folder = new DeviceSurfaceFolder("f", "F", null, true),
			Layout = new DeviceSurfaceLayout { Rows = 2, Columns = 3 },
			Widgets =
			[
				new DeviceSurfaceWidget
				{
					Id = "w1",
					Type = "ActionButton",
					PositionX = 0,
					PositionY = 0,
					Width = 1,
					Height = 1,
					Appearance = appearance
				}
			]
		};

		var wire = JsonSerializer.Serialize(HostMapper.ToDto(surface), PluginProtocolJson.Options);
		var received = PluginMapper
			.ToSurface(JsonSerializer.Deserialize<DeviceSurfaceDto>(wire, PluginProtocolJson.Options)!)
			.Widgets.Single()
			.Appearance!;

		Assert.Multiple(() =>
		{
			Assert.That(received.SecondaryIconId, Is.EqualTo("badge"));
			Assert.That(received.SecondaryIconVersion, Is.EqualTo("v7"));
			Assert.That(received.SecondaryIconFit, Is.EqualTo("cover"));
			Assert.That(received.SecondaryIconZoom, Is.EqualTo(40));
			Assert.That(received.SecondaryIconOffsetX, Is.EqualTo(30));
			Assert.That(received.SecondaryIconOffsetY, Is.EqualTo(-30));
			Assert.That(received.SecondaryIconOpacity, Is.EqualTo(80));
			Assert.That(received.SecondaryIconPlacement, Is.EqualTo("behind"));
		});
	}

	private sealed class CapturingInvoker : IHostInvoker
	{
		public object? LastArguments { get; private set; }

		public Task<JsonElement?> InvokeAsync(
			string api,
			string operation,
			object? arguments,
			CancellationToken cancellationToken)
		{
			LastArguments = arguments;
			return Task.FromResult<JsonElement?>(JsonSerializer.SerializeToElement(true));
		}

		public bool TryComplete(ProtocolEnvelope result)
		{
			return false;
		}
	}
}
