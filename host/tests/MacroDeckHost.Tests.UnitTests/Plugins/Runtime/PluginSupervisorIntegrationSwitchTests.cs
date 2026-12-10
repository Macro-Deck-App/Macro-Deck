using MacroDeck.Plugin.Packaging.Manifest;
using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Application.Plugins.Runtime;
using MacroDeckHost.Application.Plugins.Trust;
using MacroDeckHost.Infrastructure.Plugins;
using MacroDeckHost.Tests.UnitTests.Auth;
using MacroDeckHost.Tests.UnitTests.Plugins.Installation;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Tests.UnitTests.Plugins.Runtime;

[TestFixture]
internal sealed class PluginSupervisorIntegrationSwitchTests
{
	private const string PluginId = "com.example.plugin";
	private const string Version = "1.0.0";

	private ManualTimeProvider _time = null!;
	private FakePluginInstallationCatalog _catalog = null!;
	private FakePluginRuntimeStateStore _stateStore = null!;
	private FakePluginProcessLauncher _launcher = null!;
	private PluginSessionRegistry _sessionRegistry = null!;
	private SwitchableRunPolicy _policy = null!;
	private PluginSupervisorOptions _options = null!;

	[SetUp]
	public void SetUp()
	{
		_time = new ManualTimeProvider();
		_catalog = new FakePluginInstallationCatalog();
		_catalog.Plugins.Add(Installed());
		_stateStore = new FakePluginRuntimeStateStore();
		_launcher = new FakePluginProcessLauncher();
		_sessionRegistry = new PluginSessionRegistry(_time, Serilog.Core.Logger.None);
		_policy = new SwitchableRunPolicy();
		_options = new PluginSupervisorOptions
		{
			GracefulShutdownTimeout = TimeSpan.FromSeconds(10),
			StartupGrace = TimeSpan.FromSeconds(30),
			HealthPollInterval = TimeSpan.FromSeconds(15),
			HealthTimeout = TimeSpan.FromSeconds(2),
			UnhealthyThreshold = 3,
			StableRuntime = TimeSpan.FromMinutes(2),
			MaxRestarts = 3,
			RestartWindow = TimeSpan.FromMinutes(10),
			BootstrapOutputLines = 100,
			BootstrapOutputBytes = 16 * 1024
		};
	}

	[Test]
	public async Task A_plugin_set_to_start_is_not_launched_while_its_integration_is_switched_off()
	{
		_stateStore.States[PluginId] = true;
		_policy.MayRunPlugin = false;
		var supervisor = CreateSupervisor();

		await supervisor.Reconcile();
		_time.Advance(TimeSpan.FromMinutes(5));
		await supervisor.Reconcile();

		Assert.Multiple(() =>
		{
			Assert.That(_launcher.Requests, Is.Empty);
			Assert.That(_stateStore.States[PluginId], Is.True);
		});
	}

	[Test]
	public async Task A_running_plugin_is_stopped_once_its_integration_is_switched_off()
	{
		var supervisor = CreateSupervisor();
		var process = await StartRunning(supervisor);

		await SwitchOff(supervisor, process);
		await supervisor.Reconcile();
		var snapshot = Snapshot(supervisor);

		Assert.Multiple(() =>
		{
			Assert.That(process.HasExited, Is.True);
			Assert.That(snapshot.State, Is.EqualTo(PluginRuntimeState.Stopped));
			Assert.That(snapshot.LastStopReason, Is.EqualTo(PluginStopReason.IntegrationSwitchedOff));
			Assert.That(snapshot.RestartCount, Is.EqualTo(0));
			Assert.That(_launcher.Requests, Has.Count.EqualTo(1));
			Assert.That(_stateStore.States[PluginId], Is.True, "switching off never writes the desired state");
		});
	}

	[Test]
	public async Task A_plugin_that_ignores_the_stop_is_killed_after_its_shutdown_budget()
	{
		var supervisor = CreateSupervisor();
		var process = await StartRunning(supervisor);

		_policy.MayRunPlugin = false;
		await supervisor.Reconcile();
		_time.Advance(_options.GracefulShutdownTimeout + TimeSpan.FromSeconds(1));
		await WaitUntil(() => Snapshot(supervisor).State == PluginRuntimeState.Stopped);

		Assert.Multiple(() =>
		{
			Assert.That(process.KillTreeCallCount, Is.EqualTo(1));
			Assert.That(Snapshot(supervisor).LastStopReason, Is.EqualTo(PluginStopReason.IntegrationSwitchedOff));
		});
	}

