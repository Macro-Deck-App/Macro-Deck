using MacroDeck.Localization;
using MacroDeckHost.Api.Controllers;
using MacroDeckHost.Application.Plugins.Runtime;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Tests.UnitTests.Plugins.Runtime;

[TestFixture]
internal sealed class PluginRuntimeControllerTests
{
	[Test]
	public void GetAll_projects_snapshots_to_lower_case_wire_strings()
	{
		var supervisor = new FakePluginSupervisor();
		supervisor.SnapshotToReturn.Add(new PluginRuntimeSnapshot
		{
			PluginId = "com.example.plugin",
			DisplayName = "Example",
			Version = "1.0.0",
			State = PluginRuntimeState.Running,
			Health = PluginHealthState.Degraded,
			Managed = true,
			LastStopReason = PluginStopReason.Crash
		});

		var controller = new PluginRuntimeController(supervisor);

		var response = controller.GetAll();

		Assert.That(response.Plugins, Has.Count.EqualTo(1));
		var body = response.Plugins[0];
		Assert.Multiple(() =>
		{
			Assert.That(body.State, Is.EqualTo("running"));
			Assert.That(body.Health, Is.EqualTo("degraded"));
			Assert.That(body.LastStopReason, Is.EqualTo("crash"));
			Assert.That(body.Managed, Is.True);
		});
	}

	[Test]
	public void A_plugin_stopped_for_a_takeover_reports_it_on_the_wire()
	{
		var supervisor = new FakePluginSupervisor();
		supervisor.SnapshotToReturn.Add(new PluginRuntimeSnapshot
		{
			PluginId = "com.example.plugin",
			DisplayName = "Example",
			Version = "1.0.0",
			State = PluginRuntimeState.Stopped,
			Health = PluginHealthState.Unknown,
			Managed = true,
			LastStopReason = PluginStopReason.DevelopmentTakeover,
			TakenOverByDevelopmentBuild = true
		});

		var body = new PluginRuntimeController(supervisor).GetAll().Plugins.Single();

		Assert.Multiple(() =>
		{
			Assert.That(body.LastStopReason, Is.EqualTo("development_takeover"));
			Assert.That(body.TakenOverByDevelopmentBuild, Is.True);
		});
	}

	[Test]
	public void A_plugin_stopped_because_its_integration_is_switched_off_reports_it_on_the_wire()
	{
		var supervisor = new FakePluginSupervisor();
		supervisor.SnapshotToReturn.Add(new PluginRuntimeSnapshot
		{
			PluginId = "com.example.plugin",
			DisplayName = "Example",
			Version = "1.0.0",
			State = PluginRuntimeState.Stopped,
			Health = PluginHealthState.Unknown,
			Managed = true,
			LastStopReason = PluginStopReason.IntegrationSwitchedOff
		});

		var body = new PluginRuntimeController(supervisor).GetAll().Plugins.Single();

		Assert.That(body.LastStopReason, Is.EqualTo("integration_switched_off"));
	}

	[TestCase(PluginSupervisorError.NotInstalled, "not_installed")]
	[TestCase(PluginSupervisorError.ManifestInvalid, "manifest_invalid")]
	[TestCase(PluginSupervisorError.NoEntrypointForRuntime, "no_entrypoint")]
	[TestCase(PluginSupervisorError.AlreadyRunning, "already_running")]
	[TestCase(PluginSupervisorError.NotRunning, "not_running")]
	[TestCase(PluginSupervisorError.SelfRegistering, "self_registering")]
	[TestCase(PluginSupervisorError.LaunchFailed, "launch_failed")]
	[TestCase(PluginSupervisorError.TakenOverByDevelopmentBuild, "taken_over_by_development_build")]
	[TestCase(PluginSupervisorError.IntegrationSwitchedOff, "integration_switched_off")]
	public async Task Start_maps_every_supervisor_error_to_the_matching_transport_error_code(
		PluginSupervisorError error,
		string expectedCode)
	{
		var supervisor = new FakePluginSupervisor
		{
			StartResults =
			{
				["com.example.plugin"] = PluginSupervisorResult.Fail(error, "detail")
			}
		};
		var controller = new PluginRuntimeController(supervisor);

		var response = await controller.Start("com.example.plugin", CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(response.Success, Is.False);
			Assert.That(response.Error!.Code, Is.EqualTo(expectedCode));
		});
	}

	[Test]
	public async Task A_start_refused_for_host_shutdown_reports_a_localized_message()
	{
		var supervisor = new FakePluginSupervisor
		{
			StartResults =
			{
				["com.example.plugin"] = PluginSupervisorResult.Fail(PluginSupervisorError.HostShuttingDown)
			}
		};
		var controller = new PluginRuntimeController(supervisor);

		var response = await controller.Start("com.example.plugin", CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(response.Error!.Code, Is.EqualTo("failed"));
			Assert.That(response.Error!.Message.ToString(),
				Is.EqualTo(((LocalizedText)AppStrings.Errors.Plugins.HostShuttingDown()).ToString()));
		});
	}

	[Test]
	public async Task A_start_refused_because_the_host_is_not_ready_is_retryable_and_localized()
	{
		var supervisor = new FakePluginSupervisor
		{
			StartResults =
			{
				["com.example.plugin"] = PluginSupervisorResult.Fail(PluginSupervisorError.HostNotReady)
			}
		};
		var controller = new PluginRuntimeController(supervisor);

		var response = await controller.Start("com.example.plugin", CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(response.Error!.Code, Is.EqualTo("host_not_ready"));
			Assert.That(response.Error!.Message.ToString(),
				Is.EqualTo(((LocalizedText)AppStrings.Errors.Plugins.HostNotReady()).ToString()));
		});
	}

	[Test]
	public void A_plugin_that_would_start_on_its_own_reports_it_on_the_wire()
	{
		var supervisor = new FakePluginSupervisor();
		supervisor.SnapshotToReturn.Add(new PluginRuntimeSnapshot
		{
			PluginId = "com.example.plugin",
			DisplayName = "Example",
			Version = "1.0.0",
			State = PluginRuntimeState.Stopped,
			Health = PluginHealthState.Unknown,
			Managed = true,
			DesiredStarted = true
		});

		var response = new PluginRuntimeController(supervisor).GetAll();

		Assert.That(response.Plugins[0].DesiredStarted, Is.True);
	}

	[Test]
	public async Task Stop_always_requests_UserRequested_never_an_internal_reason()
	{
		var supervisor = new FakePluginSupervisor();
		var controller = new PluginRuntimeController(supervisor);

		await controller.Stop("com.example.plugin", CancellationToken.None);

		Assert.That(supervisor.StopCalls, Has.Count.EqualTo(1));
		Assert.That(supervisor.StopCalls[0].Reason, Is.EqualTo(PluginStopReason.UserRequested));
	}

	[Test]
	public async Task Restart_delegates_to_the_supervisor_and_reports_success()
	{
		var supervisor = new FakePluginSupervisor();
		var controller = new PluginRuntimeController(supervisor);

		var response = await controller.Restart("com.example.plugin", CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(response.Success, Is.True);
			Assert.That(supervisor.RestartCalls, Has.Count.EqualTo(1));
			Assert.That(supervisor.RestartCalls[0], Is.EqualTo("com.example.plugin"));
		});
	}
}
