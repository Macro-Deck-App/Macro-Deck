using System.Diagnostics;
using System.Runtime.Versioning;
using MacroDeckHost.Integrations.GamePerformance.Native;
using MacroDeckHost.Integrations.GamePerformance.State;

namespace MacroDeckHost.Tests.UnitTests.Windows.GamePerformance;

[Platform("Win")]
[SupportedOSPlatform("windows")]
[NonParallelizable]
internal sealed class GamePerformanceNativeTests
{
	[Test]
	public void The_frame_trace_starts_or_reports_missing_permission()
	{
		var log = new PresentLog(Stopwatch.Frequency);
		PresentSourceStart first;
		PresentSourceStart second;
		using (var trace = new EtwPresentTrace())
		{
			first = trace.Start(log);
		}

		using (var trace = new EtwPresentTrace())
		{
			second = trace.Start(log);
		}

		Assert.Multiple(() =>
		{
			Assert.That(first, Is.AnyOf(PresentSourceStart.Started, PresentSourceStart.AccessDenied));
			Assert.That(second, Is.EqualTo(first), "a stopped session can be started again");
		});
	}

	[Test]
	public void A_second_instance_leaves_the_first_one_running()
	{
		var log = new PresentLog(Stopwatch.Frequency);
		using var otherInstance = StartIdleProcess();
		try
		{
			using var first = new EtwPresentTrace(TraceSessionOwner.Of(otherInstance));
			Assume.That(first.Start(log), Is.EqualTo(PresentSourceStart.Started));
			using var second = new EtwPresentTrace();

			var started = second.Start(log);

			Assert.Multiple(() =>
			{
				Assert.That(started, Is.EqualTo(PresentSourceStart.Started));
				Assert.That(() => first.IsRunning, Is.True.After(1500));
				Assert.That(second.IsRunning, Is.True);
			});
		}
		finally
		{
			otherInstance.Kill();
		}
	}

	[Test]
	public void A_session_left_by_an_ended_instance_is_cleaned_up()
	{
		var log = new PresentLog(Stopwatch.Frequency);
		using var endedInstance = StartIdleProcess();
		var owner = TraceSessionOwner.Of(endedInstance);
		endedInstance.Kill();
		endedInstance.WaitForExit();
		using var abandoned = new EtwPresentTrace(owner);
		Assume.That(abandoned.Start(log), Is.EqualTo(PresentSourceStart.Started));
		using var trace = new EtwPresentTrace();

		var started = trace.Start(log);

		Assert.Multiple(() =>
		{
			Assert.That(started, Is.EqualTo(PresentSourceStart.Started));
			Assert.That(() => abandoned.IsRunning, Is.False.After(5000, 50));
			Assert.That(trace.IsRunning, Is.True);
		});
	}

	[Test]
	public void The_group_membership_can_be_read_without_elevation()
	{
		Assert.That(() => new WindowsPerformanceLogUsers().IsMemberOnRecord(), Throws.Nothing);
	}

	[Test]
	public void The_own_process_is_described_and_found_by_name()
	{
		using var processes = new WindowsGameProcesses();
		using var current = Process.GetCurrentProcess();

		var described = processes.Describe(current.Id);
		var found = processes.FindByName(current.ProcessName);

		Assert.Multiple(() =>
		{
			Assert.That(described, Is.Not.Null);
			Assert.That(described!.ProcessName, Is.EqualTo(current.ProcessName).IgnoreCase);
			Assert.That(processes.IsRunning(described), Is.True);
			Assert.That(found, Is.Not.Null);
		});
	}

	[Test]
	public void The_own_process_reports_its_memory_and_a_cpu_share()
	{
		using var metrics = new WindowsProcessMetrics();
		var processId = Environment.ProcessId;

		metrics.Read(processId);
		Thread.Sleep(200);
		var usage = metrics.Read(processId);

		Assert.Multiple(() =>
		{
			Assert.That(usage.RamBytes, Is.GreaterThan(0));
			Assert.That(usage.CpuPercent, Is.InRange(0, 100));
		});
	}

	[Test]
	public void An_executable_icon_is_read_as_png()
	{
		var notepad = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe");
		Assume.That(File.Exists(notepad), Is.True);

		var png = new WindowsExecutableIcons().ReadPng(notepad);

		Assert.That(png?.Take(8), Is.EqualTo(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }));
	}

	private static Process StartIdleProcess()
	{
		return Process.Start(new ProcessStartInfo("ping.exe", "-n 60 127.0.0.1")
		{
			CreateNoWindow = true, UseShellExecute = false
		})!;
	}
}
