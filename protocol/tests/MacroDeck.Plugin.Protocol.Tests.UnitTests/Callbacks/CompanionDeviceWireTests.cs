using System.Text.Json;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Companion;

namespace MacroDeck.Plugin.Protocol.Tests.UnitTests.Callbacks;

[TestFixture]
public class CompanionDeviceWireTests
{
	private static readonly Guid _deviceId = Guid.Parse("4f1c2a3b-5d6e-4f70-8192-a3b4c5d6e7f8");
	private static readonly string[] _screenOnAndUnknown = ["screenOn", "hologram"];

	[Test]
	public void A_pushed_device_travels_under_its_frozen_wire_names()
	{
		var json = JsonSerializer.SerializeToElement(new CompanionDevicesStateDto
			{
				Access = CompanionDeviceAccessStates.Available,
				Devices =
				[
					CompanionDeviceWire.ToDto(new CompanionDevice(_deviceId,
						7,
						new CompanionDeviceState
						{
							BatteryLevelPercent = 80,
							IsCharging = true,
							Orientation = CompanionOrientations.Portrait,
							Capabilities = new HashSet<string> { CompanionDeviceCapabilities.ScreenOn },
							RequestableCapabilities
								= new HashSet<string> { CompanionDeviceCapabilities.ScreenshotFull },
							ConfirmsCommands = true,
							NetworkType = CompanionNetworkTypes.Wifi,
							FormFactor = CompanionFormFactors.Tablet
						}))
				],
				Revision = 3
			},
			PluginProtocolJson.Options);

		var device = json.GetProperty("devices")[0];
		Assert.Multiple(() =>
		{
			Assert.That(json.GetProperty("access").GetString(), Is.EqualTo("available"));
			Assert.That(json.GetProperty("revision").GetInt64(), Is.EqualTo(3));
			Assert.That(device.GetProperty("deviceId").GetString(), Is.EqualTo(_deviceId.ToString("D")));
			Assert.That(device.GetProperty("readySequence").GetInt64(), Is.EqualTo(7));
			Assert.That(device.GetProperty("batteryLevelPercent").GetInt32(), Is.EqualTo(80));
			Assert.That(device.GetProperty("charging").GetBoolean(), Is.True);
			Assert.That(device.GetProperty("orientation").GetString(), Is.EqualTo("portrait"));
			Assert.That(device.GetProperty("capabilities")[0].GetString(), Is.EqualTo("screenOn"));
			Assert.That(device.GetProperty("requestableCapabilities")[0].GetString(), Is.EqualTo("screenshotFull"));
			Assert.That(device.GetProperty("confirmsCommands").GetBoolean(), Is.True);
			Assert.That(device.GetProperty("networkType").GetString(), Is.EqualTo("wifi"));
			Assert.That(device.GetProperty("formFactor").GetString(), Is.EqualTo("tablet"));
			Assert.That(device.TryGetProperty("model", out _), Is.False);
		});
	}

	[Test]
	public void A_device_read_back_keeps_capability_names_this_version_does_not_know()
	{
		var device = CompanionDeviceWire.ToDevice(new CompanionDeviceStateDto
		{
			DeviceId = _deviceId.ToString("D"),
			ReadySequence = 2,
			Capabilities = _screenOnAndUnknown
		});

		Assert.That(device!.State.Capabilities, Is.EquivalentTo(_screenOnAndUnknown));
	}

	[Test]
	public void A_device_pushed_by_a_host_without_form_factors_reads_back_without_one()
	{
		var dto = JsonSerializer.Deserialize<CompanionDeviceStateDto>(
			$$"""{"deviceId":"{{_deviceId:D}}","readySequence":1,"model":"Pixel 8","platform":"Android 14"}""",
			PluginProtocolJson.Options)!;

		var device = CompanionDeviceWire.ToDevice(dto)!;

		Assert.Multiple(() =>
		{
			Assert.That(device.State.Model, Is.EqualTo("Pixel 8"));
			Assert.That(device.State.FormFactor, Is.Null);
		});
	}

	[Test]
	public void A_device_without_a_form_factor_is_pushed_without_one()
	{
		var json = JsonSerializer.SerializeToElement(
			CompanionDeviceWire.ToDto(new CompanionDevice(_deviceId, 1, new CompanionDeviceState())),
			PluginProtocolJson.Options);

		Assert.That(json.TryGetProperty("formFactor", out _), Is.False);
	}

