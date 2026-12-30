using System.Text.Json;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.GamePerformance;
using MacroDeckHost.Integrations.GamePerformance.Native;
using MacroDeckHost.Integrations.GamePerformance.State;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.GamePerformance;

[TestFixture]
internal sealed class GamePerformanceIntegrationTests
{
	[Test]
	public async Task A_collector_that_starts_shows_no_issue()
	{
		var rig = new GamePerformanceRig(PresentSourceStart.Started);
		await rig.StartAsync();

		Assert.That(await rig.Integration.GetIssuesAsync(), Is.Empty);
		await rig.Integration.ShutdownAsync();
	}

	[Test]
	public async Task Missing_permission_offers_to_grant_access()
	{
		var rig = new GamePerformanceRig(PresentSourceStart.AccessDenied);
		await rig.StartAsync();

		var issues = await rig.Integration.GetIssuesAsync();

		Assert.That(issues.Select(issue => issue.Id),
			Is.EqualTo(new[] { GamePerformanceIntegration.PermissionMissingIssueId }));
		await rig.Integration.ShutdownAsync();
	}

	[Test]
	public async Task Granting_access_asks_to_sign_out_until_the_collector_starts()
	{
		var rig = new GamePerformanceRig(PresentSourceStart.AccessDenied);
		await rig.StartAsync();

		var resolution = await rig.Integration.ResolveIssueAsync(GamePerformanceIntegration.PermissionMissingIssueId);
		var issues = await rig.Integration.GetIssuesAsync();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(resolution.Success, Is.True);
			Assert.That(rig.Permission.Grants, Is.EqualTo(1));
			Assert.That(issues.Select(issue => issue.Id),
				Is.EqualTo(new[] { GamePerformanceIntegration.SignOutPendingIssueId }));
			Assert.That((await rig.Integration.ResolveIssueAsync(GamePerformanceIntegration.SignOutPendingIssueId))
				.Success,
				Is.False);
		});
		await rig.Integration.ShutdownAsync();
	}

	[Test]
	public async Task A_declined_administrator_prompt_keeps_the_permission_issue()
	{
		var rig = new GamePerformanceRig(PresentSourceStart.AccessDenied);
		rig.Permission.Grant = PermissionGrant.Declined;
		await rig.StartAsync();

		var resolution = await rig.Integration.ResolveIssueAsync(GamePerformanceIntegration.PermissionMissingIssueId);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(resolution.Success, Is.False);
			Assert.That((await rig.Integration.GetIssuesAsync()).Select(issue => issue.Id),
				Is.EqualTo(new[] { GamePerformanceIntegration.PermissionMissingIssueId }));
		});
		await rig.Integration.ShutdownAsync();
	}

	[Test]
	public async Task A_member_whose_sign_in_predates_the_grant_is_asked_to_sign_out()
	{
		var rig = new GamePerformanceRig(PresentSourceStart.AccessDenied);
		rig.Permission.Member = true;
		await rig.StartAsync();

		Assert.That((await rig.Integration.GetIssuesAsync()).Select(issue => issue.Id),
			Is.EqualTo(new[] { GamePerformanceIntegration.SignOutPendingIssueId }));
		await rig.Integration.ShutdownAsync();
	}

	[Test]
	public async Task Checking_again_clears_the_issue_once_the_collector_starts()
	{
		var rig = new GamePerformanceRig(PresentSourceStart.Failed, PresentSourceStart.Started);
		await rig.StartAsync();

		var before = await rig.Integration.GetIssuesAsync();
		var resolution = await rig.Integration.ResolveIssueAsync(GamePerformanceIntegration.UnavailableIssueId);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(before.Select(issue => issue.Id),
				Is.EqualTo(new[] { GamePerformanceIntegration.UnavailableIssueId }));
			Assert.That(resolution.Success, Is.True);
			Assert.That(await rig.Integration.GetIssuesAsync(), Is.Empty);
		});
		await rig.Integration.ShutdownAsync();
	}

	[Test]
	public async Task A_collector_that_stops_while_running_is_reported_and_restarted()
	{
		var rig = new GamePerformanceRig(PresentSourceStart.Started);
		await rig.StartAsync();

		rig.Source.IsRunning = false;
		var issues = await rig.Integration.GetIssuesAsync();
		var resolution = await rig.Integration.ResolveIssueAsync(GamePerformanceIntegration.UnavailableIssueId);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(issues.Select(issue => issue.Id),
				Is.EqualTo(new[] { GamePerformanceIntegration.UnavailableIssueId }));
			Assert.That(resolution.Success, Is.True);
			Assert.That(rig.Source.Starts, Is.EqualTo(2));
			Assert.That(await rig.Integration.GetIssuesAsync(), Is.Empty);
		});
		await rig.Integration.ShutdownAsync();
	}

	[Test]
	public async Task A_collector_that_stops_recovers_on_its_own()
	{
		var rig = new GamePerformanceRig(PresentSourceStart.Started);
		await rig.StartAsync();
		rig.Time.Advance(TimeSpan.FromHours(4));
		rig.Source.IsRunning = false;

		await rig.Integration.TickAsync(CancellationToken.None);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(rig.Source.IsRunning, Is.True);
			Assert.That(await rig.Integration.GetIssuesAsync(), Is.Empty);
		});
		await rig.Integration.ShutdownAsync();
	}

	[Test]
	public async Task A_collector_that_cannot_restart_is_reported_and_retried_at_intervals()
	{
		var rig = new GamePerformanceRig(PresentSourceStart.Started,
			PresentSourceStart.Failed,
			PresentSourceStart.Started);
		await rig.StartAsync();
		rig.Time.Advance(TimeSpan.FromHours(4));
		rig.Source.IsRunning = false;

		await rig.Integration.TickAsync(CancellationToken.None);
		await rig.Integration.TickAsync(CancellationToken.None);
		var startsBeforeRetry = rig.Source.Starts;
		var issues = await rig.Integration.GetIssuesAsync();
		rig.Time.Advance(GamePerformanceIntegration.CollectorRetry);
		await rig.Integration.TickAsync(CancellationToken.None);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(startsBeforeRetry, Is.EqualTo(2));
			Assert.That(issues.Select(issue => issue.Id),
				Is.EqualTo(new[] { GamePerformanceIntegration.UnavailableIssueId }));
			Assert.That(rig.Source.IsRunning, Is.True);
			Assert.That(await rig.Integration.GetIssuesAsync(), Is.Empty);
		});
		await rig.Integration.ShutdownAsync();
	}

	[Test]
	public async Task Missing_permission_is_not_retried_without_the_user()
	{
		var rig = new GamePerformanceRig(PresentSourceStart.AccessDenied);
		await rig.StartAsync();
		rig.Time.Advance(TimeSpan.FromHours(4));

		await rig.Integration.TickAsync(CancellationToken.None);

		Assert.That(rig.Source.Starts, Is.EqualTo(1));
		await rig.Integration.ShutdownAsync();
	}

	[Test]
	public async Task Without_a_game_only_the_running_flag_has_a_value()
	{
		var rig = new GamePerformanceRig();
		await rig.StartAsync();
		await rig.Integration.TickAsync(CancellationToken.None);

		var running = await rig.Integration.ReadAsync(VariableDefinitionId.FromName("game_performance_is_running")!);
		var fps = await rig.Integration.ReadAsync(VariableDefinitionId.FromName("game_performance_fps")!);

		Assert.Multiple(() =>
		{
			Assert.That(running.Value, Is.EqualTo(false));
			Assert.That(fps, Is.EqualTo(VariableReading.Unavailable));
		});
		await rig.Integration.ShutdownAsync();
	}

	[Test]
	public async Task A_detected_game_publishes_its_frame_rate()
	{
		var rig = new GamePerformanceRig();
		await rig.StartAsync();
		rig.Processes.Start(100, "shooter");
		rig.Processes.Foreground = 100;
		rig.Present(100, 200, TimeSpan.FromMilliseconds(10));

		await rig.Integration.TickAsync(CancellationToken.None);
		var fps = await rig.Integration.ReadAsync(VariableDefinitionId.FromName("game_performance_fps")!);
		var name = await rig.Integration.ReadAsync(VariableDefinitionId.FromName("game_performance_game_name")!);

		Assert.Multiple(() =>
		{
			Assert.That(fps.Value, Is.EqualTo(100));
			Assert.That(name.Value, Is.EqualTo("shooter Game"));
		});
		await rig.Integration.ShutdownAsync();
	}

	[Test]
	public async Task Saved_detection_settings_apply_live_and_reopen_as_saved()
	{
		var rig = new GamePerformanceRig();
		await rig.StartAsync();
		var result = await rig.Integration.CreateConfigFlow()
			.SubmitAsync("settings",
				new Dictionary<string, object?>
				{
					["mode"] = "automatic", ["includeWindowed"] = true,
					["excludedPrograms"] = JsonSerializer.Serialize(new[] { "Chrome.exe", " ", "discord" })
				},
				NoOAuthConfigFlowContext.Instance,
				CancellationToken.None);
		rig.Processes.Start(100, "chrome");
		rig.Processes.Foreground = 100;
		rig.Present(100, 200, TimeSpan.FromMilliseconds(10));
		await rig.Integration.TickAsync(CancellationToken.None);
		var ignored = await rig.Integration.ReadAsync(VariableDefinitionId.FromName("game_performance_is_running")!);
		rig.Processes.Start(200, "javaw", false);
		rig.Processes.Foreground = 200;
		rig.Present(200, 200, TimeSpan.FromMilliseconds(10));
		await rig.Integration.TickAsync(CancellationToken.None);
		var windowed = await rig.Integration.ReadAsync(VariableDefinitionId.FromName("game_performance_game_name")!);
		var reopened = await rig.Integration.CreateConfigFlow()
			.StartAsync(NoOAuthConfigFlowContext.Instance, CancellationToken.None);

		var fields = reopened.NextStep!.Fields.ToDictionary(field => field.Name, field => field.DefaultValue);
		Assert.Multiple(() =>
		{
			Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Complete));
			Assert.That(ignored.Value, Is.EqualTo(false));
			Assert.That(windowed.Value, Is.EqualTo("javaw Game"));
			Assert.That(fields["includeWindowed"], Is.EqualTo(true));
			Assert.That(fields["excludedPrograms"], Is.EqualTo(new[] { "Chrome", "discord" }));
		});
		await rig.Integration.ShutdownAsync();
	}

	[Test]
	public async Task The_graphs_use_two_shared_history_windows_while_enabled()
	{
		var rig = new GamePerformanceRig();
		await rig.StartAsync();

		await rig.Integration.TickAsync(CancellationToken.None);
		await rig.Integration.TickAsync(CancellationToken.None);
		var open = rig.Context.OwnVariables.OpenWindows;
		await rig.Integration.ShutdownAsync();

		Assert.Multiple(() =>
		{
			Assert.That(open,
				Is.EquivalentTo(new[]
				{
					("game_performance_fps", GamePerformanceHub.HistoryCapacity),
					("game_performance_frame_time_max_ms", GamePerformanceHub.HistoryCapacity)
				}));
			Assert.That(rig.Context.OwnVariables.OpenWindows, Is.Empty);
		});
	}
}
