using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.MusicPlayer;
using MacroDeckHost.Application.Actions;
using MacroDeckHost.Application.MusicPlayer;
using MacroDeckHost.Application.Ui.Handlers;
using MacroDeckHost.Application.Ui.Transport.Messages.Actions;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Notifications;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Actions;

public class ActionTriggerAndBlockContextTests
{
	private const string PressStartAndEndFlows = """
												 {
												   "flows": [
												     {
												       "triggerId": "start",
												       "triggerType": "onTouchStart",
												       "children": [
												         { "id": "block-start", "type": "action", "blockType": "integration.capture",
												           "integrationId": "integration", "actionId": "capture", "parameters": [] }
												       ]
												     },
												     {
												       "triggerId": "end",
												       "triggerType": "onTouchEnd",
												       "children": [
												         { "id": "block-end", "type": "action", "blockType": "integration.capture",
												           "integrationId": "integration", "actionId": "capture", "parameters": [] }
												       ]
												     }
												   ]
												 }
												 """;

	private const string TwoBlocksOfOneAction = """
												{
												  "flows": [
												    {
												      "triggerId": "press",
												      "triggerType": "onShortPress",
												      "children": [
												        { "id": "first", "type": "action", "blockType": "integration.capture",
												          "integrationId": "integration", "actionId": "capture", "parameters": [] },
												        { "id": "second", "type": "action", "blockType": "integration.capture",
												          "integrationId": "integration", "actionId": "capture", "parameters": [] }
												      ]
												    }
												  ]
												}
												""";

	private readonly List<ActionExecutionContext> _contexts = [];
	private CapturingActionDefinition _action = null!;
	private FakeIntegrationRegistry _registry = null!;
	private FlowExecutor _executor = null!;

	[SetUp]
	public void SetUp()
	{
		_contexts.Clear();
		_action = new CapturingActionDefinition();
		_action.OnExecuted = () => _contexts.Add(_action.CapturedContext!);

		_registry = new FakeIntegrationRegistry();
		_registry.Add(new FakeIntegration { Id = "integration", Actions = [_action] });

		_executor = new FlowExecutor(_registry,
			new FakeVariableTemplateRenderer(),
			new PassthroughConditionEvaluator(),
			new FakeSecretService(),
			new NullActionInteractions(),
			new NullUiInteractions(),
			new UserNotificationStore(),
			new MusicPlayerPollNudge(_registry),
			new FakeHostLockState(),
			TestLocalization.Preferences,
			TestLocalization.Resolver,
			Log.Logger);
	}

	[Test]
	public async Task An_action_in_a_press_start_and_a_press_end_flow_tells_the_two_apart()
	{
		await Press(PressStartAndEndFlows, TriggerSelector.ByType("onTouchStart"));
		await Press(PressStartAndEndFlows, TriggerSelector.ByType("onTouchEnd"));

		Assert.That(_contexts.Select(context => (context.TriggerType, context.BlockId)),
			Is.EqualTo(new[] { ("onTouchStart", "block-start"), ("onTouchEnd", "block-end") }));
	}

	[Test]
	public async Task A_flow_picked_by_trigger_id_reports_its_stored_trigger_type()
	{
		await Press(PressStartAndEndFlows, TriggerSelector.ById("end"));

		Assert.That(_contexts.Single().TriggerType, Is.EqualTo("onTouchEnd"));
	}

	[Test]
	public async Task Two_blocks_of_one_action_get_their_own_stored_ids_on_every_run()
	{
		await Press(TwoBlocksOfOneAction, TriggerSelector.ByType("onShortPress"));
		await Press(TwoBlocksOfOneAction, TriggerSelector.ByType("onShortPress"));

		Assert.That(_contexts.Select(context => context.BlockId),
			Is.EqualTo(new[] { "first", "second", "first", "second" }));
	}

	[Test]
	public async Task A_block_or_flow_stored_without_an_id_or_trigger_reports_none()
	{
		const string flows = """
							 {
							   "flows": [
							     {
							       "triggerId": "press",
							       "triggerType": "",
							       "children": [
							         { "type": "action", "blockType": "integration.capture",
							           "integrationId": "integration", "actionId": "capture", "parameters": [] }
							       ]
							     }
							   ]
							 }
							 """;

		await Press(flows, TriggerSelector.ById("press"));

		Assert.Multiple(() =>
		{
			Assert.That(_contexts.Single().TriggerType, Is.Null);
			Assert.That(_contexts.Single().BlockId, Is.Null);
		});
	}

	[Test]
	public async Task An_action_run_on_its_own_outside_a_flow_has_no_trigger_and_no_block()
	{
		var handler = new ExecuteActionRequestMessageHandler(_registry,
			new NullActionInteractions(),
			new MusicPlayerPollNudge(_registry),
			new FakeHostLockState(),
			Log.Logger);

		var response = await handler.Handle(
			new ExecuteActionRequest { IntegrationId = "integration", ActionId = "capture" },
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(response.Success, Is.True);
			Assert.That(_contexts.Single().TriggerType, Is.Null);
			Assert.That(_contexts.Single().BlockId, Is.Null);
		});
	}

	private Task<FlowExecutionResult> Press(string flows, TriggerSelector trigger)
	{
		return _executor.ExecuteAsync(new FlowExecutionRequest
			{
				FlowsSource = flows,
				Trigger = trigger,
				Scope = VariableScope.Widget,
				OwnerWidgetId = Guid.NewGuid()
			},
			CancellationToken.None);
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
