namespace MacroDeckHost.Integrations.FileSystem.Native;

internal static class PathIdentity
{
	private const int MaxLinkHops = 40;
	private const string MacOsDataVolume = "/System/Volumes/Data";

	public static bool IsLink(string path)
	{
		try
		{
			return new FileInfo(path).LinkTarget is not null || new DirectoryInfo(path).LinkTarget is not null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}

	public static string Canonical(string path)
	{
		string full;
		try
		{
			full = FileSystemPaths.Normalize(Path.GetFullPath(path));
		}
		catch (Exception exception) when (exception is ArgumentException
			or NotSupportedException
			or PathTooLongException)
		{
			return path;
		}

		for (var hop = 0; hop < MaxLinkHops; hop++)
		{
			var resolved = ResolveFirstLink(full);
			if (resolved is null)
			{
				return MapFirmlink(full);
			}

			full = resolved;
		}

		return MapFirmlink(full);
	}

	public static string CanonicalEntry(string path)
	{
		var normalized = FileSystemPaths.Normalize(path);
		var parent = Path.GetDirectoryName(normalized);
		var name = Path.GetFileName(normalized);
		return string.IsNullOrEmpty(parent) || name.Length == 0
			? Canonical(normalized)
			: Path.Join(Canonical(parent), name);
	}

	public static bool IsSameOrInside(string folder, string candidate)
	{
		if (FileSystemPaths.IsSameOrInside(folder, candidate)
			|| FileSystemPaths.IsSameOrInside(Canonical(folder), Canonical(candidate)))
		{
			return true;
		}

		if (!OperatingSystem.IsWindows())
		{
			return false;
		}

		var known = WindowsFileIdentity.TryGet(folder, out var folderId);
		var undecided = !known;
		foreach (var ancestor in ExistingSelfAndAncestors(candidate))
		{
			if (!WindowsFileIdentity.TryGet(ancestor, out var ancestorId))
			{
				undecided = true;
			}
			else if (known && ancestorId == folderId)
			{
				return true;
			}
		}

		// A move to another drive copies and deletes, so a check that cannot decide must refuse it.
		return undecided
			&& !string.Equals(Path.GetPathRoot(folder),
				Path.GetPathRoot(candidate),
				StringComparison.OrdinalIgnoreCase);
	}

	public static bool IsProtected(string path)
	{
		var normalized = FileSystemPaths.Normalize(path);
		var canonical = Canonical(normalized);
		var protectedPaths = ProtectedPaths(normalized);
		if (protectedPaths.Any(candidate => FileSystemPaths.AreSame(candidate, normalized)
			|| FileSystemPaths.AreSame(candidate, canonical)
			|| FileSystemPaths.AreSame(Canonical(candidate), canonical)))
		{
			return true;
		}

		if (!OperatingSystem.IsWindows() || !WindowsFileIdentity.TryGet(normalized, out var identity))
		{
			return false;
		}

		return protectedPaths.Any(candidate
			=> WindowsFileIdentity.TryGet(candidate, out var other) && other == identity);
	}

	public static string? FindMountInside(string folder)
	{
		IEnumerable<string> mounts;
		try
		{
			mounts = [.. DriveInfo.GetDrives().Select(drive => drive.RootDirectory.FullName)];
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			mounts = [];
		}

		return FindMountInside(folder, mounts);
	}

	internal static string? FindMountInside(string folder, IEnumerable<string> mounts)
	{
		var normalized = FileSystemPaths.Normalize(folder);
		var canonical = Canonical(normalized);
		return mounts.Select(FileSystemPaths.Normalize)
			.FirstOrDefault(mount => !FileSystemPaths.AreSame(mount, normalized)
				&& !FileSystemPaths.AreSame(mount, canonical)
				&& (FileSystemPaths.IsSameOrInside(normalized, mount)
					|| FileSystemPaths.IsSameOrInside(canonical, mount)));
	}

	public static bool IsLexicallyProtected(string path)
	{
		var normalized = FileSystemPaths.Normalize(path);
		return ProtectedPaths(normalized).Any(candidate => FileSystemPaths.AreSame(candidate, normalized));
	}

	private static List<string> ProtectedPaths(string path)
	{
		var paths = new List<string>();
		var root = Path.GetPathRoot(path);
		if (!string.IsNullOrEmpty(root))
		{
			paths.Add(root);
		}

		var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		if (!string.IsNullOrEmpty(home))
		{
			for (var current = FileSystemPaths.Normalize(home);
				!string.IsNullOrEmpty(current);
				current = Path.GetDirectoryName(current))
			{
				paths.Add(current);
			}
		}

		try
		{
			paths.AddRange(DriveInfo.GetDrives().Select(drive => drive.RootDirectory.FullName));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
		}

		return paths;
	}

	private static IEnumerable<string> ExistingSelfAndAncestors(string path)
	{
		for (var current = FileSystemPaths.Normalize(path);
			!string.IsNullOrEmpty(current);
			current = Path.GetDirectoryName(current))
		{
			if (Directory.Exists(current) || File.Exists(current))
			{
				yield return current;
			}
		}
	}

	private static string? ResolveFirstLink(string full)
	{
		var root = Path.GetPathRoot(full) ?? string.Empty;
		var segments = full[root.Length..]
			.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
			.Where(segment => segment.Length > 0)
			.ToArray();
		var current = root;
		for (var index = 0; index < segments.Length; index++)
		{
			current = Path.Join(current, segments[index]);
			FileSystemInfo info = new FileInfo(current);
			string? target;
			try
			{
				target = info.LinkTarget;
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				return null;
			}

			if (target is null)
			{
				if (!info.Exists && !Directory.Exists(current))
				{
					return null;
				}

				continue;
			}

			var parent = Path.GetDirectoryName(current) ?? root;
			var resolved = Path.GetFullPath(Path.IsPathRooted(target) ? target : Path.Join(parent, target));
			return FileSystemPaths.Normalize(Path.Join([resolved, .. segments[(index + 1)..]]));
		}

		return null;
	}

	private static string MapFirmlink(string path)
	{
		if (!OperatingSystem.IsMacOS()
			|| !path.StartsWith(MacOsDataVolume + "/", StringComparison.OrdinalIgnoreCase))
		{
			return path;
		}

		var mapped = path[MacOsDataVolume.Length..];
		return Directory.Exists(mapped) || File.Exists(mapped) ? mapped : path;
	}
}
