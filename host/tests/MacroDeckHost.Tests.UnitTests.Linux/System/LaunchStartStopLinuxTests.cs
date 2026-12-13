using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using MacroDeckHost.Platform.Applications;
using MacroDeckHost.Platform.Native;
using MacroDeckHost.Platform.Processes;

namespace MacroDeckHost.Tests.UnitTests.Linux.System;

[NonParallelizable]
[Platform("Linux")]
[SupportedOSPlatform("linux")]
public class LaunchStartStopLinuxTests
{
	private string _root = null!;
	private string _reports = null!;
	private string _application = null!;
	private IApplicationService _service = null!;
	private readonly List<Process> _outside = [];

	[SetUp]
	public void SetUp()
	{
		_root = Directory.CreateTempSubdirectory("md-start-stop-linux").FullName;
		_reports = Directory.CreateDirectory(Path.Combine(_root, "reports")).FullName;

		_application = Path.Combine(_root, "application-bin");
		File.Copy(FindProgram("sleep"), _application);
		File.SetUnixFileMode(_application, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		_service = ApplicationServiceFactory.Create(Serilog.Core.Logger.None);
	}

	[TearDown]
	public void TearDown()
	{
		foreach (var pid in Started())
		{
			_ = Kill(pid, 9);
		}

		foreach (var process in _outside)
		{
			_ = Kill(process.Id, 9);
			process.Dispose();
		}

		_outside.Clear();

		Directory.Delete(_root, true);
	}

	[Test]
	public async Task An_application_started_through_a_launcher_script_is_stopped_by_the_second_press()
	{
		var launcher = WriteLauncher("vivaldi-stable", $"exec '{_application}' 60");

		await Press(launcher);
		var started = await WaitForStarted(1);
		await Press(launcher);

		await AssertStopped(started);
		Assert.That(Started(), Has.Count.EqualTo(1), "the second press started it again");
	}

	[Test]
	public async Task An_application_started_from_a_desktop_entry_is_stopped_by_the_second_press()
	{
		var launcher = WriteLauncher("launcher", $"exec '{_application}' 60");
		var entry = Path.Combine(_root, "application.desktop");
		File.WriteAllText(entry, $"[Desktop Entry]\nType=Application\nName=Probe\nExec={launcher} %U\n");

		await Press(entry);
		var started = await WaitForStarted(1);
		await Press(entry);

		await AssertStopped(started);
		Assert.That(Started(), Has.Count.EqualTo(1), "the second press started it again");
	}

	[Test]
	public async Task An_application_its_launcher_keeps_as_a_child_is_stopped_with_the_launcher()
	{
		var launcher = WriteLauncher("launcher", $"'{_application}' 60 &\necho $! > '{_reports}/child'\nwait");

		await Press(launcher);
		var started = await WaitForStarted(1);
		var child = await ReadPid(Path.Combine(_reports, "child"));
		await Press(launcher);

		await AssertStopped([.. started, child]);
	}

	[Test]
	public async Task Two_actions_that_share_a_launcher_stop_only_their_own_application()
	{
		var launcher = WriteLauncher("launcher", $"exec '{_application}' 60");

		await Press(launcher, "run first");
		var first = await WaitForStarted(1);
		await Press(launcher, "run second");
		var both = await WaitForStarted(2);
		await Press(launcher, "run second");

		await AssertStopped([.. both.Except(first)]);
		Assert.That(IsRunning(first.Single()), Is.True, "the other action's application was stopped too");
	}

	[Test]
	public async Task A_stopped_application_starts_again_on_the_next_press()
	{
		var launcher = WriteLauncher("launcher", $"exec '{_application}' 60");

		await Press(launcher);
		var started = await WaitForStarted(1);
		await Press(launcher);
		await AssertStopped(started);
		await Press(launcher);

		var all = await WaitForStarted(2);
		Assert.That(IsRunning(all.Except(started).Single()), Is.True);
	}

	[Test]
	public async Task An_application_that_ignores_the_request_to_quit_is_stopped_anyway()
	{
		var launcher = WriteLauncher("launcher", $"trap '' TERM\nexec '{_application}' 60");

		await Press(launcher);
		var started = await WaitForStarted(1);
		await Press(launcher);

		await AssertStopped(started);
	}

	[Test]
	public async Task An_application_that_quit_on_its_own_is_started_by_the_next_press()
	{
		var launcher = WriteLauncher("launcher",
			$"[ -e '{_root}/second' ] || {{ touch '{_root}/second'; exit 0; }}\n"
			+ $"exec '{_application}' 60");

		await Press(launcher);
		await WaitForStarted(1);
		await AssertStopped(Started());
		await Press(launcher);

		var all = await WaitForStarted(2);
		Assert.That(all.Count(IsRunning), Is.EqualTo(1));
	}

	[Test]
	public async Task A_press_that_only_starts_never_stops_the_application()
	{
		var launcher = WriteLauncher("launcher", $"exec '{_application}' 60");

		await _service.LaunchAsync(launcher, null, null, LaunchMode.Start, false);
		await _service.LaunchAsync(launcher, null, null, LaunchMode.Start, false);

		var started = await WaitForStarted(2);
		await Task.Delay(300);
		Assert.That(started.Where(IsRunning), Has.Exactly(2).Items);
	}

	[Test]
	public async Task A_second_launch_that_hands_over_and_exits_leaves_the_first_one_stoppable()
	{
		var launcher = WriteLauncher("launcher",
			$"[ -e '{_root}/running' ] && exit 0\ntouch '{_root}/running'\n"
			+ $"exec '{_application}' 60");

		await _service.LaunchAsync(launcher, null, null, LaunchMode.Start, false);
		var first = await WaitForStarted(1);
		await WaitForFile(Path.Combine(_root, "running"));
		await _service.LaunchAsync(launcher, null, null, LaunchMode.Start, false);
		var both = await WaitForStarted(2);
		await AssertStopped([.. both.Except(first)]);
		await Press(launcher);

		await AssertStopped(first);
	}

	[Test]
	public async Task An_application_started_elsewhere_is_still_stopped_by_its_process_name()
	{
		var running = StartOutside(_application, "60");

		await Press(Path.GetFileName(_application));

		await AssertStopped([running]);
	}

	[Test]
	public async Task An_application_started_elsewhere_is_stopped_through_a_link_to_its_program()
	{
		var link = Path.Combine(_root, "discord");
		File.CreateSymbolicLink(link, _application);
		var running = StartOutside(_application, "60");

		await Press(link);

		await AssertStopped([running]);
		Assert.That(Started(), Is.Empty, "the press started it instead");
	}

	[Test]
	public async Task An_application_started_elsewhere_is_stopped_through_its_desktop_entry()
	{
		var entry = Path.Combine(_root, "application.desktop");
		File.WriteAllText(entry, $"[Desktop Entry]\nType=Application\nName=Probe\nExec={_application} %U\n");
		var running = StartOutside(_application);

		await Press(entry);

		await AssertStopped([running]);
	}

	[Test]
	public async Task An_application_started_elsewhere_through_its_launcher_script_is_stopped()
	{
		var launcher = WriteBrowserLauncher("vivaldi");
		var running = StartOutside(launcher);
		await WaitForApplication(running);

		await Press(launcher);

		await AssertStopped([running]);
		Assert.That(Started(), Has.Count.EqualTo(1), "the press started it again");
	}

	[Test]
	public async Task A_web_app_of_a_running_browser_stops_the_browser_it_runs_in()
	{
		var launcher = WriteBrowserLauncher("vivaldi");
		var link = Path.Combine(_root, "vivaldi-stable");
		File.CreateSymbolicLink(link, launcher);
		var running = StartOutside(link);
		await WaitForApplication(running);

		await Press(launcher, "--profile-directory=Default --app-id=abcdefgh");

		await AssertStopped([running]);
		Assert.That(Started(), Has.Count.EqualTo(1), "the press opened the web app instead");
	}

	[TestCase("")]
	[TestCase("PID\tApplication\n")]
	public async Task A_running_flatpak_application_is_stopped_by_its_application_id(string header)
	{
		var sandbox = StartOutside(_application, "60");
		var other = StartOutside(_application, "61");
		var flatpak = WriteFlatpak($"{header}{sandbox}\tcom.example.Stremio\n{other}\tcom.example.Other\n");

		await Press(flatpak, "run --branch=stable --arch=x86_64 com.example.Stremio @@u @@");

		await AssertStopped([sandbox]);
		Assert.Multiple(() =>
		{
			Assert.That(IsRunning(other), Is.True, "another flatpak application was stopped too");
			Assert.That(File.Exists(Path.Combine(_reports, "flatpak-run")), Is.False, "the press started it instead");
		});
	}

	[Test]
	public async Task A_desktop_entry_that_runs_a_shell_command_leaves_other_shells_alone()
	{
		var script = Path.Combine(_root, "unrelated");
		File.WriteAllText(script, "sleep 60\ntrue\n");
		var unrelated = StartOutside("sh", script);
		var entry = Path.Combine(_root, "command.desktop");
		File.WriteAllText(entry, "[Desktop Entry]\nType=Application\nName=Probe\nExec=sh -c \"exit 0\"\n");

		await Press(entry);

		await Task.Delay(300);
		Assert.That(IsRunning(unrelated), Is.True);
	}

	[Test]
	public async Task A_command_that_links_to_the_snap_program_leaves_other_snap_processes_alone()
	{
		var snap = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, "bin")).FullName, "snap");
		File.Copy(_application, snap);
		File.SetUnixFileMode(snap, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		var command = Path.Combine(_root, "firefox");
		File.CreateSymbolicLink(command, snap);
		var agent = StartOutside(snap, "60");

		await Press(command);

		await Task.Delay(300);
		Assert.That(IsRunning(agent), Is.True);
	}

	[Test]
	public async Task The_host_and_the_processes_it_runs_under_are_never_stopped()
	{
		var parent = LinuxProcesses.TryRead(Environment.ProcessId)!.Value.ParentId;

		var stopped = await LinuxProcesses.StopTreesAsync([Environment.ProcessId, parent, 1],
			TimeSpan.FromMilliseconds(100),
			CancellationToken.None);

		Assert.That(stopped, Is.False);
	}

	private Task Press(string path, string? arguments = null)
	{
		return _service.LaunchAsync(path, arguments, null, LaunchMode.StartStop, false);
	}

	private string WriteLauncher(string name, string body)
	{
		var path = Path.Combine(_root, name);
		File.WriteAllText(path, $"#!/bin/sh\ntouch '{_reports}/started-'$$\n{body}\n");
		File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		return path;
	}

	private string WriteBrowserLauncher(string name)
	{
		var path = Path.Combine(_root, name);
		File.WriteAllText(path, $"#!/bin/bash\ntouch '{_reports}/started-'$$\nexec -a \"$0\" '{_application}' 60\n");
		File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		return path;
	}

	private string WriteFlatpak(string instances)
	{
		var list = Path.Combine(_root, "instances");
		File.WriteAllText(list, instances);
		var path = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, "bin")).FullName, "flatpak");
		File.WriteAllText(path, $"#!/bin/sh\n[ \"$1\" = ps ] && exec cat '{list}'\ntouch '{_reports}/flatpak-run'\n");
		File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		return path;
	}

	private int StartOutside(string program, params string[] arguments)
	{
		var process = Process.Start(new ProcessStartInfo(program, arguments.Length == 0 ? ["60"] : arguments)
		{
			RedirectStandardOutput = true,
			RedirectStandardError = true
		})!;
		_outside.Add(process);
		return process.Id;
	}

	private List<int> Started()
	{
		return Directory.GetFiles(_reports, "started-*")
			.Select(file => int.Parse(Path.GetFileName(file)["started-".Length..], CultureInfo.InvariantCulture))
			.ToList();
	}

	private async Task<List<int>> WaitForStarted(int count)
	{
		for (var attempt = 0; attempt < 100 && Started().Count < count; attempt++)
		{
			await Task.Delay(50);
		}

		var started = Started();
		Assert.That(started, Has.Count.EqualTo(count), "the application was not started");
		return started;
	}

	// The launcher writes its marker before it execs, and until then the process is still the shell.
	private async Task WaitForApplication(int pid)
	{
		var application = PosixSpawn.CanonicalPath(_application);
		for (var attempt = 0; attempt < 100 && LinuxProcesses.TryReadExecutable(pid) != application; attempt++)
		{
			await Task.Delay(50);
		}

		Assert.That(LinuxProcesses.TryReadExecutable(pid),
			Is.EqualTo(application),
			"the launcher never ran the application");
	}

	private static async Task WaitForFile(string file)
	{
		for (var attempt = 0; attempt < 100 && !File.Exists(file); attempt++)
		{
			await Task.Delay(50);
		}

		Assert.That(File.Exists(file), Is.True, $"{file} was never written");
	}

	private static async Task<int> ReadPid(string file)
	{
		for (var attempt = 0; attempt < 100; attempt++)
		{
			if (File.Exists(file)
				&& int.TryParse(await File.ReadAllTextAsync(file), CultureInfo.InvariantCulture, out var pid))
			{
				return pid;
			}

			await Task.Delay(50);
		}

		Assert.Fail($"{file} was never written");
		return 0;
	}

	private static async Task AssertStopped(IReadOnlyCollection<int> pids)
	{
		for (var attempt = 0; attempt < 100 && pids.Any(IsRunning); attempt++)
		{
			await Task.Delay(50);
		}

		Assert.That(pids.Where(IsRunning), Is.Empty, "still running after the second press");
	}

	private static bool IsRunning(int pid)
	{
		try
		{
			var stat = File.ReadAllText($"/proc/{pid}/stat");
			return stat[(stat.LastIndexOf(')') + 2)..][0] != 'Z';
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}

	private static string FindProgram(string name)
	{
		return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
			.Split(':', StringSplitOptions.RemoveEmptyEntries)
			.Select(directory => Path.Combine(directory, name))
			.First(File.Exists);
	}

	[DllImport("libc", EntryPoint = "kill", SetLastError = true)]
	private static extern int Kill(int pid, int signal);
}
