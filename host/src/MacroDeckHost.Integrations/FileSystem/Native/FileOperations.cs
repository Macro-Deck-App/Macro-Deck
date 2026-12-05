using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Actions;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem.Errors;

namespace MacroDeckHost.Integrations.FileSystem.Native;

internal static class FileOperations
{
	private const int UnixCrossDevice = 18;
	private const int WindowsNotSameDevice = unchecked((int)0x80070011);

	public static void RequireFile(string path)
	{
		if (Directory.Exists(path))
		{
			throw FileSystemErrors.NotAFile(path);
		}

		if (!File.Exists(path))
		{
			throw FileSystemErrors.FileNotFound(path);
		}
	}

	public static void RequireFolder(string path)
	{
		if (File.Exists(path))
		{
			throw FileSystemErrors.NotAFolder(path);
		}

		if (!Directory.Exists(path))
		{
			throw FileSystemErrors.FolderNotFound(path);
		}
	}

	public static void RequireParent(string path)
	{
		var parent = Path.GetDirectoryName(FileSystemPaths.Normalize(path));
		if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
		{
			throw FileSystemErrors.FolderNotFound(parent);
		}
	}

	public static string TargetFor(string source, string destination)
	{
		return Directory.Exists(destination) && !FileSystemPaths.AreSame(source, destination)
			? Path.Join(destination, Path.GetFileName(FileSystemPaths.Normalize(source)))
			: destination;
	}

	public static bool IsCaseOnlyRename(string source, string target)
	{
		return FileSystemPaths.AreSame(source, target)
			&& !string.Equals(FileSystemPaths.Normalize(source),
				FileSystemPaths.Normalize(target),
				StringComparison.Ordinal);
	}

	public static bool IsCrossDevice(IOException exception)
	{
		return OperatingSystem.IsWindows()
			? exception.HResult == WindowsNotSameDevice
			: exception.HResult == UnixCrossDevice;
	}

	public static void CopyFile(string source, string target, string ifExists)
	{
		RequireFile(source);
		RequireParent(target);
		if (Directory.Exists(target) || FileSystemPaths.AreSame(source, target))
		{
			throw FileSystemErrors.AlreadyExists(target);
		}

		if (!MayWriteFile(source, target, ifExists))
		{
			return;
		}

		if (ifExists == FileSystemParameters.IfExistsOverwrite)
		{
			File.Copy(source, target, true);
			return;
		}

		CopyFileOrKeep(source, target, ifExists);
	}

	public static void MoveFile(string source, string target, string ifExists)
	{
		RequireFile(source);
		RequireParent(target);
		if (string.Equals(source, target, StringComparison.Ordinal))
		{
			return;
		}

		if (IsCaseOnlyRename(source, target))
		{
			File.Move(source, target);
			return;
		}

		if (Directory.Exists(target))
		{
			throw FileSystemErrors.AlreadyExists(target);
		}

		if (MayWriteFile(source, target, ifExists))
		{
			File.Move(source, target, ifExists == FileSystemParameters.IfExistsOverwrite);
		}
	}

