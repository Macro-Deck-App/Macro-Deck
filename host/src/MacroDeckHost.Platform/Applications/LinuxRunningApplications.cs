using System.ComponentModel;
using System.Globalization;
using System.Runtime.Versioning;
using MacroDeckHost.Platform.DesktopEntries;
using MacroDeckHost.Platform.Native;
using MacroDeckHost.Platform.Processes;

namespace MacroDeckHost.Platform.Applications;

[SupportedOSPlatform("linux")]
internal static class LinuxRunningApplications
{
	private const int MaxDesktopEntryLines = 2048;
	private const string Flatpak = "flatpak";

	private static readonly TimeSpan _flatpakTimeout = TimeSpan.FromSeconds(2);

	// Every snap command is a link to this one program, which is never the application itself.
	private static readonly string[] _dispatchers = ["snap"];

	public static DesktopEntryCommand? TryReadDesktopCommand(string path)
	{
		return DesktopEntryParser.IsDesktopEntry(path) && File.Exists(path)
			? DesktopEntryParser.TryReadCommand(File.ReadLines(path).Take(MaxDesktopEntryLines))
			: null;
	}

	public static string? JoinArguments(string? fromEntry, string? fromAction)
	{
		if (string.IsNullOrWhiteSpace(fromEntry))
		{
			return fromAction;
		}

		return string.IsNullOrWhiteSpace(fromAction) ? fromEntry : $"{fromEntry} {fromAction}";
	}

	public static async Task<IReadOnlyList<int>> FindAsync(
		string path,
		string? arguments,
		CancellationToken cancellationToken)
	{
		var program = path.Trim();
		var commandArguments = arguments;
		if (TryReadDesktopCommand(program) is { } command)
		{
			program = command.Program;
			commandArguments = JoinArguments(command.Arguments, arguments);
		}

		if (DetachedProcess.ResolvePath(program) is not { } programPath
			|| PosixSpawn.CanonicalPath(programPath) is not { } target)
		{
			return [];
		}

		var expected = CommandLineArguments.Split(commandArguments);
		if (Path.GetFileName(programPath) == Flatpak || Path.GetFileName(target) == Flatpak)
		{
			return TryReadFlatpakApplication(expected) is { } application
				? await FindFlatpakAsync(programPath, application, cancellationToken)
				: [];
		}

		if (_dispatchers.Contains(Path.GetFileName(target)))
		{
			return [];
		}

		if (IsBrowserWebApp(expected))
		{
			expected = [];
		}

		return LinuxProcesses.Snapshot()
			.Values
			.Where(process => !process.Exited && Runs(process.Id, target, expected))
			.Select(process => process.Id)
			.ToList();
	}

	private static string? TryReadFlatpakApplication(List<string> arguments)
	{
		return arguments.Count > 1 && arguments[0] == "run"
			? arguments.Skip(1).FirstOrDefault(argument => !argument.StartsWith('-'))
			: null;
	}

	// A web app installed from a Chromium browser has no process of its own: it is a window of the browser.
	private static bool IsBrowserWebApp(List<string> arguments)
	{
		return arguments.Count > 0
			&& arguments.All(argument => argument.StartsWith("--", StringComparison.Ordinal))
			&& arguments.Any(argument => argument.StartsWith("--app-id=", StringComparison.Ordinal)
				|| argument.StartsWith("--app=", StringComparison.Ordinal));
	}

	private static List<int> ParseFlatpakProcesses(string output, string application)
	{
		var ids = new List<int>();
		foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
		{
			var columns = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
			if (columns.Length >= 2
				&& columns[1] == application
				&& int.TryParse(columns[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id))
			{
				ids.Add(id);
			}
		}

		return ids;
	}

	private static async Task<IReadOnlyList<int>> FindFlatpakAsync(
		string flatpak,
		string application,
		CancellationToken cancellationToken)
	{
		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeout.CancelAfter(_flatpakTimeout);
		try
		{
			var result = await ProcessRunner.RunWithResultAsync(flatpak,
				["ps", "--columns=pid,application"],
				timeout.Token);
			return result.Succeeded ? ParseFlatpakProcesses(result.StandardOutput, application) : [];
		}
		catch (Exception exception) when (exception is OperationCanceledException
			or InvalidOperationException
			or Win32Exception)
		{
			cancellationToken.ThrowIfCancellationRequested();
			return [];
		}
	}

	private static bool Runs(int id, string target, List<string> expected)
	{
		var executable = LinuxProcesses.TryReadExecutable(id);
		if (executable is null)
		{
			return false;
		}

		var commandLine = LinuxProcesses.ReadCommandLine(id);
		var isProgram = executable == target
			|| commandLine.Length > 0
			&& Path.IsPathRooted(commandLine[0])
			&& PosixSpawn.CanonicalPath(commandLine[0]) == target;
		return isProgram
			&& commandLine.Length > expected.Count
			&& commandLine.AsSpan(1, expected.Count).SequenceEqual(expected.ToArray());
	}
}
