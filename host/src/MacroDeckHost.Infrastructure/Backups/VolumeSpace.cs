using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MacroDeckHost.Infrastructure.Backups;

internal static class VolumeSpace
{
	private const double SafetyFactor = 1.2;

	// The volume that holds the folder, not the drive it is written under: a data folder can sit on a
	// mounted volume or a share. What cannot be measured counts as unlimited, so it never blocks a backup.
	public static long Available(string path)
	{
		try
		{
			var directory = NearestExisting(Path.GetFullPath(path));
			if (OperatingSystem.IsWindows())
			{
				return AvailableOnWindows(directory);
			}

			var drive = new DriveInfo(directory);

			return drive.TotalSize > 0 ? drive.AvailableFreeSpace : long.MaxValue;
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
		{
			return long.MaxValue;
		}
	}

	public static bool Holds(long available, long bytes)
	{
		return available >= bytes * SafetyFactor;
	}

	private static string NearestExisting(string path)
	{
		var directory = path;
		while (!Directory.Exists(directory) && Path.GetDirectoryName(directory) is { } parent)
		{
			directory = parent;
		}

		return directory;
	}

	[SupportedOSPlatform("windows")]
	private static long AvailableOnWindows(string directory)
	{
		var folder = Path.TrimEndingDirectorySeparator(directory) + Path.DirectorySeparatorChar;

		return GetDiskFreeSpaceExW(folder, out var available, out _, out _)
			? (long)Math.Min(available, long.MaxValue)
			: long.MaxValue;
	}

	[SupportedOSPlatform("windows")]
	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool GetDiskFreeSpaceExW(
		string directoryName,
		out ulong freeBytesAvailable,
		out ulong totalNumberOfBytes,
		out ulong totalNumberOfFreeBytes);
}
