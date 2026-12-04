using MacroDeckHost.Application.Adb;
using MacroDeckHost.Application.Lifecycle;
using MacroDeckHost.Infrastructure.Adb;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Adb;

public class AdbServerShellSessionEndTests
{
	private const string Serial = "R58M12ABCDE";

	private static readonly string[] _shell = ["-s", Serial, "shell", "input keyevent KEYCODE_SLEEP"];

	[Test]
	public async Task A_shell_command_reaches_the_device_through_the_running_server_once_the_session_is_ending()
	{
		await using var server = new FakeAdbServer
		{
			Serials = { Serial },
			StandardOutput = "out\n",
			StandardError = "err\n",
			ExitCode = 3
		};
		using var runner = EndingRunner(server.Port);

		var result = await runner.RunAsync("adb-that-must-not-start", _shell, TimeSpan.FromSeconds(5), default);

		Assert.Multiple(() =>
		{
			Assert.That(result.Started, Is.True);
			Assert.That(result.TimedOut, Is.False);
			Assert.That(result.ExitCode, Is.EqualTo(3));
			Assert.That(result.StandardOutput, Is.EqualTo("out\n"));
			Assert.That(result.StandardError, Is.EqualTo("err\n"));
			Assert.That(server.Requests,
				Is.EqualTo(new[]
				{
					$"host-serial:{Serial}:features",
					$"host:transport:{Serial}",
					"shell,v2,raw:input keyevent KEYCODE_SLEEP"
				}));
			Assert.That(server.StandardInputClosed, Is.True, "a command reading stdin must get end of input");
		});
	}

	[Test]
	public async Task A_device_without_the_packet_shell_still_runs_the_command()
	{
		await using var server = new FakeAdbServer { Serials = { Serial }, Features = "cmd", StandardOutput = "old\n" };
		using var runner = EndingRunner(server.Port);

		var result = await runner.RunAsync("adb-that-must-not-start", _shell, TimeSpan.FromSeconds(5), default);

		Assert.Multiple(() =>
		{
			Assert.That(result.Started, Is.True);
			Assert.That(result.ExitCode, Is.Zero);
			Assert.That(result.StandardOutput, Is.EqualTo("old\n"));
			Assert.That(server.Requests, Does.Contain("shell:input keyevent KEYCODE_SLEEP"));
		});
	}

	[TestCase(new[] { "-s", Serial, "reboot" }, "reboot:")]
	[TestCase(new[] { "-s", Serial, "reboot", "recovery" }, "reboot:recovery")]
	[TestCase(new[] { "-s", Serial, "reboot", "bootloader" }, "reboot:bootloader")]
	public async Task A_reboot_reaches_the_device_through_the_running_server(string[] arguments, string service)
	{
		await using var server = new FakeAdbServer { Serials = { Serial } };
		using var runner = EndingRunner(server.Port);

		var result = await runner.RunAsync("adb-that-must-not-start", arguments, TimeSpan.FromSeconds(5), default);

		Assert.Multiple(() =>
		{
			Assert.That(result.Started, Is.True);
			Assert.That(result.ExitCode, Is.Zero);
			Assert.That(server.Requests, Is.EqualTo(new[] { $"host:transport:{Serial}", service }));
		});
	}

	[Test]
	public async Task A_device_the_server_does_not_know_fails_the_command_with_the_servers_message()
	{
		await using var server = new FakeAdbServer();
		using var runner = EndingRunner(server.Port);

		var result = await runner.RunAsync("adb-that-must-not-start", _shell, TimeSpan.FromSeconds(5), default);

		Assert.Multiple(() =>
		{
			Assert.That(result.Started, Is.True);
			Assert.That(result.ExitCode, Is.Not.Zero);
			Assert.That(result.StandardError, Does.Contain(Serial));
		});
	}

	[Test]
	public async Task Without_a_running_server_the_command_is_not_started()
	{
		int freePort;
		await using (var closed = new FakeAdbServer())
		{
			freePort = closed.Port;
		}

		using var runner = EndingRunner(freePort);

		var result = await runner.RunAsync("adb-that-must-not-start", _shell, TimeSpan.FromSeconds(5), default);

		Assert.That(result.Started, Is.False);
	}

