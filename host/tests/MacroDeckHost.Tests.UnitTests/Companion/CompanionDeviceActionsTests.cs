using System.Security.Claims;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Companion;
using MacroDeck.Sdk.Decks;
using MacroDeckHost.Api.Controllers;
using MacroDeckHost.Application.Auth;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Devices;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Integrations.Companion.Actions;
using MacroDeckHost.Localization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ActionResult = MacroDeck.Sdk.Actions.ActionResult;

namespace MacroDeckHost.Tests.UnitTests.Companion;

[TestFixture]
internal sealed class CompanionDeviceActionsTests
{
	private static readonly string[] _everyNewCapability = ["openUrl", "clipboard", "flashlight", "screensaver"];

	private static readonly string[] _browserCapabilities = ["openUrl", "clipboard", "screensaver"];

	[TestCase("open-url", "openUrl", "url", "https://example.com/a?b=1", "openUrl")]
	[TestCase("set-clipboard", "clipboard", "text", "line one\nline two", "setClipboardText")]
	[TestCase("set-flashlight", "flashlight", "flashlight", "on", "setFlashlight")]
	[TestCase("set-flashlight", "flashlight", "flashlight", "off", "setFlashlight")]
	[TestCase("set-flashlight", "flashlight", "flashlight", "toggle", "setFlashlight")]
	[TestCase("start-screensaver", "screensaver", null, null, "startScreensaver")]
	[TestCase("stop-screensaver", "screensaver", null, null, "stopScreensaver")]
	public async Task A_device_that_reports_the_capability_receives_the_command_with_its_value(
		string actionId,
		string capability,
		string? parameter,
		string? value,
		string command)
	{
		var harness = new CompanionHarness();
		var device = await ConnectAsync(harness, "Phone", capability);

		var result = await ExecuteAsync(harness, actionId, device.ToString("D"), null, Values(parameter, value));

		var sent = harness.Transport.GroupMessages.Single();
		var message = (CompanionCommandEvent)sent.Message;
		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(sent.Group, Is.EqualTo(UiDeviceGroups.For(device)));
			Assert.That(message.Command, Is.EqualTo(command));
			Assert.That(message.Url, Is.EqualTo(parameter == "url" ? value : null));
			Assert.That(message.Text, Is.EqualTo(parameter == "text" ? value : null));
			Assert.That(message.Flashlight, Is.EqualTo(parameter == "flashlight" ? value : null));
		});
	}

	[TestCase("open-url", "url", "https://example.com")]
	[TestCase("set-clipboard", "text", "hello")]
	[TestCase("set-flashlight", "flashlight", "on")]
	[TestCase("start-screensaver", null, null)]
	[TestCase("stop-screensaver", null, null)]
	public async Task A_device_that_does_not_report_the_capability_is_told_it_is_not_supported(
		string actionId,
		string? parameter,
		string? value)
	{
		var harness = new CompanionHarness();
		var device = await ConnectAsync(harness, "Old phone");

		var result = await ExecuteAsync(harness, actionId, device.ToString("D"), null, Values(parameter, value));

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.Unavailable));
			Assert.That(result.ErrorMessage,
				Is.EqualTo((LocalizedText)AppStrings.Integrations.Companion.Errors.NotSupportedOnDevice()));
			Assert.That(harness.Transport.GroupMessages, Is.Empty);
		});
	}

	[TestCase("ftp://example.com/file")]
	[TestCase("javascript:alert(1)")]
	[TestCase("not a url")]
	public async Task A_link_that_is_not_a_web_address_is_never_sent(string url)
	{
		var harness = new CompanionHarness();
		var device = await ConnectAsync(harness, "Phone", "openUrl");

		var result = await ExecuteAsync(harness, "open-url", device.ToString("D"), null, ("url", url));

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(harness.Transport.GroupMessages, Is.Empty);
		});
	}

	[Test]
	public async Task The_pressing_device_target_reaches_only_the_device_that_pressed()
	{
		var harness = new CompanionHarness();
		var pressing = await ConnectAsync(harness, "Tablet", "openUrl");
		await ConnectAsync(harness, "Phone", "openUrl");
		harness.Deck.Clients.Add(Client("client-1", pressing));

		var result = await ExecuteAsync(harness,
			"open-url",
			CompanionTargetResolver.OriginTarget,
			"client-1",
			("url", "https://example.com"));

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(harness.Transport.GroupMessages.Select(sent => sent.Group),
				Is.EqualTo(new[] { UiDeviceGroups.For(pressing) }));
		});
	}

	[TestCase(null)]
	[TestCase("client-of-the-desktop-ui")]
	public async Task The_pressing_device_target_fails_clearly_when_no_companion_device_pressed(string? origin)
	{
		var harness = new CompanionHarness();
		await ConnectAsync(harness, "Phone", "openUrl");
		harness.Deck.Clients.Add(new DeckClient
		{
			ClientId = "client-of-the-desktop-ui",
			ProfileId = "profile",
			FolderId = "folder"
		});

		var result = await ExecuteAsync(harness,
			"open-url",
			CompanionTargetResolver.OriginTarget,
			origin,
			("url", "https://example.com"));

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.Unavailable));
			Assert.That(result.ErrorMessage,
				Is.EqualTo((LocalizedText)AppStrings.Integrations.Companion.Errors.NoPressingDevice()));
			Assert.That(harness.Transport.GroupMessages, Is.Empty);
		});
	}

	[Test]
	public async Task Every_device_reaches_each_device_that_can_run_the_command_and_skips_the_rest()
	{
		var harness = new CompanionHarness();
		var first = await ConnectAsync(harness, "Phone", "flashlight");
		var second = await ConnectAsync(harness, "Tablet", "flashlight", "screensaver");
		await ConnectAsync(harness, "Old phone");

		var result = await ExecuteAsync(harness,
			"set-flashlight",
			CompanionTargetResolver.AllTarget,
			null,
			("flashlight", "on"));

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(harness.Transport.GroupMessages.Select(sent => sent.Group),
				Is.EquivalentTo(new[] { UiDeviceGroups.For(first), UiDeviceGroups.For(second) }));
		});
	}

	[Test]
	public async Task Every_device_fails_as_not_supported_when_no_connected_device_can_run_the_command()
	{
		var harness = new CompanionHarness();
		await ConnectAsync(harness, "Old phone");

		var result = await ExecuteAsync(harness, "start-screensaver", CompanionTargetResolver.AllTarget, null);

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorMessage,
				Is.EqualTo((LocalizedText)AppStrings.Integrations.Companion.Errors.NotSupportedOnDevice()));
			Assert.That(harness.Transport.GroupMessages, Is.Empty);
		});
	}

	[Test]
	public async Task Every_device_fails_as_not_connected_when_no_device_is_connected()
	{
		var harness = new CompanionHarness();

		var result = await ExecuteAsync(harness, "start-screensaver", CompanionTargetResolver.AllTarget, null);

		Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.NotConnected));
	}

	[TestCase("unavailable", null)]
	[TestCase("consentDenied", ActionErrorCodes.PermissionDenied)]
	public async Task Every_device_skips_a_device_that_cannot_run_it_right_now_but_reports_a_real_failure(
		string reason,
		string? expectedError)
	{
		var harness = new CompanionHarness();
		var phone = await ConnectAsync(harness, "Phone", "screensaver");
		var answering = await ConnectAnsweringBrowserAsync(harness);

		var running = ExecuteAsync(harness, "start-screensaver", CompanionTargetResolver.AllTarget, null);
		AnswerFailed(harness, answering, reason);
		var result = await running.WaitAsync(TimeSpan.FromSeconds(5));

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(expectedError));
			Assert.That(harness.Transport.GroupMessages.Select(sent => sent.Group),
				Is.EquivalentTo(new[] { UiDeviceGroups.For(phone), UiDeviceGroups.For(answering) }));
		});
	}

	[Test]
	public async Task Every_device_fails_when_the_only_device_cannot_run_it_right_now()
	{
		var harness = new CompanionHarness();
		var answering = await ConnectAnsweringBrowserAsync(harness);

		var running = ExecuteAsync(harness, "start-screensaver", CompanionTargetResolver.AllTarget, null);
		AnswerFailed(harness, answering, "unavailable");
		var result = await running.WaitAsync(TimeSpan.FromSeconds(5));

		Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.Unavailable));
	}

	[TestCase("take-screenshot")]
	[TestCase("screen-on")]
	[TestCase("screen-off")]
	[TestCase("focus-host")]
	public async Task An_action_a_browser_cannot_run_says_so_when_a_browser_pressed(string actionId)
	{
		var harness = new CompanionHarness();
		var browser = await ConnectAnsweringBrowserAsync(harness);
		harness.Deck.Clients.Add(Client("client-1", browser));

		var result = await ExecuteAsync(harness,
			actionId,
			CompanionTargetResolver.OriginTarget,
			"client-1",
			(TakeScreenshotAction.ModeParameter, TakeScreenshotAction.DeckMode),
			(TakeScreenshotAction.FolderParameter, Path.GetTempPath()));

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorMessage,
				Is.EqualTo((LocalizedText)AppStrings.Integrations.Companion.Errors.NotSupportedOnDevice()));
			Assert.That(harness.Transport.GroupMessages, Is.Empty);
		});
	}

	[Test]
	public async Task A_screenshot_of_a_browser_is_refused_at_once_instead_of_waiting_for_an_answer()
	{
		var harness = new CompanionHarness();
		var browser = await ConnectAnsweringBrowserAsync(harness);

		var result = await harness.DeviceRegistry
			.CaptureScreenshotAsync(browser, CompanionScreenshotMode.Deck, CancellationToken.None)
			.WaitAsync(TimeSpan.FromSeconds(5));

		Assert.Multiple(() =>
		{
			Assert.That(result.Failure, Is.EqualTo(CompanionDeviceFailure.NotSupported));
			Assert.That(harness.Transport.GroupMessages, Is.Empty);
		});
	}

	[Test]
	public async Task The_target_list_offers_only_what_can_run_the_action()
	{
		var harness = new CompanionHarness();
		var capable = await ConnectAsync(harness, "Phone", "flashlight");
		var incapable = await ConnectAsync(harness, "Old phone");

		var flashlight = await OptionsAsync(harness, "set-flashlight");
		var screenshot = await OptionsAsync(harness, "take-screenshot");

		Assert.Multiple(() =>
		{
			Assert.That(flashlight,
				Is.EqualTo(new[]
				{
					CompanionTargetResolver.OriginTarget,
					CompanionTargetResolver.AllTarget,
					capable.ToString("D")
				}));
			Assert.That(flashlight, Does.Not.Contain(incapable.ToString("D")));
			Assert.That(screenshot, Does.Not.Contain(CompanionTargetResolver.AllTarget));
		});
	}

	[Test]
	public async Task The_device_api_refuses_a_command_the_device_did_not_report_instead_of_dropping_it()
	{
		var harness = new CompanionHarness();
		var device = await ConnectAsync(harness, "Old phone");
		var devices = harness.DeviceRegistry;

		var sent = await devices.SendAsync(device, CompanionDeviceCommand.StartScreensaver, CancellationToken.None);
		var requested = await devices.RequestAsync(device,
			CompanionDeviceCommand.OpenUrl(new Uri("https://example.com")),
			CancellationToken.None);
		var known = await devices.SendAsync(device, CompanionDeviceCommand.Vibrate, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(sent, Is.False);
			Assert.That(requested,
				Is.EqualTo(CompanionDeviceCommandResult.Failed(CompanionDeviceFailure.NotSupported)));
			Assert.That(known, Is.True);
			Assert.That(harness.Transport.GroupMessages.Select(entry => ((CompanionCommandEvent)entry.Message).Command),
				Is.EqualTo(new[] { "vibrate" }));
		});
	}

	[Test]
	public async Task A_browser_is_a_device_that_reports_what_it_can_do()
	{
		var harness = new CompanionHarness();
		var browser = harness.AddDevice("Browser", DeviceClientType.WebClient);
		var app = harness.AddDevice("Phone");
		var desktop = harness.AddDevice("Desktop", DeviceClientType.AdminUi);

		await harness.ReportAsync("connection-1", browser, CompanionHarness.Report(capabilities: _browserCapabilities));
		await harness.ReportAsync("connection-2", app, CompanionHarness.Report(capabilities: _everyNewCapability));
		await harness.ReportAsync("connection-3", desktop);
		harness.DeviceRegistry.TryGetState(browser, out var browserState);
		harness.DeviceRegistry.TryGetState(app, out var appState);

		Assert.Multiple(() =>
		{
			Assert.That(harness.Entries.Select(entry => entry.Id), Is.EquivalentTo(new[] { browser, app }));
			Assert.That(browserState!.ClientType, Is.EqualTo(CompanionClientTypes.Browser));
			Assert.That(appState!.ClientType, Is.EqualTo(CompanionClientTypes.App));
			Assert.That(browserState.Capabilities, Is.EquivalentTo(_browserCapabilities));
		});
	}

	[Test]
	public async Task A_browser_is_sent_nothing_that_only_the_app_understands()
	{
		var harness = new CompanionHarness();
		var browser = harness.AddDevice("Browser", DeviceClientType.WebClient);
		var app = harness.AddDevice("Phone");

		await harness.ReportAsync("connection-1", browser, CompanionHarness.Report(capabilities: _browserCapabilities));
		await harness.ReportAsync("connection-2", app);

		Assert.That(harness.Transport.ConnectionMessages
				.Where(sent => sent.Message is CompanionWakeOnLanEvent)
				.Select(sent => sent.ConnectionId),
			Is.EqualTo(new[] { "connection-2" }));
	}

	[TestCase("set-brightness", "brightness", 40)]
	[TestCase("vibrate", null, null)]
	public async Task An_action_only_the_app_can_run_is_not_offered_for_a_browser_and_refuses_one(
		string actionId,
		string? parameter,
		object? value)
	{
		var harness = new CompanionHarness();
		var browser = harness.AddDevice("Browser", DeviceClientType.WebClient);
		var app = harness.AddDevice("Phone");
		await harness.ReportAsync("connection-1", browser, CompanionHarness.Report(capabilities: _browserCapabilities));
		await harness.ReportAsync("connection-2", app);
		harness.Deck.Clients.Add(Client("client-1", browser));
		(string, object)[] values = parameter is null ? [] : [(parameter, value!)];

		var options = await OptionsAsync(harness, actionId);
		var pressed = await ExecuteAsync(harness, actionId, CompanionTargetResolver.OriginTarget, "client-1", values);
		var sentToBrowser = harness.Transport.GroupMessages.Count;
		var everyDevice = await ExecuteAsync(harness, actionId, CompanionTargetResolver.AllTarget, null, values);

		Assert.Multiple(() =>
		{
			Assert.That(options, Does.Contain(app.ToString("D")).And.Not.Contain(browser.ToString("D")));
			Assert.That(pressed.ErrorMessage,
				Is.EqualTo((LocalizedText)AppStrings.Integrations.Companion.Errors.NotSupportedOnDevice()));
			Assert.That(sentToBrowser, Is.Zero);
			Assert.That(everyDevice.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(harness.Transport.GroupMessages.Select(sent => sent.Group),
				Is.EqualTo(new[] { UiDeviceGroups.For(app) }));
		});
	}

	private static async Task<Guid> ConnectAsync(CompanionHarness harness, string name, params string[] capabilities)
	{
		var device = harness.AddDevice(name);
		await harness.ReportAsync($"connection-{device:N}",
			device,
			CompanionHarness.Report(capabilities: capabilities));
		return device;
	}

	private static async Task<Guid> ConnectAnsweringBrowserAsync(CompanionHarness harness)
	{
		var browser = harness.AddDevice("Browser", DeviceClientType.WebClient);
		var report = CompanionHarness.Report(capabilities: _browserCapabilities);
		report.RequestableCapabilities = [];
		await harness.ReportAsync($"connection-{browser:N}", browser, report);
		return browser;
	}

	private static void AnswerFailed(CompanionHarness harness, Guid device, string reason)
	{
		var requestId = harness.Transport.GroupMessages
			.Where(sent => sent.Group == UiDeviceGroups.For(device))
			.Select(sent => ((CompanionCommandEvent)sent.Message).RequestId)
			.Single();
		var controller = new CompanionScreenshotsController(harness.Requests)
		{
			ControllerContext = new ControllerContext
			{
				HttpContext = new DefaultHttpContext
				{
					User = new ClaimsPrincipal(new ClaimsIdentity(
						[new Claim(AuthDefaults.DeviceClaim, device.ToString())],
						"test"))
				}
			}
		};
		controller.Claim(requestId!);
		controller.CommandFailed(requestId!, new CompanionScreenshotFailedRequest { Reason = reason });
	}

	private static DeckClient Client(string clientId, Guid device)
	{
		return new DeckClient
		{
			ClientId = clientId,
			DeviceId = device.ToString("D"),
			ProfileId = "profile",
			FolderId = "folder",
			IsDeviceSession = true
		};
	}

	private static (string, object)[] Values(string? parameter, string? value)
	{
		return parameter is null ? [] : [(parameter, value!)];
	}

	private static async Task<ActionResult> ExecuteAsync(
		CompanionHarness harness,
		string actionId,
		string target,
		string? originClientId,
		params (string Name, object Value)[] parameters)
	{
		var values = new Dictionary<string, object> { [CompanionTargetResolver.ConfigurationParameter] = target };
		foreach (var (name, value) in parameters)
		{
			values[name] = value;
		}

		var action = harness.Integration.Actions.Single(candidate => candidate.Id == actionId);
		return await action.CreateExecutor()
			.ExecuteAsync(new ActionExecutionContext { Parameters = values, OriginClientId = originClientId });
	}

	private static async Task<List<string>> OptionsAsync(CompanionHarness harness, string actionId)
	{
		var action = (IDynamicOptionsActionDefinition)harness.Integration.Actions
			.Single(candidate => candidate.Id == actionId);
		var result = await action.GetDynamicOptionsAsync(new DynamicOptionsContext
			{
				ParameterName = CompanionTargetResolver.ConfigurationParameter,
				CurrentParameters = new Dictionary<string, object?>()
			},
			CancellationToken.None);
		return [.. result.Options.Select(option => option.Value)];
	}
}