	[Test]
	public void A_pushed_device_without_a_guid_is_skipped()
	{
		Assert.That(CompanionDeviceWire.ToDevice(new CompanionDeviceStateDto { DeviceId = "phone" }), Is.Null);
	}

	[Test]
	public void Every_command_round_trips_through_its_wire_arguments()
	{
		CompanionDeviceCommand[] commands =
		[
			CompanionDeviceCommand.SetBrightness(40),
			CompanionDeviceCommand.SetOrientation(CompanionOrientations.Landscape),
			CompanionDeviceCommand.Vibrate,
			CompanionDeviceCommand.ScreenOn,
			CompanionDeviceCommand.ScreenOff,
			CompanionDeviceCommand.Focus,
			CompanionDeviceCommand.OpenUrl(new Uri("https://example.com/a?b=1")),
			CompanionDeviceCommand.SetClipboardText("line one\nline two"),
			CompanionDeviceCommand.SetFlashlight(CompanionFlashlightMode.On),
			CompanionDeviceCommand.SetFlashlight(CompanionFlashlightMode.Off),
			CompanionDeviceCommand.SetFlashlight(CompanionFlashlightMode.Toggle),
			CompanionDeviceCommand.StartScreensaver,
			CompanionDeviceCommand.StopScreensaver
		];

		Assert.That(commands.Select(command
				=> CompanionDeviceWire.ToCommand(CompanionDeviceWire.ToArguments(_deviceId, command))),
			Is.EqualTo(commands));
	}

	[TestCase("setBrightness", 101, null)]
	[TestCase("setBrightness", null, null)]
	[TestCase("setOrientation", null, "upside-down")]
	[TestCase("screenshot", null, null)]
	[TestCase("cancelRequest", null, null)]
	public void A_command_the_host_does_not_offer_or_with_invalid_values_reads_as_none(
		string command,
		int? brightness,
		string? orientation)
	{
		Assert.That(CompanionDeviceWire.ToCommand(new CompanionDeviceCommandArguments
			{
				DeviceId = _deviceId.ToString("D"),
				Command = command,
				BrightnessPercent = brightness,
				Orientation = orientation
			}),
			Is.Null);
	}

	[Test]
	public void The_device_commands_travel_under_their_frozen_wire_names()
	{
		var openUrl = Arguments(CompanionDeviceCommand.OpenUrl(new Uri("https://example.com/a?b=1")));
		var clipboard = Arguments(CompanionDeviceCommand.SetClipboardText("hello"));
		var flashlight = Arguments(CompanionDeviceCommand.SetFlashlight(CompanionFlashlightMode.Toggle));
		var brightness = Arguments(CompanionDeviceCommand.SetBrightness(40));

		Assert.Multiple(() =>
		{
			Assert.That(openUrl.GetProperty("command").GetString(), Is.EqualTo("openUrl"));
			Assert.That(openUrl.GetProperty("url").GetString(), Is.EqualTo("https://example.com/a?b=1"));
			Assert.That(clipboard.GetProperty("command").GetString(), Is.EqualTo("setClipboardText"));
			Assert.That(clipboard.GetProperty("text").GetString(), Is.EqualTo("hello"));
			Assert.That(flashlight.GetProperty("command").GetString(), Is.EqualTo("setFlashlight"));
			Assert.That(flashlight.GetProperty("flashlight").GetString(), Is.EqualTo("toggle"));
			Assert.That(Arguments(CompanionDeviceCommand.StartScreensaver).GetProperty("command").GetString(),
				Is.EqualTo("startScreensaver"));
			Assert.That(Arguments(CompanionDeviceCommand.StopScreensaver).GetProperty("command").GetString(),
				Is.EqualTo("stopScreensaver"));
			Assert.That(brightness.TryGetProperty("url", out _), Is.False);
			Assert.That(brightness.TryGetProperty("text", out _), Is.False);
			Assert.That(brightness.TryGetProperty("flashlight", out _), Is.False);
		});
	}

	[TestCase("openUrl", null, null, null)]
	[TestCase("openUrl", "ftp://example.com/file", null, null)]
	[TestCase("openUrl", "/relative", null, null)]
	[TestCase("setClipboardText", null, null, null)]
	[TestCase("setFlashlight", null, null, null)]
	[TestCase("setFlashlight", null, null, "strobe")]
	public void A_device_command_with_a_missing_or_invalid_value_reads_as_none(
		string command,
		string? url,
		string? text,
		string? flashlight)
	{
		Assert.That(CompanionDeviceWire.ToCommand(new CompanionDeviceCommandArguments
			{
				DeviceId = _deviceId.ToString("D"),
				Command = command,
				Url = url,
				Text = text,
				Flashlight = flashlight
			}),
			Is.Null);
	}

