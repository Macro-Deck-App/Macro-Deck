using System.Runtime.Versioning;
using MacroDeckHost.Platform.Processes;

namespace MacroDeckHost.Platform.Applications;

[SupportedOSPlatform("linux")]
internal sealed class LinuxLaunchedApplications
{
	private readonly global::System.Threading.Lock _lock = new();
	private readonly Dictionary<(string Path, string Arguments), List<Launch>> _launches = [];

	public void Remember(string path, string? arguments, DetachedChild child)
	{
		if (child.StartTime is not { } startTime)
		{
			return;
		}

		var key = Key(path, arguments);
		var launch = new Launch(child.Id, startTime);
		lock (_lock)
		{
			if (!_launches.TryGetValue(key, out var launches))
			{
				_launches[key] = launches = [];
			}

			launches.Add(launch);
		}

		// Attached after the launch is stored, so a child that has already exited is still forgotten.
		_ = child.Exited.ContinueWith(_ => Forget(key, launch), TaskScheduler.Default);
	}

	public List<int> FindRunning(string path, string? arguments)
	{
		List<Launch> launches;
		lock (_lock)
		{
			if (!_launches.TryGetValue(Key(path, arguments), out var stored))
			{
				return [];
			}

			launches = [.. stored];
		}

		return launches.Where(launch => LinuxProcesses.IsRunning(launch.Id, launch.StartTime))
			.Select(launch => launch.Id)
			.ToList();
	}

	private void Forget((string Path, string Arguments) key, Launch launch)
	{
		lock (_lock)
		{
			if (_launches.TryGetValue(key, out var launches) && launches.Remove(launch) && launches.Count == 0)
			{
				_launches.Remove(key);
			}
		}
	}

	private static (string Path, string Arguments) Key(string path, string? arguments)
	{
		return (path.Trim(), arguments?.Trim() ?? string.Empty);
	}

	private readonly record struct Launch(int Id, long StartTime);
}
