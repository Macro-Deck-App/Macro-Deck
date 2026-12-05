using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Actions;
using MacroDeckHost.Localization;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem.Errors;

namespace MacroDeckHost.Integrations.FileSystem.Native;

internal static class FileSystemPaths
{
	public static StringComparison Comparison
		=> OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
			? StringComparison.OrdinalIgnoreCase
			: StringComparison.Ordinal;

	public static string ResolveFile(string? raw)
	{
		return Normalize(Resolve(raw, false));
	}

	public static string ResolveFolder(string? raw)
	{
		return Normalize(Resolve(raw, true));
	}

	public static string ResolveFileToChange(string? raw)
	{
		EnsureNoEmptySegment(raw);
		return Resolve(raw, false);
	}

	public static string ResolveFolderToChange(string? raw)
	{
		EnsureNoEmptySegment(raw);
		return Resolve(raw, true);
	}

	public static string? TryResolveFolder(string? raw)
	{
		try
		{
			return ResolveFolder(raw);
		}
		catch (FileSystemActionException)
		{
			return null;
		}
	}

	public static string Normalize(string fullPath)
	{
		var trimmed = Path.TrimEndingDirectorySeparator(fullPath);
		return trimmed.Length == 0 ? fullPath : trimmed;
	}

	public static bool AreSame(string first, string second)
	{
		return string.Equals(Normalize(first), Normalize(second), Comparison);
	}

	public static bool IsSameOrInside(string folder, string candidate)
	{
		var parent = Normalize(folder);
		var child = Normalize(candidate);
		if (string.Equals(parent, child, Comparison))
		{
			return true;
		}

		var prefix = Path.EndsInDirectorySeparator(parent) ? parent : parent + Path.DirectorySeparatorChar;
		return child.StartsWith(prefix, Comparison);
	}

	public static void EnsureNotProtected(string fullPath)
	{
		var isProtected = PathIdentity.IsLink(fullPath)
			? PathIdentity.IsLexicallyProtected(fullPath)
			: PathIdentity.IsProtected(fullPath);
		if (isProtected)
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.InvalidParameter, Strings.Protected(fullPath));
		}
	}

	public static bool HasEmptySegment(string text)
	{
		var rest = text;
		if (OperatingSystem.IsWindows() && rest.StartsWith(@"\\?\", StringComparison.Ordinal))
		{
			rest = rest[4..];
		}

		var root = Path.GetPathRoot(rest) ?? string.Empty;
		rest = rest[root.Length..];
		if (root.Length > 0 && !Path.EndsInDirectorySeparator(root) && rest.Length > 0 && IsSeparator(rest[0]))
		{
			rest = rest[1..];
		}

		if (rest.Length == 0)
		{
			return false;
		}

		return rest.Split(SeparatorChars())
			.Any(segment => segment.Length == 0 || segment == "..");
	}

	public static string ValidateName(string? raw)
	{
		var name = raw?.Trim() ?? string.Empty;
		if (name.Length == 0
			|| name is "." or ".."
			|| name.IndexOfAny(['/', '\\']) >= 0
			|| name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.InvalidParameter, Strings.InvalidName(name));
		}

		return name;
	}

	private static void EnsureNoEmptySegment(string? raw)
	{
		var text = raw?.Trim() ?? string.Empty;
		if (text.Length > 0 && HasEmptySegment(text))
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.InvalidParameter, Strings.PathHasEmptySegment(text));
		}
	}

	private static bool IsSeparator(char character)
	{
		return character == '/' || OperatingSystem.IsWindows() && character == '\\';
	}

	private static char[] SeparatorChars()
	{
		return OperatingSystem.IsWindows() ? ['/', '\\'] : ['/'];
	}

	private static string Resolve(string? raw, bool folder)
	{
		var text = raw?.Trim() ?? string.Empty;
		if (text.Length == 0)
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.InvalidParameter, Strings.NoPath());
		}

		text = ExpandHome(text);
		if (!Path.IsPathFullyQualified(text))
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.InvalidParameter,
				folder
					? Strings.FolderPathNotAbsolute()
					: AppStrings.Integrations.Variables.Errors.FilePathNotAbsolute());
		}

		try
		{
			return Path.GetFullPath(text);
		}
		catch (Exception exception) when (exception is ArgumentException
			or NotSupportedException
			or PathTooLongException)
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.InvalidParameter, Strings.InvalidPath(text));
		}
	}

	private static string ExpandHome(string text)
	{
		if (text != "~"
			&& !text.StartsWith("~/", StringComparison.Ordinal)
			&& !text.StartsWith("~\\", StringComparison.Ordinal))
		{
			return text;
		}

		var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		return text.Length == 1 ? home : Path.Join(home, text[2..]);
	}
}