	public static void CopyFolder(
		string source,
		string target,
		string ifExists,
		bool merge,
		CancellationToken cancellationToken)
	{
		RequireFolder(source);
		FileSystemPaths.EnsureNotProtected(source);

		if (PathIdentity.IsSameOrInside(source, target))
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.InvalidParameter, Strings.IntoItself(source));
		}

		RequireParent(target);
		var targetIsLink = PathIdentity.IsLink(target);
		if (File.Exists(target) && !targetIsLink)
		{
			throw FileSystemErrors.AlreadyExists(target);
		}

		var targetExisted = targetIsLink || Directory.Exists(target);
		if (targetExisted && !merge)
		{
			throw FileSystemErrors.AlreadyExists(target);
		}

		if (targetIsLink)
		{
			throw FileSystemErrors.DestinationIsLink(target);
		}

		var items = TreeWalker.Walk(source, cancellationToken);
		if (targetExisted)
		{
			EnsureMergeIsSafe(source, target, items, ifExists);
		}

		CopyTree(source, target, items, ifExists, cancellationToken);
	}

	public static void MoveFolder(
		string source,
		string target,
		Action<string, string> moveDirectory,
		CancellationToken cancellationToken)
	{
		RequireFolder(source);
		FileSystemPaths.EnsureNotProtected(source);
		if (string.Equals(source, target, StringComparison.Ordinal))
		{
			return;
		}

		if (IsCaseOnlyRename(source, target))
		{
			moveDirectory(source, target);
			return;
		}

		if (PathIdentity.IsSameOrInside(source, target))
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.InvalidParameter, Strings.IntoItself(source));
		}

		if (File.Exists(target) || Directory.Exists(target) || PathIdentity.IsLink(target))
		{
			throw FileSystemErrors.AlreadyExists(target);
		}

		RequireParent(target);

		// Directory.Move refuses differing drive letters before it tries, so Windows decides up front.
		if (OperatingSystem.IsWindows()
			&& !string.Equals(Path.GetPathRoot(source),
				Path.GetPathRoot(target),
				StringComparison.OrdinalIgnoreCase))
		{
			MoveAcrossVolumes(source, target, cancellationToken);
			return;
		}

		try
		{
			moveDirectory(source, target);
		}
		catch (IOException exception) when (IsCrossDevice(exception))
		{
			MoveAcrossVolumes(source, target, cancellationToken);
		}
	}

	public static async Task DeleteFileAsync(
		string path,
		string mode,
		ITrash trash,
		CancellationToken cancellationToken)
	{
		RequireFile(path);
		if (mode == FileSystemParameters.DeletePermanently)
		{
			File.Delete(path);
			return;
		}

		await MoveToTrashAsync(path, trash, cancellationToken).ConfigureAwait(false);
	}

	public static async Task DeleteFolderAsync(
		string path,
		bool includeContents,
		string mode,
		ITrash trash,
		CancellationToken cancellationToken)
	{
		RequireFolder(path);
		if (PathIdentity.IsLink(path))
		{
			await DeleteFolderLinkAsync(path, mode, trash, cancellationToken).ConfigureAwait(false);
			return;
		}

		FileSystemPaths.EnsureNotProtected(path);
		if (!includeContents && TreeWalker.HasEntries(path))
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.ProviderRejected, Strings.FolderNotEmpty(path));
		}

		if (mode != FileSystemParameters.DeletePermanently)
		{
			await MoveToTrashAsync(path, trash, cancellationToken).ConfigureAwait(false);
			return;
		}

		if (includeContents)
		{
			EnsureNoMountInside(path);
			TreeWalker.Walk(path, cancellationToken);
		}

		Directory.Delete(path, includeContents);
	}

	private static async Task DeleteFolderLinkAsync(
		string path,
		string mode,
		ITrash trash,
		CancellationToken cancellationToken)
	{
		if (PathIdentity.IsLexicallyProtected(path))
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.InvalidParameter, Strings.Protected(path));
		}

		if (mode != FileSystemParameters.DeletePermanently)
		{
			await MoveToTrashAsync(path, trash, cancellationToken).ConfigureAwait(false);
			return;
		}

		// A junction or directory link needs RemoveDirectory on Windows; elsewhere unlink removes only the link.
		if (OperatingSystem.IsWindows())
		{
			Directory.Delete(path, false);
		}
		else
		{
			File.Delete(path);
		}
	}

	private static bool MayWriteFile(string source, string target, string ifExists)
	{
		var isLink = PathIdentity.IsLink(target);
		if (!isLink && !File.Exists(target))
		{
			return true;
		}

		if (ifExists == FileSystemParameters.IfExistsKeep)
		{
			return false;
		}

		if (ifExists != FileSystemParameters.IfExistsOverwrite)
		{
			throw FileSystemErrors.AlreadyExists(target);
		}

		if (isLink)
		{
			throw FileSystemErrors.DestinationIsLink(target);
		}

		if (IsSameFile(source, target))
		{
			throw FileSystemErrors.AlreadyExists(target);
		}

		return true;
	}

	private static bool IsSameFile(string first, string second)
	{
		if (FileSystemPaths.AreSame(PathIdentity.Canonical(first), PathIdentity.Canonical(second)))
		{
			return true;
		}

		return OperatingSystem.IsWindows()
			&& WindowsFileIdentity.TryGet(first, out var firstId)
			&& WindowsFileIdentity.TryGet(second, out var secondId)
			&& firstId == secondId;
	}

	private static void EnsureMergeIsSafe(
		string source,
		string target,
		IReadOnlyList<FileSystemItem> items,
		string ifExists)
	{
		foreach (var item in items)
		{
			var mapped = Map(source, target, item.FullPath);
			if (PathIdentity.IsLink(mapped))
			{
				throw FileSystemErrors.DestinationIsLink(mapped);
			}

			var clash = item.IsFolder
				? File.Exists(mapped)
				: Directory.Exists(mapped)
				|| File.Exists(mapped) && ifExists == FileSystemParameters.IfExistsFail;
			if (clash)
			{
				throw FileSystemErrors.AlreadyExists(mapped);
			}
		}
	}

	private static async Task MoveToTrashAsync(string path, ITrash trash, CancellationToken cancellationToken)
	{
		var outcome = await trash.MoveToTrashAsync(path, cancellationToken).ConfigureAwait(false);
		if (outcome != TrashOutcome.Moved)
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.Unavailable, Strings.TrashUnavailable(path));
		}
	}

	// A mount point is not a link on macOS and Linux, so recursing would reach the other drive's files.
	private static void EnsureNoMountInside(string folder)
	{
		if (PathIdentity.FindMountInside(folder) is { } mount)
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.ProviderRejected, Strings.ContainsDrive(folder, mount));
		}
	}

	private static void MoveAcrossVolumes(string source, string target, CancellationToken cancellationToken)
	{
		if (PathIdentity.IsLink(source))
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.ProviderRejected, Strings.LinkBlocksMove(source));
		}

		EnsureNoMountInside(source);
		var items = TreeWalker.Walk(source, cancellationToken);
		if (items.FirstOrDefault(entry => entry.IsLink) is { IsLink: true } link)
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.ProviderRejected, Strings.LinkBlocksMove(link.FullPath));
		}

		var created = new List<(string Path, bool IsFolder)>();
		var copied = new List<CopiedFile>();
		try
		{
			CreateFolderExclusive(target, created);
			foreach (var item in items)
			{
				cancellationToken.ThrowIfCancellationRequested();
				var mapped = Map(source, target, item.FullPath);
				if (item.IsFolder)
				{
					CreateFolderExclusive(mapped, created);
					continue;
				}

				var before = new FileInfo(item.FullPath);
				var copy = new CopiedFile(item.FullPath, before.Length, before.LastWriteTimeUtc);
				CopyFileExclusive(item.FullPath, mapped);
				created.Add((mapped, false));
				if (new FileInfo(mapped).Length == copy.Length)
				{
					copied.Add(copy);
				}
			}
		}
		catch
		{
			RemoveCreated(created);
			throw;
		}

		var complete = copied.Count == items.Count(entry => !entry.IsFolder);
		complete &= RemoveCopiedSource(source, items, copied);
		if (!complete)
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.ProviderError, Strings.MovePartlyLeft(source));
		}
	}

	private static bool RemoveCopiedSource(string source, IReadOnlyList<FileSystemItem> items, List<CopiedFile> copied)
	{
		// Only what the snapshot held and the copy verified is deleted, and folders only once empty, so
		// anything that appeared during the move stays where it is.
		var complete = true;
		foreach (var file in copied)
		{
			var current = new FileInfo(file.Path);
			if (!current.Exists || current.Length != file.Length || current.LastWriteTimeUtc != file.LastWriteTimeUtc)
			{
				complete = false;
				continue;
			}

			complete &= TryDelete(file.Path, false);
		}

		var folders = items.Where(entry => entry.IsFolder).Select(entry => entry.FullPath).Reverse().Append(source);
		foreach (var folder in folders)
		{
			complete &= TryDelete(folder, true);
		}

		return complete;
	}

	private static void CreateFolderExclusive(string path, List<(string Path, bool IsFolder)> created)
	{
		if (Directory.Exists(path) || File.Exists(path) || PathIdentity.IsLink(path))
		{
			throw FileSystemErrors.AlreadyExists(path);
		}

		Directory.CreateDirectory(path);
		created.Add((path, true));
	}

	private static void CopyFileExclusive(string source, string target)
	{
		try
		{
			File.Copy(source, target, false);
		}
		catch (IOException) when (File.Exists(target) || PathIdentity.IsLink(target))
		{
			throw FileSystemErrors.AlreadyExists(target);
		}
	}

	private static void CopyFileOrKeep(string source, string target, string ifExists)
	{
		try
		{
			CopyFileExclusive(source, target);
		}
		catch (FileSystemActionException) when (ifExists == FileSystemParameters.IfExistsKeep)
		{
		}
	}

	private static void RemoveCreated(List<(string Path, bool IsFolder)> created)
	{
		for (var index = created.Count - 1; index >= 0; index--)
		{
			var (path, isFolder) = created[index];
			TryDelete(path, isFolder);
		}
	}

	private static bool TryDelete(string path, bool isFolder)
	{
		try
		{
			if (isFolder)
			{
				Directory.Delete(path, false);
			}
			else
			{
				File.Delete(path);
			}

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}

	private static void CopyTree(
		string source,
		string target,
		IReadOnlyList<FileSystemItem> items,
		string ifExists,
		CancellationToken cancellationToken)
	{
		Directory.CreateDirectory(target);
		foreach (var item in items)
		{
			cancellationToken.ThrowIfCancellationRequested();
			var mapped = Map(source, target, item.FullPath);
			if (item.IsFolder)
			{
				if (!item.IsLink)
				{
					Directory.CreateDirectory(mapped);
				}

				continue;
			}

			if (ifExists != FileSystemParameters.IfExistsOverwrite)
			{
				CopyFileOrKeep(item.FullPath, mapped, ifExists);
				continue;
			}

			if (PathIdentity.IsLink(mapped))
			{
				throw FileSystemErrors.DestinationIsLink(mapped);
			}

			File.Copy(item.FullPath, mapped, true);
		}
	}

	private static string Map(string source, string target, string item)
	{
		return Path.Join(target, Path.GetRelativePath(source, item));
	}

	private sealed record CopiedFile(string Path, long Length, DateTime LastWriteTimeUtc);
}
