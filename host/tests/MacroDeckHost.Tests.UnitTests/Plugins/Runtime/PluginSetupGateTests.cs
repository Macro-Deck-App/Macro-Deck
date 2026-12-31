using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Plugins.Capabilities;
using MacroDeckHost.Application.Plugins.Runtime;
using MacroDeckHost.Tests.UnitTests.Integrations;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Tests.UnitTests.Plugins.Runtime;

[TestFixture]
internal sealed class PluginSetupGateTests
{
	private const string PluginId = "com.example.plugin";

	private static readonly TimeSpan _promptly = TimeSpan.FromSeconds(5);

	private IntegrationRegistry _integrations = null!;
	private PluginSetupHolds _holds = null!;
	private FakePluginSupervisor _supervisor = null!;
	private SwitchableConnections _connections = null!;
	private PluginSetupGate _gate = null!;

	[SetUp]
	public void SetUp()
	{
		var scopeFactory = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
		_integrations = new IntegrationRegistry(scopeFactory,
			new IntegrationLifecycleTests.FakeIntegrationStateStore(),
			Serilog.Core.Logger.None);
		_holds = new PluginSetupHolds(TimeProvider.System);
		_supervisor = new FakePluginSupervisor();
		_connections = new SwitchableConnections();
		_gate = new PluginSetupGate(_integrations, _holds, _supervisor, _connections, TimeProvider.System);
	}

	[Test]
	public async Task A_setup_of_a_switched_off_plugin_waits_until_the_launched_plugin_has_registered()
	{
		await RegisterSwitchedOffPluginAsync();
		Supervised(PluginRuntimeState.Stopped, true);

		var hold = _gate.HoldAsync(PluginId, CancellationToken.None);
		var heldWhileWaiting = _holds.IsHeld(PluginId);
		_connections.Connected = true;
		await Task.Delay(TimeSpan.FromMilliseconds(500));
		var completedOnTheSocketAlone = hold.IsCompleted;

		await _integrations.RegisterAsync(StubIntegration.Create(PluginId), IntegrationOrigin.Plugin);
		var held = await hold.WaitAsync(_promptly);

		Assert.Multiple(() =>
		{
			Assert.That(heldWhileWaiting, Is.True, "the hold is what lets the supervisor launch the plugin");
			Assert.That(completedOnTheSocketAlone,
				Is.False,
				"a connected socket has not declared the plugin's config flow yet");
			Assert.That(held, Is.Not.Null);
			Assert.That(_holds.IsHeld(PluginId), Is.True);
		});
	}

	[TestCase(PluginRuntimeState.Stopped, false)]
	[TestCase(PluginRuntimeState.Failed, true)]
	public async Task A_setup_does_not_wait_for_a_plugin_that_nothing_is_going_to_launch(
		PluginRuntimeState state,
		bool desiredStarted)
	{
		await RegisterSwitchedOffPluginAsync();
		Supervised(state, desiredStarted);

		var held = await _gate.HoldAsync(PluginId, CancellationToken.None).WaitAsync(_promptly);

		Assert.Multiple(() =>
		{
			Assert.That(held, Is.Not.Null);
			Assert.That(_holds.IsHeld(PluginId), Is.True);
		});
	}

	[Test]
	public async Task A_setup_of_a_plugin_that_is_already_connected_does_not_wait()
	{
		await RegisterSwitchedOffPluginAsync();
		Supervised(PluginRuntimeState.Running, true);
		_connections.Connected = true;

		var held = await _gate.HoldAsync(PluginId, CancellationToken.None).WaitAsync(_promptly);

		Assert.Multiple(() =>
		{
			Assert.That(held, Is.Not.Null);
			Assert.That(_holds.IsHeld(PluginId), Is.True);
		});
	}

	[Test]
	public async Task A_plugin_that_is_switched_on_or_was_never_switched_takes_no_hold()
	{
		const string switchedOn = "com.example.switched-on";
		await _integrations.RegisterAsync(StubIntegration.Create(PluginId), IntegrationOrigin.Plugin);
		await _integrations.RegisterAsync(StubIntegration.Create(switchedOn), IntegrationOrigin.Plugin);
		_integrations.SetEnabled(switchedOn, true);
		Supervised(PluginRuntimeState.Stopped, true);

		var neverSwitched = await _gate.HoldAsync(PluginId, CancellationToken.None).WaitAsync(_promptly);
		var enabled = await _gate.HoldAsync(switchedOn, CancellationToken.None).WaitAsync(_promptly);

		Assert.Multiple(() =>
		{
			Assert.That(neverSwitched, Is.Null);
			Assert.That(enabled, Is.Null);
			Assert.That(_holds.IsHeld(PluginId), Is.False);
			Assert.That(_holds.IsHeld(switchedOn), Is.False);
		});
	}

	[Test]
	public async Task A_built_in_integration_takes_no_hold()
	{
		await _integrations.RegisterAsync(StubIntegration.Create("com.example.builtin"));
		_integrations.SetEnabled("com.example.builtin", false);

		var held = await _gate.HoldAsync("com.example.builtin", CancellationToken.None).WaitAsync(_promptly);
		var unknown = await _gate.HoldAsync("com.example.unknown", CancellationToken.None).WaitAsync(_promptly);

		Assert.Multiple(() =>
		{
			Assert.That(held, Is.Null);
			Assert.That(unknown, Is.Null);
			Assert.That(_holds.IsHeld("com.example.builtin"), Is.False);
			Assert.That(_holds.IsHeld("com.example.unknown"), Is.False);
		});
	}

	[Test]
	public async Task Releasing_ends_the_hold()
	{
		await RegisterSwitchedOffPluginAsync();
		var held = await _gate.HoldAsync(PluginId, CancellationToken.None).WaitAsync(_promptly);

		_gate.Release(PluginId, held!.Value);

		Assert.That(_holds.IsHeld(PluginId), Is.False);
	}

	[Test]
	public async Task A_setup_cancelled_while_waiting_for_the_plugin_leaves_no_hold_behind()
	{
		await RegisterSwitchedOffPluginAsync();
		Supervised(PluginRuntimeState.Stopped, true);
		using var cancellation = new CancellationTokenSource();

		var hold = _gate.HoldAsync(PluginId, cancellation.Token);
		await cancellation.CancelAsync();

		await Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(), async () => await hold.WaitAsync(_promptly));
		Assert.That(_holds.IsHeld(PluginId), Is.False);
	}

	private async Task RegisterSwitchedOffPluginAsync()
	{
		await _integrations.RegisterAsync(StubIntegration.Create(PluginId), IntegrationOrigin.Plugin);
		_integrations.SetEnabled(PluginId, false);
	}

	private void Supervised(PluginRuntimeState state, bool desiredStarted)
	{
		_supervisor.SnapshotToReturn.Add(new PluginRuntimeSnapshot
		{
			PluginId = PluginId,
			DisplayName = "Example",
			Version = "1.0.0",
			State = state,
			Health = PluginHealthState.Unknown,
			Managed = true,
			DesiredStarted = desiredStarted
		});
	}

	private sealed class SwitchableConnections : IRemotePluginConnectionState
	{
		public volatile bool Connected;

		public bool IsConnected(string pluginId)
		{
			return Connected;
		}
	}
}
