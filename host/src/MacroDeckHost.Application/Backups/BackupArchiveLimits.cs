using System.Text;
using MacroDeckHost.Domain.Enums;

namespace MacroDeckHost.Application.Backups;

public static class BackupArchiveLimits
{
	public const int MaxOuterEntries = 8;

	public const int MaxManifestBytes = 256 * 1024;

	public const long MaxContentIndexBytes = 64L << 20;

	public const long MaxPayloadBytes = 32L << 30;

	public const int MaxInnerEntries = 200_000;

	// An archive also holds the manifest, the database and the content index as entries of their own.
	public const int MaxFiles = MaxInnerEntries - 3;

	public const long MaxSingleEntryBytes = 2L << 30;

	public const long MaxTotalPlaintextBytes = 32L << 30;

	public const long MaxArchiveFileBytes = 32L << 30;

	public static bool IsSafeEntryPath(string? path)
	{
		if (string.IsNullOrEmpty(path) || path.Contains('\0') || Path.IsPathRooted(path) || path.Contains('\\'))
		{
			return false;
		}

		var segments = path.Split('/');
		if (segments[0].Length >= 2 && segments[0][1] == ':' && char.IsAsciiLetter(segments[0][0]))
		{
			return false;
		}

		foreach (var segment in segments)
		{
			// A colon is an ordinary file name character on macOS and Linux, and the writer archives such
			// names; on Windows it would address a drive or an alternate data stream.
			if (segment is "" or "." or ".." || OperatingSystem.IsWindows() && segment.Contains(':'))
			{
				return false;
			}
		}

		return true;
	}

	public static bool IsRestorableEntry(string? path, BackupComponentGroup component)
	{
		return IsRestorableEntry(path, component, OperatingSystem.IsWindows());
	}

	// Windows can drop dots and spaces at the end of a name, so the rules also have to hold for the name
	// without them. Only the rules use that form, a folder that really ends in a space keeps its name.
	public static bool IsRestorableEntry(string? path, BackupComponentGroup component, bool windowsNames)
	{
		return MayRestore(path, component)
			&& (!windowsNames
				|| MayRestore(string.Join('/', path!.Split('/').Select(segment => segment.TrimEnd('.', ' '))),
					component));
	}

	/// <summary>
	/// The path, relative to <paramref name="root"/>, that the file system really uses for an entry, or
	/// null when a restore may not write there.
	/// </summary>
	public static string? ResolveRestorePath(string root, string? path, BackupComponentGroup component)
	{
		if (!IsRestorableEntry(path, component) || ResolveInside(root, path) is not { } resolved)
		{
			return null;
		}

		var relative = resolved[FullRoot(root).Length..].Replace(Path.DirectorySeparatorChar, '/');

		return IsRestorableEntry(relative, component) ? relative : null;
	}

	public static string? ResolveInside(string root, string? relativePath)
	{
		if (string.IsNullOrEmpty(relativePath) || relativePath.Contains('\0'))
		{
			return null;
		}

		var fullRoot = FullRoot(root);
		var full = Path.GetFullPath(Path.Combine(fullRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));

		return full.StartsWith(fullRoot, StringComparison.Ordinal) ? full : null;
	}

	private static string FullRoot(string root)
	{
		return Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
	}

	private static bool MayRestore(string? path, BackupComponentGroup component)
	{
		return IsSafeEntryPath(path)
			&& !IsLeftOut(path!)
			&& !IsLeftOut(FoldLetters(path!))
			&& BackupComponentGroups.Owner(path!) == component;
	}

	private static bool IsLeftOut(string path)
	{
		return BackupComponentGroups.IsExcluded(path) || BackupComponentGroups.IsSidecar(path);
	}

	// APFS opens a folder also under look-alike letters, for example a ligature instead of two letters.
	private static string FoldLetters(string path)
	{
		try
		{
			return path.Normalize(NormalizationForm.FormKC)
				.Replace("\u00DF", "ss", StringComparison.Ordinal)
				.Replace("\u1E9E", "ss", StringComparison.Ordinal);
		}
		catch (ArgumentException)
		{
			return path;
		}
	}
}