	[Test]
	public void Clipboard_text_over_the_limit_reads_as_none()
	{
		Assert.That(CompanionDeviceWire.ToCommand(new CompanionDeviceCommandArguments
			{
				DeviceId = _deviceId.ToString("D"),
				Command = "setClipboardText",
				Text = new string('a', CompanionDeviceCommand.MaximumClipboardTextLength + 1)
			}),
			Is.Null);
	}

	[Test]
	public void A_device_carries_its_client_type_and_one_from_an_older_host_has_none()
	{
		var pushed = JsonSerializer.SerializeToElement(CompanionDeviceWire.ToDto(new CompanionDevice(_deviceId,
				1,
				new CompanionDeviceState { ClientType = CompanionClientTypes.Browser })),
			PluginProtocolJson.Options);
		var fromOlderHost = JsonSerializer.Deserialize<CompanionDeviceStateDto>(
			$$"""{"deviceId":"{{_deviceId:D}}","readySequence":1}""",
			PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(pushed.GetProperty("clientType").GetString(), Is.EqualTo("browser"));
			Assert.That(CompanionDeviceWire.ToDevice(JsonSerializer.Deserialize<CompanionDeviceStateDto>(pushed,
						PluginProtocolJson.Options)!)!
					.State.ClientType,
				Is.EqualTo(CompanionClientTypes.Browser));
			Assert.That(CompanionDeviceWire.ToDevice(fromOlderHost)!.State.ClientType, Is.Null);
		});
	}

	[Test]
	public void A_failure_or_outcome_from_a_newer_host_reads_as_failed()
	{
		Assert.Multiple(() =>
		{
			Assert.That(CompanionDeviceWire.ToFailure("melted"), Is.EqualTo(CompanionDeviceFailure.Failed));
			Assert.That(CompanionDeviceWire.ToResult(new CompanionDeviceRequestResultDto { Outcome = "maybe" }),
				Is.EqualTo(CompanionDeviceCommandResult.Failed(CompanionDeviceFailure.Failed)));
		});
	}

	[TestCase(CompanionDeviceFailure.NotConnected, "not-connected")]
	[TestCase(CompanionDeviceFailure.Removed, "removed")]
	[TestCase(CompanionDeviceFailure.TimedOut, "timed-out")]
	[TestCase(CompanionDeviceFailure.ConsentDenied, "consent-denied")]
	[TestCase(CompanionDeviceFailure.Unavailable, "unavailable")]
	[TestCase(CompanionDeviceFailure.Failed, "failed")]
	[TestCase(CompanionDeviceFailure.NotSupported, "not-supported")]
	[TestCase(CompanionDeviceFailure.OutsideInteraction, "outside-interaction")]
	public void Failures_keep_their_frozen_wire_values(CompanionDeviceFailure failure, string wire)
	{
		Assert.Multiple(() =>
		{
			Assert.That(CompanionDeviceWire.ToWire(failure), Is.EqualTo(wire));
			Assert.That(CompanionDeviceWire.ToFailure(wire), Is.EqualTo(failure));
		});
	}

	[Test]
	public void Results_keep_their_outcome_across_the_wire()
	{
		Assert.That(new[]
			{
				CompanionDeviceCommandResult.Done,
				CompanionDeviceCommandResult.Unconfirmed,
				CompanionDeviceCommandResult.Failed(CompanionDeviceFailure.ConsentDenied)
			}.Select(result => CompanionDeviceWire.ToResult(CompanionDeviceWire.ToDto(result))),
			Is.EqualTo(new[]
			{
				CompanionDeviceCommandResult.Done,
				CompanionDeviceCommandResult.Unconfirmed,
				CompanionDeviceCommandResult.Failed(CompanionDeviceFailure.ConsentDenied)
			}));
	}

	private static JsonElement Arguments(CompanionDeviceCommand command)
	{
		return JsonSerializer.SerializeToElement(CompanionDeviceWire.ToArguments(_deviceId, command),
			PluginProtocolJson.Options);
	}
}
