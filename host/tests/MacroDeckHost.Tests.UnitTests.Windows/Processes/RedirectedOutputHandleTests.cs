using System.Diagnostics;
using System.Runtime.Versioning;
using MacroDeckHost.Application.Lifecycle;
using MacroDeckHost.Infrastructure.Adb;
using MacroDeckHost.Platform.Processes;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Windows.Processes;

[TestFixture]
[Platform("Win")]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class RedirectedOutputHandleTests
{
	private const int Runs = 100;
	private static readonly string _cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
	private AdbProcessRunner _runner = null!;

	[SetUp]
	public void SetUp()
	{
		_runner = new AdbProcessRunner(new LoggerConfiguration().CreateLogger(), new UserSessionEnd());
	}

	[TearDown]
	public void TearDown()
	{
		_runner.Dispose();
	}

	[Test]
	public async Task Repeated_adb_runs_do_not_keep_handles_open()
	{
		var growth = await MeasureHandleGrowthAsync(Runs,
			() => _runner.RunAsync(_cmd,
				["/c", "echo out& echo err 1>&2"],
				TimeSpan.FromSeconds(10),
				CancellationToken.None));

		Assert.That(growth, Is.LessThan(Runs / 2));
	}

	[Test]
	public async Task Repeated_bounded_adb_runs_do_not_keep_handles_open()
	{
		var growth = await MeasureHandleGrowthAsync(Runs,
			() => _runner.RunBoundedAsync(_cmd,
				["/c", "echo out& echo err 1>&2"],
				TimeSpan.FromSeconds(10),
				1024,
				CancellationToken.None));

		Assert.That(growth, Is.LessThan(Runs / 2));
	}

	[Test]
	public async Task Repeated_binary_adb_runs_do_not_keep_handles_open()
	{
		var growth = await MeasureHandleGrowthAsync(Runs,
			() => _runner.RunBinaryAsync(_cmd,
				["/c", "echo out& echo err 1>&2"],
				TimeSpan.FromSeconds(10),
				CancellationToken.None));

		Assert.That(growth, Is.LessThan(Runs / 2));
	}

	[Test]
	public async Task Repeated_adb_runs_that_time_out_do_not_keep_handles_open()
	{
		const int timedOutRuns = 40;

		var growth = await MeasureHandleGrowthAsync(timedOutRuns,
			async () =>
			{
				var result = await _runner.RunAsync(_cmd,
					["/c", "ping -n 5 127.0.0.1"],
					TimeSpan.FromMilliseconds(200),
					CancellationToken.None);
				Assert.That(result.TimedOut, Is.True);
			});

		Assert.That(growth, Is.LessThan(timedOutRuns / 2));
	}

	[Test]
	public async Task Repeated_process_runner_runs_do_not_keep_handles_open()
	{
		var growth = await MeasureHandleGrowthAsync(Runs,
			() => ProcessRunner.RunWithResultAsync(_cmd,
				["/c", "echo out& echo err 1>&2"],
				CancellationToken.None));

		Assert.That(growth, Is.LessThan(Runs / 2));
	}

	private static async Task<int> MeasureHandleGrowthAsync(int runs, Func<Task> run)
	{
		await run();
		var before = CollectAndCountHandles();
		for (var i = 0; i < runs; i++)
		{
			await run();
		}

		return CollectAndCountHandles() - before;
	}

	private static int CollectAndCountHandles()
	{
		GC.Collect();
		GC.WaitForPendingFinalizers();
		GC.Collect();
		using var current = Process.GetCurrentProcess();
		return current.HandleCount;
	}
}