	[Test]
	public async Task Switching_the_integration_on_again_relaunches_the_plugin()
	{
		var supervisor = CreateSupervisor();
		var process = await StartRunning(supervisor);
		await SwitchOff(supervisor, process);

		await SwitchOn(supervisor);

		Assert.Multiple(() =>
		{
			Assert.That(_launcher.Requests, Has.Count.EqualTo(2));
			Assert.That(Snapshot(supervisor).State, Is.EqualTo(PluginRuntimeState.Running));
		});
	}

	[Test]
	public async Task A_start_by_hand_is_refused_while_the_integration_is_switched_off()
	{
		_policy.MayRunPlugin = false;
		var supervisor = CreateSupervisor();

		var start = await supervisor.Start(PluginId);
		var restart = await supervisor.Restart(PluginId);

		Assert.Multiple(() =>
		{
			Assert.That(start.Success, Is.False);
			Assert.That(start.Error, Is.EqualTo(PluginSupervisorError.IntegrationSwitchedOff));
			Assert.That(restart.Error, Is.EqualTo(PluginSupervisorError.IntegrationSwitchedOff));
			Assert.That(_launcher.Requests, Is.Empty);
		});
	}

	[Test]
	public async Task A_start_refused_while_switched_off_happens_once_the_integration_is_switched_on()
	{
		_policy.MayRunPlugin = false;
		var supervisor = CreateSupervisor();
		var hadDesiredStateBefore = _stateStore.States.ContainsKey(PluginId);

		await supervisor.Start(PluginId);
		var desiredWhileOff = _stateStore.States.GetValueOrDefault(PluginId);
		await supervisor.Reconcile();
		var launchesWhileOff = _launcher.Requests.Count;
		await SwitchOn(supervisor);

		Assert.Multiple(() =>
		{
			Assert.That(hadDesiredStateBefore, Is.False, "precondition: a freshly installed plugin");
			Assert.That(desiredWhileOff, Is.True, "the refused start is deferred, not dropped");
			Assert.That(launchesWhileOff, Is.Zero);
			Assert.That(_launcher.Requests, Has.Count.EqualTo(1));
			Assert.That(Snapshot(supervisor).State, Is.EqualTo(PluginRuntimeState.Running));
		});
	}

	[Test]
	public async Task Switching_off_and_on_more_often_than_the_restart_budget_never_fails_the_plugin()
	{
		var supervisor = CreateSupervisor();
		var process = await StartRunning(supervisor);

		for (var cycle = 1; cycle <= _options.MaxRestarts + 2; cycle++)
		{
			await SwitchOff(supervisor, process);
			await SwitchOn(supervisor);

			var snapshot = Snapshot(supervisor);
			Assert.Multiple(() =>
			{
				Assert.That(snapshot.State, Is.EqualTo(PluginRuntimeState.Running), $"cycle {cycle}");
				Assert.That(snapshot.RestartCount, Is.EqualTo(0), $"cycle {cycle}");
				Assert.That(_launcher.Requests, Has.Count.EqualTo(cycle + 1), $"cycle {cycle}");
			});

			process = _launcher.StartedProcesses[^1];
		}
	}

	[Test]
	public async Task A_crashed_plugin_waiting_to_restart_is_not_relaunched_while_switched_off()
	{
		var supervisor = CreateSupervisor();
		var process = await StartRunning(supervisor);
		process.CompleteExit(-1);
		await WaitUntil(() => Snapshot(supervisor).State == PluginRuntimeState.Backoff);

		_policy.MayRunPlugin = false;
		_time.Advance(TimeSpan.FromMinutes(5));
		await supervisor.Reconcile();
		_time.Advance(TimeSpan.FromMinutes(5));
		await supervisor.Reconcile();
		var snapshot = Snapshot(supervisor);

		Assert.Multiple(() =>
		{
			Assert.That(_launcher.Requests, Has.Count.EqualTo(1));
			Assert.That(snapshot.State, Is.EqualTo(PluginRuntimeState.Stopped));
			Assert.That(snapshot.NextRestartAt, Is.Null);
		});
	}

