using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using MacroDeckHost.Platform.Applications;
using MacroDeckHost.Platform.Focus;
using MacroDeckHost.Platform.Native;

namespace MacroDeckHost.Integrations.GamePerformance.Native;

[SupportedOSPlatform("windows")]
internal sealed class WindowsGameProcesses : IGameProcesses
{
	private static readonly string[] _runtimeHosts = ["java", "javaw", "python", "pythonw"];

	private readonly IFocusedWindowReader _focus = FocusedWindowReaderFactory.Create();
	private readonly IApplicationWindowReader _windows = ApplicationWindowReaderFactory.Create();

	public int OwnProcessId => Environment.ProcessId;

	public int? ForegroundProcessId()
	{
		return _focus.Read() is { ProcessId: > 0 } focused ? focused.ProcessId : null;
	}

	public GameProcess? Describe(int processId)
	{
		return Describe(processId, null, null);
	}

	public bool IsFullscreen(int processId)
	{
		try
		{
			return _windows.Read(new HashSet<int> { processId }).TryGetValue(processId, out var states)
				&& states.Contains(ApplicationWindowState.Fullscreen);
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
		{
			return false;
		}
	}

	public bool IsRunning(GameProcess process)
	{
		ArgumentNullException.ThrowIfNull(process);

		try
		{
			using var running = Process.GetProcessById(process.ProcessId);
			return process.StartTime is not { } started || StartTime(running) is not { } current || current == started;
		}
		catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
		{
			return false;
		}
	}

	public GameProcess? FindByName(string processName)
	{
		var candidates = Process.GetProcessesByName(processName);
		try
		{
			var chosen = candidates.Select(candidate => (Process: candidate, Started: StartTime(candidate)))
				.OrderBy(candidate => candidate.Started ?? DateTime.MaxValue)
				.Select(candidate => candidate.Process)
				.FirstOrDefault();
			return chosen is null ? null : Describe(chosen.Id, ExecutablePath(chosen), chosen.ProcessName);
		}
		finally
		{
			foreach (var candidate in candidates)
			{
				candidate.Dispose();
			}
		}
	}

	public void Dispose()
	{
		_windows.Dispose();
	}

	private static GameProcess? Describe(int processId, string? executablePath, string? processName)
	{
		DateTime? started = null;
		string? windowTitle;
		try
		{
			using var process = Process.GetProcessById(processId);
			started = StartTime(process);
			executablePath ??= ExecutablePath(process);
			processName ??= process.ProcessName;
			windowTitle = process.MainWindowTitle.Trim();
		}
		catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
		{
			return null;
		}

		var executableName = executablePath is null ? processName : Path.GetFileNameWithoutExtension(executablePath);
		if (executableName is not { Length: > 0 })
		{
			return null;
		}

		var displayName = _runtimeHosts.Contains(executableName, StringComparer.OrdinalIgnoreCase)
			&& windowTitle is { Length: > 0 }
				? windowTitle
				: DisplayName(executablePath) ?? executableName;
		return new GameProcess(processId,
			executableName,
			displayName,
			executablePath,
			started);
	}

	private static string? DisplayName(string? executablePath)
	{
		if (executablePath is null)
		{
			return null;
		}

		try
		{
			var version = FileVersionInfo.GetVersionInfo(executablePath);
			return new[] { version.FileDescription, version.ProductName }
				.Select(text => text?.Trim())
				.FirstOrDefault(text => !string.IsNullOrEmpty(text));
		}
		catch (Exception exception) when (exception is FileNotFoundException or IOException)
		{
			return null;
		}
	}

	private static DateTime? StartTime(Process process)
	{
		try
		{
			return process.StartTime;
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
		{
			return null;
		}
	}

	private static string? ExecutablePath(Process process)
	{
		return Win32Windows.TryQueryFullProcessImagePath((uint)process.Id);
	}
}
