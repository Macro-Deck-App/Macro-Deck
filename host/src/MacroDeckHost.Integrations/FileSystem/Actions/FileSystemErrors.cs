using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using Serilog;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem.Errors;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal static class FileSystemErrors
{
	private const int SharingViolation = 32;
	private const int LockViolation = 33;

	public static FileSystemActionException Fail(string code, LocalizedText message)
	{
		return new FileSystemActionException(ActionResult.Failed(code, message));
	}

	public static FileSystemActionException FileNotFound(string path)
	{
		return Fail(ActionErrorCodes.NotFound, Strings.FileNotFound(path));
	}

	public static FileSystemActionException FolderNotFound(string path)
	{
		return Fail(ActionErrorCodes.NotFound, Strings.FolderNotFound(path));
	}

	public static FileSystemActionException AlreadyExists(string path)
	{
		return Fail(ActionErrorCodes.ProviderRejected, Strings.AlreadyExists(path));
	}

	public static FileSystemActionException DestinationIsLink(string path)
	{
		return Fail(ActionErrorCodes.ProviderRejected, Strings.DestinationIsLink(path));
	}

	public static FileSystemActionException NotAFile(string path)
	{
		return Fail(ActionErrorCodes.InvalidParameter, Strings.NotAFile(path));
	}

	public static FileSystemActionException NotAFolder(string path)
	{
		return Fail(ActionErrorCodes.InvalidParameter, Strings.NotAFolder(path));
	}

	public static bool IsSharingViolation(IOException exception)
	{
		return OperatingSystem.IsWindows()
			&& (exception.HResult & 0xFFFF) is SharingViolation or LockViolation;
	}

	public static ActionResult From(Exception exception, string? path, ILogger logger)
	{
		var shown = string.IsNullOrWhiteSpace(path) ? "-" : path.Trim();
		switch (exception)
		{
			case FileNotFoundException or DirectoryNotFoundException:
				return ActionResult.Failed(ActionErrorCodes.NotFound, Strings.PathNotFound(shown));
			case UnauthorizedAccessException:
				return ActionResult.Failed(ActionErrorCodes.PermissionDenied, Strings.AccessDenied(shown));
			case PathTooLongException or NotSupportedException or ArgumentException:
				return ActionResult.Failed(ActionErrorCodes.InvalidParameter, Strings.InvalidPath(shown));
			case IOException io when IsSharingViolation(io):
				return ActionResult.Failed(ActionErrorCodes.ProviderError, Strings.InUse(shown));
			default:
				logger.Warning("A file system action on {Path} failed with {ExceptionType}: {Message}",
					shown,
					exception.GetType().Name,
					exception.Message);
				return ActionResult.Failed(ActionErrorCodes.ProviderError, Strings.Failed(shown));
		}
	}
}