	[Test]
	public async Task A_plugin_whose_integration_was_never_switched_off_is_launched_and_keeps_running()
	{
		_stateStore.States[PluginId] = true;
		var supervisor = CreateSupervisor();

		await supervisor.Reconcile();
		await supervisor.Reconcile();
		_time.Advance(_options.HealthPollInterval + TimeSpan.FromSeconds(1));
		await supervisor.Reconcile();
		var snapshot = Snapshot(supervisor);

		Assert.Multiple(() =>
		{
			Assert.That(_launcher.Requests, Has.Count.EqualTo(1));
			Assert.That(_launcher.StartedProcesses.Single().HasExited, Is.False);
			Assert.That(snapshot.State, Is.EqualTo(PluginRuntimeState.Running));
			Assert.That(snapshot.LastStopReason, Is.EqualTo(PluginStopReason.None));
		});
	}

	private async Task<FakePluginProcess> StartRunning(PluginSupervisor supervisor)
	{
		var result = await supervisor.Start(PluginId);
		Assert.That(result.Success, Is.True, result.Message);
		await supervisor.Reconcile();
		Assert.That(Snapshot(supervisor).State, Is.EqualTo(PluginRuntimeState.Running), "precondition: running");
		return _launcher.StartedProcesses[^1];
	}

	private async Task SwitchOff(PluginSupervisor supervisor, FakePluginProcess process)
	{
		_policy.MayRunPlugin = false;
		await supervisor.Reconcile();
		process.CompleteExit(0);
		await WaitUntil(() => Snapshot(supervisor).State == PluginRuntimeState.Stopped);
	}

	private async Task SwitchOn(PluginSupervisor supervisor)
	{
		_policy.MayRunPlugin = true;
		_time.Advance(_options.HealthPollInterval + TimeSpan.FromSeconds(1));
		await supervisor.Reconcile();
		await supervisor.Reconcile();
	}

	private static PluginRuntimeSnapshot Snapshot(PluginSupervisor supervisor)
	{
		return supervisor.Snapshot().Single(snapshot => snapshot.PluginId == PluginId);
	}

	private static async Task WaitUntil(Func<bool> condition)
	{
		var deadline = DateTime.UtcNow.AddSeconds(10);
		while (!condition())
		{
			if (DateTime.UtcNow >= deadline)
			{
				Assert.Fail("The expected supervisor state was never reached.");
			}

			await Task.Delay(10);
		}
	}

	private PluginSupervisor CreateSupervisor()
	{
		var services = new ServiceCollection()
			.AddSingleton<Mediator.IMediator>(new RecordingMediator())
			.AddSingleton<IPluginTrustRecordRepository, InMemoryPluginTrustRecordRepository>()
			.AddSingleton<IPluginTrustBaseline, FakePluginTrustBaseline>()
			.BuildServiceProvider();

		var listenerState = new HostListenerState(PublicEndpointSet.HttpOnly(50000), false);
		listenerState.SetLoopbackPort(50001);

		return new PluginSupervisor(new FakePluginManifestReader { Default = Manifest() },
			_catalog,
			_stateStore,
			new FakePluginProcessJournal(),
			_launcher,
			new FakeDotnetMuxerLocator(),
			new FakePluginHealthProbe(),
			_sessionRegistry,
			new PluginLaunchTokenService(_time, _sessionRegistry),
			listenerState,
			new FakePluginTrustEvaluator(),
			new PluginTakeoverRegistry(),
			services.GetRequiredService<IServiceScopeFactory>(),
			_time,
			_options,
			Serilog.Core.Logger.None,
			null,
			null,
			_policy);
	}

	private static PluginManifestReadResult Manifest()
	{
		return PluginManifestReadResult.Ok(new PluginManifest
		{
			ManifestVersion = 1,
			Id = PluginId,
			Name = "Example",
			Version = Version,
			Entrypoints = new Dictionary<string, PluginEntrypoint>
			{
				[PluginRuntimeIdentifiers.Current] = new() { Executable = "app" }
			},
			Shutdown = new PluginShutdownSettings { GracefulTimeoutSeconds = 10 }
		});
	}

	private static InstalledPlugin Installed()
	{
		var directory = Path.Combine(Path.GetTempPath(), "md-plugins-fake", PluginId);
		var version = new InstalledPluginVersion
		{
			Version = Version,
			VersionDirectory = Path.Combine(directory, "versions", Version),
			ManifestPath = Path.Combine(directory, "versions", Version, "manifest.json")
		};

		return new InstalledPlugin
		{
			PluginId = PluginId,
			PluginDirectory = directory,
			Versions = [version],
			ActiveVersion = version
		};
	}

	private sealed class SwitchableRunPolicy : IPluginRunPolicy
	{
		public bool MayRunPlugin { get; set; } = true;

		public bool MayRun(string pluginId)
		{
			return MayRunPlugin;
		}
	}
}
