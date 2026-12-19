using MacroDeckHost.Infrastructure.Adb;

namespace MacroDeckHost.Tests.UnitTests.Adb;

public class AdbManagerTunnelRebuildTests
{
	private const string Serial = "R58M12ABCDE";

	private const string DaemonStartedOutput =
		"* daemon not running; starting now at tcp:5037\n* daemon started successfully\n";

	[Test]
	public async Task A_connected_device_is_not_asked_about_its_tunnel_again_while_nothing_changes()
	{
		using var harness = new AdbManagerHarness();
		var devices = new ScriptedDevices(harness);
		await harness.Manager.RefreshNowAsync(CancellationToken.None);
		harness.Runner.Invocations.Clear();

		for (var pass = 0; pass < 20; pass++)
		{
			harness.TimeProvider.Advance(TimeSpan.FromSeconds(3));
			await harness.Manager.RefreshNowAsync(CancellationToken.None);
		}

		Assert.Multiple(() =>
		{
			Assert.That(harness.Runner.Invocations.Any(argv => argv.Contains("reverse")), Is.False);
			Assert.That(devices.ListCalls, Is.EqualTo(21));
		});
	}

	[Test]
	public async Task A_tunnel_lost_with_a_rebuilt_transport_is_created_again()
	{
		using var harness = new AdbManagerHarness();
		var devices = new ScriptedDevices(harness);
		await harness.Manager.RefreshNowAsync(CancellationToken.None);
		harness.Runner.Invocations.Clear();

		devices.TransportId = "2";
		harness.TimeProvider.Advance(TimeSpan.FromSeconds(3));
		await harness.Manager.RefreshNowAsync(CancellationToken.None);

		AssertTunnelCreatedAgain(harness);
	}

	[Test]
	public async Task A_tunnel_is_created_again_on_an_adb_server_that_just_started()
	{
		using var harness = new AdbManagerHarness();
		var devices = new ScriptedDevices(harness);
		await harness.Manager.RefreshNowAsync(CancellationToken.None);
		harness.Runner.Invocations.Clear();

		devices.StandardError = DaemonStartedOutput;
		await harness.Manager.RefreshNowAsync(CancellationToken.None);

		AssertTunnelCreatedAgain(harness);
	}

	[Test]
	public async Task A_tunnel_is_created_again_after_the_adb_server_was_unreachable()
	{
		using var harness = new AdbManagerHarness();
		var devices = new ScriptedDevices(harness);
		await harness.Manager.RefreshNowAsync(CancellationToken.None);
		harness.Runner.Invocations.Clear();

		devices.UnreachableOnce = true;
		await harness.Manager.RefreshNowAsync(CancellationToken.None);

		AssertTunnelCreatedAgain(harness);
	}

	[Test]
	public async Task A_tunnel_is_created_again_after_the_adb_server_was_restarted()
	{
		using var harness = new AdbManagerHarness();
		_ = new ScriptedDevices(harness);
		await harness.Manager.RefreshNowAsync(CancellationToken.None);
		harness.Runner.Invocations.Clear();

		await harness.Manager.RestartServerAsync(CancellationToken.None);

		AssertTunnelCreatedAgain(harness);
	}

	private static void AssertTunnelCreatedAgain(AdbManagerHarness harness)
	{
		Assert.Multiple(() =>
		{
			Assert.That(harness.Runner.Invocations.Count(argv => argv.Contains("--no-rebind")), Is.EqualTo(1));
			Assert.That(harness.Manager.Devices.Single().Tunnel?.Established, Is.True);
		});
	}

	private sealed class ScriptedDevices
	{
		public ScriptedDevices(AdbManagerHarness harness)
		{
			harness.Runner.When(argv => argv.Contains("--list"),
				new AdbProcessResult(true, 0, string.Empty, string.Empty, false));
			harness.Runner.When(argv => argv.Count == 2 && argv[0] == "devices", _ => Devices());
		}

		public string TransportId { get; set; } = "1";

		public string StandardError { get; set; } = string.Empty;

		public bool UnreachableOnce { get; set; }

		public int ListCalls { get; private set; }

		private AdbProcessResult Devices()
		{
			ListCalls++;
			if (UnreachableOnce)
			{
				UnreachableOnce = false;
				return new AdbProcessResult(true, 1, string.Empty, "cannot connect to daemon", false);
			}

			var output
				= $"List of devices attached\n{Serial} device product:p model:Pixel transport_id:{TransportId}\n";
			var standardError = StandardError;
			StandardError = string.Empty;
			return new AdbProcessResult(true, 0, output, standardError, false);
		}
	}
}