	[Test]
	public async Task Another_program_on_the_server_port_leaves_the_command_not_started()
	{
		await using var server = new FakeAdbServer { Serials = { Serial }, SpeaksAnotherProtocol = true };
		using var runner = EndingRunner(server.Port);

		var result = await runner.RunAsync("adb-that-must-not-start", _shell, TimeSpan.FromSeconds(5), default);

		Assert.That(result.Started, Is.False);
	}

	[TestCase("5555", 5555)]
	[TestCase(null, 5037)]
	[TestCase("", 5037)]
	[TestCase("adb", 5037)]
	[TestCase("0", 5037)]
	[TestCase("70000", 5037)]
	public void The_server_port_follows_the_variable_adb_reads_and_falls_back_to_the_default(
		string? configured,
		int expected)
	{
		var port = AdbServerShell.ResolvePort(name => name == "ANDROID_ADB_SERVER_PORT" ? configured : null);

		Assert.That(port, Is.EqualTo(expected));
	}

	[Test]
	public async Task Bounded_output_is_cut_at_the_limit_and_reported_as_truncated()
	{
		await using var server = new FakeAdbServer { Serials = { Serial }, StandardOutput = new string('x', 100) };
		using var runner = EndingRunner(server.Port);

		var result = await runner.RunBoundedAsync("adb-that-must-not-start",
			_shell,
			TimeSpan.FromSeconds(5),
			10,
			default);

		Assert.Multiple(() =>
		{
			Assert.That(result.Started, Is.True);
			Assert.That(result.StandardOutput, Is.EqualTo(new string('x', 10)));
			Assert.That(result.Truncated, Is.True);
		});
	}

	[Test]
	public async Task A_command_the_device_never_finishes_reports_TimedOut_like_a_started_adb()
	{
		await using var server = new FakeAdbServer { Serials = { Serial }, NeverAnswerShell = true };
		using var runner = EndingRunner(server.Port);

		var result = await runner.RunAsync("adb-that-must-not-start", _shell, TimeSpan.FromMilliseconds(300), default);

		Assert.That(result, Is.EqualTo(new AdbProcessResult(true, -1, string.Empty, string.Empty, true)));
	}

	[Test]
	public async Task A_cancelled_command_reports_TimedOut_like_a_started_adb()
	{
		await using var server = new FakeAdbServer { Serials = { Serial }, NeverAnswerShell = true };
		using var runner = EndingRunner(server.Port);
		using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

		var result = await runner.RunBoundedAsync("adb-that-must-not-start",
			_shell,
			TimeSpan.FromSeconds(30),
			1024,
			cancellation.Token);

		Assert.That(result, Is.EqualTo(new AdbBoundedResult(true, -1, string.Empty, string.Empty, true, false)));
	}

	[Test]
	public async Task Outside_a_session_end_adb_is_started_and_the_server_is_not_contacted()
	{
		await using var server = new FakeAdbServer { Serials = { Serial } };
		using var runner = new AdbProcessRunner(new LoggerConfiguration().CreateLogger(),
			new UserSessionEnd(),
			server.Port);

		var result = await runner.RunAsync("echo", _shell, TimeSpan.FromSeconds(5), default);

		Assert.Multiple(() =>
		{
			Assert.That(result.Started, Is.True);
			Assert.That(result.StandardOutput, Does.Contain("KEYCODE_SLEEP"), "the started process got the arguments");
			Assert.That(server.Requests, Is.Empty);
		});
	}

