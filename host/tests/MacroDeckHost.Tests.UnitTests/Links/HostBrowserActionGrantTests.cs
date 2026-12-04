using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.MusicPlayer;
using MacroDeckHost.Application.Actions;
using MacroDeckHost.Application.Applications;
using MacroDeckHost.Application.MusicPlayer;
using MacroDeckHost.Application.Ui.Handlers;
using MacroDeckHost.Application.Ui.Sessions;
using MacroDeckHost.Application.Ui.Transport.Messages.Actions;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Notifications;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.Delegation;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Links;

[TestFixture]
public class HostBrowserActionGrantTests
{
	private const string IntegrationId = "integration";

	private const string TwoStepFlow = """
									   {
									     "flows": [
									       {
									         "triggerId": "t1",
									         "triggerType": "onShortPress",
									         "children": [
									           {
									             "id": "b1", "type": "action", "blockType": "integration.capture",
									             "integrationId": "integration", "actionId": "capture", "parameters": []
									           },
									           {
									             "id": "b2", "type": "action", "blockType": "integration.capture",
									             "integrationId": "integration", "actionId": "capture", "parameters": []
									           }
									         ]
									       }
									     ]
									   }
									   """;

	private static readonly Uri _page = new("https://example.atlassian.net/browse/MD-1");

	private FakeTimeProvider _time = null!;
	private RecordingUrlOpener _opener = null!;
	private HostBrowserService _browsers = null!;
	private CapturingActionDefinition _action = null!;
	private FlowExecutor _executor = null!;
	private ExecuteActionRequestMessageHandler _singleRun = null!;

	[SetUp]
	public void SetUp()
	{
		_time = new FakeTimeProvider();
		_opener = new RecordingUrlOpener();
		var grants = new HostBrowserGrants(_time);
		_browsers = new HostBrowserService(grants, _opener);
		_action = new CapturingActionDefinition();

		var registry = new FakeIntegrationRegistry();
		registry.Add(new FakeIntegration { Id = IntegrationId, Actions = [_action] });
		_executor = new FlowExecutor(registry,
			new FakeVariableTemplateRenderer(),
			new PassthroughConditionEvaluator(),
			new FakeSecretService(),
			new NullActionInteractions(),
			new NullUiInteractions(),
			new UserNotificationStore(),
			new MusicPlayerPollNudge(registry),
			new FakeHostLockState(),
			TestLocalization.Preferences,
			TestLocalization.Resolver,
			Serilog.Core.Logger.None,
			browserGrants: grants);
		_singleRun = new ExecuteActionRequestMessageHandler(registry,
			new NullActionInteractions(),
			new MusicPlayerPollNudge(registry),
			new FakeHostLockState(),
			Serilog.Core.Logger.None,
			browserGrants: grants);
	}

	[Test]
	public async Task Each_action_step_lets_its_integration_open_exactly_one_page()
	{
		var results = new List<HostBrowserOpenResult>();
		_action.OnExecuted = () =>
		{
			var browser = _browsers.ForIntegration(IntegrationId);
			results.Add(browser.OpenAsync(_page).GetAwaiter().GetResult());
			results.Add(browser.OpenAsync(_page).GetAwaiter().GetResult());
		};

		await RunAsync();

		Assert.Multiple(() =>
		{
			Assert.That(results,
				Is.EqualTo(new[]
				{
					HostBrowserOpenResult.Opened, HostBrowserOpenResult.OutsideInteraction,
					HostBrowserOpenResult.Opened, HostBrowserOpenResult.OutsideInteraction
				}));
			Assert.That(_opener.Opened, Has.Count.EqualTo(2));
		});
	}

	[Test]
	public async Task A_single_action_run_lets_its_integration_open_exactly_one_page()
	{
		var results = new List<HostBrowserOpenResult>();
		_action.OnExecuted = () =>
		{
			var browser = _browsers.ForIntegration(IntegrationId);
			results.Add(browser.OpenAsync(_page).GetAwaiter().GetResult());
			results.Add(browser.OpenAsync(_page).GetAwaiter().GetResult());
		};

		var response = await _singleRun.Handle(
			new ExecuteActionRequest { IntegrationId = IntegrationId, ActionId = _action.Id },
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(response.Success, Is.True);
			Assert.That(results,
				Is.EqualTo(new[] { HostBrowserOpenResult.Opened, HostBrowserOpenResult.OutsideInteraction }));
		});
	}

	[Test]
	public async Task An_action_step_lets_no_other_integration_open_a_page()
	{
		await RunAsync();

		var other = await _browsers.ForIntegration("com.example.other").OpenAsync(_page);

		Assert.That(other, Is.EqualTo(HostBrowserOpenResult.OutsideInteraction));
	}

	[Test]
	public async Task The_grant_of_an_action_step_expires_after_the_link_window()
	{
		await RunAsync();
		_time.Advance(UiEventOrigins.OpenUrlWindow + TimeSpan.FromSeconds(1));

		var late = await _browsers.ForIntegration(IntegrationId).OpenAsync(_page);

		Assert.Multiple(() =>
		{
			Assert.That(late, Is.EqualTo(HostBrowserOpenResult.OutsideInteraction));
			Assert.That(_opener.Opened, Is.Empty);
		});
	}

	[Test]
	public async Task Without_any_action_or_ui_event_no_page_opens()
	{
		Assert.That(await _browsers.ForIntegration(IntegrationId).OpenAsync(_page),
			Is.EqualTo(HostBrowserOpenResult.OutsideInteraction));
	}

	private async Task RunAsync()
	{
		var result = await _executor.ExecuteAsync(new FlowExecutionRequest
			{
				FlowsSource = TwoStepFlow,
				Trigger = TriggerSelector.ByType("onShortPress"),
				Scope = VariableScope.Widget,
				Origin = ExecutionOrigin.Client
			},
			CancellationToken.None);
		Assert.That(result.Status, Is.EqualTo(FlowExecutionStatus.Succeeded));
	}

	private sealed class NullActionInteractions : IActionInteractions
	{
		public void RequestItemPicker(
			string? originClientId,
			string instanceId,
			MusicPlayerCatalogItemKind kind,
			string? prompt = null)
		{
		}

		public void RequestDevicePicker(
			string? originClientId,
			string instanceId,
			bool startPlayback,
			string? prompt = null)
		{
		}
	}
}
