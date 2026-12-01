using MacroDeck.Plugin.Hosting.Capabilities;
using MacroDeck.Plugin.Hosting.Capabilities.Actions;
using MacroDeck.Plugin.Hosting.Capabilities.Events;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Plugin.Protocol.Versioning;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Tests.PluginContractTests.Harness;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Events;

namespace MacroDeckHost.Tests.PluginContractTests;

[TestFixture]
internal sealed class LateActionsContractTests : CapabilityContractFixture
{
	private const string LateActionId = "late-action";

	[Test]
	public async Task An_action_announced_after_registration_is_offered_and_runs()
	{
		var plugin = new LateActionsIntegration();
		await ConnectAsTheSdkDeclaresAsync([Handler(plugin)]);

		plugin.Add(new TestAction(LateActionId));
		await AnnounceAsync(CapabilityKinds.Actions);

		var integration = Integration();
		var result = await integration.Actions.Single(action => action.Id == LateActionId)
			.CreateExecutor()
			.ExecuteAsync(new ActionExecutionContext { Parameters = new Dictionary<string, object>() });

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(ProvidedCapabilityCatalog.For(integration).Select(capability => capability.Kind),
				Does.Contain(CapabilityKinds.Actions));
		});
	}

	[Test]
	public async Task An_action_announced_while_the_plugin_is_still_registering_is_offered()
	{
		var plugin = new LateActionsIntegration();
		var events = new BlockingEventsHandler(plugin);

		await ConnectAsTheSdkDeclaresAsync([Handler(plugin), events],
			async () =>
			{
				await events.Describing.Task.WaitAsync(TimeSpan.FromSeconds(10));
				plugin.Add(new TestAction(LateActionId));
				await SendStateUpdateFromPluginAsync(CapabilityKinds.Actions);
				events.Release.SetResult();
			});

		await WaitForAsync(() => Integration().Actions.Any(action => action.Id == LateActionId),
			"an announcement during registration must not be lost");

		Assert.That(SnapshotStore.GetSnapshot(PluginId).AcceptedKinds, Does.Contain(CapabilityKinds.Actions));
	}

	[Test]
	public async Task Announced_actions_stay_offered_when_the_same_session_registers_again()
	{
		var plugin = new LateActionsIntegration();
		await ConnectAsTheSdkDeclaresAsync([Handler(plugin)]);
		plugin.Add(new TestAction(LateActionId));
		await AnnounceAsync(CapabilityKinds.Actions);

		Assert.That(await Registrar.RegisterAsync(PluginId, CancellationToken.None), Is.True);

		Assert.That(Integration().Actions.Select(action => action.Id),
			Does.Contain(LateActionId),
			"a resumed session sends no new announcement");
	}

	[Test]
	public async Task A_new_session_without_actions_no_longer_offers_the_previous_sessions_action()
	{
		var first = new LateActionsIntegration();
		await ConnectAsTheSdkDeclaresAsync([Handler(first), EventsHandler(first)]);
		first.Add(new TestAction(LateActionId));
		await AnnounceAsync(CapabilityKinds.Actions);
		Assert.That(Integration().Actions.Select(action => action.Id), Does.Contain(LateActionId));

		var second = new LateActionsIntegration();
		await ConnectAsTheSdkDeclaresAsync([Handler(second), EventsHandler(second)]);
		var afterReconnect = Integration().Actions.Count;

		await AnnounceAsync(CapabilityKinds.Events);

		Assert.Multiple(() =>
		{
			Assert.That(afterReconnect, Is.Zero);
			Assert.That(Integration().Actions, Is.Empty);
			Assert.That(SnapshotStore.GetSnapshot(PluginId).Actions, Is.Empty);
		});
	}

	[Test]
	public async Task A_plugin_that_announces_without_any_action_does_not_offer_actions()
	{
		await ConnectAsTheSdkDeclaresAsync([Handler(new LateActionsIntegration())]);

		await AnnounceAsync(CapabilityKinds.Actions);

		Assert.Multiple(() =>
		{
			Assert.That(Integration().Actions, Is.Empty);
			Assert.That(SnapshotStore.GetSnapshot(PluginId).AcceptedKinds, Does.Not.Contain(CapabilityKinds.Actions));
		});
	}

	[Test]
	public async Task Actions_rejected_at_negotiation_stay_unavailable_after_an_announcement()
	{
		var plugin = new LateActionsIntegration();
		DeclaredCapability unsupported = new()
		{
			Kind = CapabilityKinds.Actions,
			LocalId = "future-action",
			VersionRange = new CapabilityVersionRange { Minimum = 99, Maximum = 99 }
		};
		Assert.That(CapabilityVersionNegotiator.Negotiate(unsupported.Kind, unsupported.VersionRange).Accepted,
			Is.False);

		await ConnectAsync([Handler(plugin)], [unsupported], []);

		plugin.Add(new TestAction(LateActionId));
		await AnnounceAsync(CapabilityKinds.Actions);

		Assert.That(Integration().Actions, Is.Empty);
	}

	private IIntegration Integration()
	{
		return IntegrationRegistry.Integrations.Single(integration
			=> string.Equals(integration.Id, PluginId, StringComparison.Ordinal));
	}

	private async Task AnnounceAsync(string kind)
	{
		var handled = Link.StateUpdatesHandled;
		await SendStateUpdateFromPluginAsync(kind);
		await WaitForAsync(() => Link.StateUpdatesHandled > handled,
			"the host never received the state.update");
		await Link.LastStateUpdate;
	}

	private static ActionsCapabilityHandler Handler(IPluginIntegration plugin)
	{
		return new ActionsCapabilityHandler([plugin]);
	}

	private static EventsCapabilityHandler EventsHandler(IPluginIntegration plugin)
	{
		return new EventsCapabilityHandler([plugin], TestMetadata.Default);
	}

	private sealed class LateActionsIntegration : IPluginIntegration, IEventProvider
	{
		private readonly List<IActionDefinition> _actions = [];

		public IReadOnlyList<IActionDefinition> Actions => [.. _actions];

		public IReadOnlyList<EventDefinition> EventDefinitions { get; } =
		[
			new()
				{ Id = "tick", Name = "Tick" }
		];

		public void Add(IActionDefinition action)
		{
			_actions.Add(action);
		}

		public Task InitializeAsync(IIntegrationContext context)
		{
			return Task.CompletedTask;
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}
	}

	private sealed class BlockingEventsHandler(IPluginIntegration plugin) : ICapabilityHandler
	{
		private readonly EventsCapabilityHandler _inner = EventsHandler(plugin);

		public TaskCompletionSource Describing { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public string Kind => CapabilityKinds.Events;

		public IReadOnlyList<DeclaredCapability> DeclareCapabilities()
		{
			return _inner.DeclareCapabilities();
		}

		public async Task<CapabilityInvocationResult> InvokeAsync(
			CapabilityInvocation invocation,
			CancellationToken cancellationToken)
		{
			Describing.TrySetResult();
			await Release.Task.WaitAsync(cancellationToken);
			return await _inner.InvokeAsync(invocation, cancellationToken);
		}
	}
}