	[Test]
	public async Task The_sleep_action_command_succeeds_through_the_manager_once_the_session_is_ending()
	{
		await using var server = new FakeAdbServer { Serials = { Serial } };
		using var harness = await EndingManagerAsync(server.Port);

		var result = await harness.Manager.ExecuteAsync(new AdbKeyEventCommand(Serial, AdbKey.Sleep), default);

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True, result.ErrorMessage);
			Assert.That(server.Requests,
				Is.EqualTo(new[]
				{
					$"host-serial:{Serial}:features",
					$"host:transport:{Serial}",
					"shell,v2,raw:input keyevent KEYCODE_SLEEP"
				}));
		});
	}

	[Test]
	public async Task A_reboot_command_succeeds_through_the_manager_once_the_session_is_ending()
	{
		await using var server = new FakeAdbServer { Serials = { Serial } };
		using var harness = await EndingManagerAsync(server.Port);

		var result = await harness.Manager.ExecuteAsync(new AdbRebootCommand(Serial, AdbRebootMode.Recovery), default);

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True, result.ErrorMessage);
			Assert.That(server.Requests, Does.Contain("reboot:recovery"));
		});
	}

	[Test]
	public async Task A_plugin_shell_command_returns_its_output_through_the_manager_once_the_session_is_ending()
	{
		await using var server = new FakeAdbServer { Serials = { Serial }, StandardOutput = "42\n", ExitCode = 7 };
		using var harness = await EndingManagerAsync(server.Port);

		var result = await harness.Manager.RunShellAsync(Serial, "getprop ro.build.version.sdk", default);

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True, result.ErrorMessage);
			Assert.That(result.Data, Is.EqualTo(new AdbShellOutput(7, "42\n", string.Empty, false)));
			Assert.That(server.Requests, Does.Contain("shell,v2,raw:getprop ro.build.version.sdk"));
		});
	}

	private static AdbProcessRunner EndingRunner(int port)
	{
		return new AdbProcessRunner(new LoggerConfiguration().CreateLogger(), new UserSessionEnd(() => true), port);
	}

	private static async Task<AdbManagerHarness> EndingManagerAsync(int port)
	{
		var harness = new AdbManagerHarness(decorateRunner: (scripted, sessionEnd) =>
			new RunnerUsedOnceTheSessionEnds(scripted,
				new AdbProcessRunner(new LoggerConfiguration().CreateLogger(), sessionEnd, port),
				sessionEnd));
		harness.Runner.When(argv => argv.Contains("--list"),
			new AdbProcessResult(true, 0, string.Empty, string.Empty, false));
		harness.Runner.When(argv => argv.Count == 2 && argv[0] == "devices",
			new AdbProcessResult(true,
				0,
				$"List of devices attached\n{Serial} device product:p model:Pixel transport_id:1\n",
				string.Empty,
				false));
		await harness.Manager.RefreshNowAsync(CancellationToken.None);
		harness.SessionShuttingDown = true;
		return harness;
	}

	private sealed class RunnerUsedOnceTheSessionEnds : IAdbProcessRunner
	{
		private readonly IAdbProcessRunner _scripted;
		private readonly AdbProcessRunner _real;
		private readonly UserSessionEnd _sessionEnd;

		public RunnerUsedOnceTheSessionEnds(
			IAdbProcessRunner scripted,
			AdbProcessRunner real,
			UserSessionEnd sessionEnd)
		{
			_scripted = scripted;
			_real = real;
			_sessionEnd = sessionEnd;
		}

		private IAdbProcessRunner Current => _sessionEnd.IsEnding ? _real : _scripted;

		public Task<AdbProcessResult> RunAsync(
			string executablePath,
			IReadOnlyList<string> arguments,
			TimeSpan timeout,
			CancellationToken cancellationToken)
		{
			return Current.RunAsync(executablePath, arguments, timeout, cancellationToken);
		}

		public Task<AdbBinaryResult> RunBinaryAsync(
			string executablePath,
			IReadOnlyList<string> arguments,
			TimeSpan timeout,
			CancellationToken cancellationToken)
		{
			return Current.RunBinaryAsync(executablePath, arguments, timeout, cancellationToken);
		}

		public Task<AdbBoundedResult> RunBoundedAsync(
			string executablePath,
			IReadOnlyList<string> arguments,
			TimeSpan timeout,
			int maxChars,
			CancellationToken cancellationToken)
		{
			return Current.RunBoundedAsync(executablePath, arguments, timeout, maxChars, cancellationToken);
		}

		public Task DrainAsync(TimeSpan budget)
		{
			return _real.DrainAsync(budget);
		}
	}
}
