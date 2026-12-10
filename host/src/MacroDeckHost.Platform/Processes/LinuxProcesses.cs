using System.Globalization;
using System.Runtime.Versioning;
using MacroDeckHost.Platform.Native;

namespace MacroDeckHost.Platform.Processes;

internal readonly record struct LinuxProcess(int Id, int ParentId, long StartTime, bool Exited);

[SupportedOSPlatform("linux")]
internal static class LinuxProcesses
{
	private const int Terminate = 15;
	private const int Kill = 9;
	private const int ParentIdField = 1;
	private const int StartTimeField = 19;

	private static readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(50);

	public static Dictionary<int, LinuxProcess> Snapshot()
	{
		var processes = new Dictionary<int, LinuxProcess>();
		foreach (var directory in Directory.EnumerateDirectories("/proc"))
		{
			if (int.TryParse(Path.GetFileName(directory), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
				&& TryRead(id) is { } process)
			{
				processes[id] = process;
			}
		}

		return processes;
	}

	public static LinuxProcess? TryRead(int id)
	{
		string stat;
		try
		{
			stat = File.ReadAllText($"/proc/{id}/stat");
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return null;
		}

		// The name in parentheses may itself hold spaces and parentheses, so fields count from the last one.
		var nameEnd = stat.LastIndexOf(')');
		if (nameEnd < 0 || nameEnd + 2 >= stat.Length)
		{
			return null;
		}

		var fields = stat[(nameEnd + 2)..].Split(' ');
		if (fields.Length <= StartTimeField
			|| !int.TryParse(fields[ParentIdField], CultureInfo.InvariantCulture, out var parentId)
			|| !long.TryParse(fields[StartTimeField], CultureInfo.InvariantCulture, out var startTime))
		{
			return null;
		}

		return new LinuxProcess(id, parentId, startTime, fields[0] is "Z" or "X");
	}

	public static string? TryReadExecutable(int id)
	{
		try
		{
			return File.ResolveLinkTarget($"/proc/{id}/exe", false)?.FullName;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	public static string[] ReadCommandLine(int id)
	{
		try
		{
			return File.ReadAllText($"/proc/{id}/cmdline").Split('\0', StringSplitOptions.RemoveEmptyEntries);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return [];
		}
	}

	public static bool IsRunning(int id, long startTime)
	{
		return TryRead(id) is { Exited: false } process && process.StartTime == startTime;
	}

	public static async Task<bool> StopTreesAsync(
		IReadOnlyCollection<int> roots,
		TimeSpan grace,
		CancellationToken cancellationToken)
	{
		var snapshot = Snapshot();
		var protectedIds = HostAndAncestors(snapshot);
		var targets = Tree(snapshot, roots.Where(root => root > 1 && !protectedIds.Contains(root)));
		if (targets.Count == 0)
		{
			return false;
		}

		foreach (var target in targets)
		{
			_ = PosixSpawn.Signal(target.Id, Terminate);
		}

		var deadline = DateTime.UtcNow + grace;
		while (targets.Exists(StillRuns) && DateTime.UtcNow < deadline)
		{
			await Task.Delay(_pollInterval, cancellationToken);
		}

		foreach (var target in targets.Where(StillRuns))
		{
			_ = PosixSpawn.Signal(target.Id, Kill);
		}

		return true;
	}

	private static bool StillRuns(LinuxProcess process)
	{
		return IsRunning(process.Id, process.StartTime);
	}

	private static List<LinuxProcess> Tree(Dictionary<int, LinuxProcess> snapshot, IEnumerable<int> roots)
	{
		var children = snapshot.Values.ToLookup(process => process.ParentId);
		var tree = new Dictionary<int, LinuxProcess>();
		var pending = new Stack<int>(roots);
		while (pending.TryPop(out var id))
		{
			if (tree.ContainsKey(id) || !snapshot.TryGetValue(id, out var process) || process.Exited)
			{
				continue;
			}

			tree[id] = process;
			foreach (var child in children[id])
			{
				pending.Push(child.Id);
			}
		}

		return [.. tree.Values];
	}

	private static HashSet<int> HostAndAncestors(Dictionary<int, LinuxProcess> snapshot)
	{
		var ids = new HashSet<int>();
		var id = Environment.ProcessId;
		while (id > 1 && ids.Add(id) && snapshot.TryGetValue(id, out var process))
		{
			id = process.ParentId;
		}

		return ids;
	}
}
