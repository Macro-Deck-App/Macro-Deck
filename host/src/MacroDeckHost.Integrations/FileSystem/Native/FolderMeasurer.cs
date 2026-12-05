using MacroDeckHost.Integrations.FileSystem.Actions;

namespace MacroDeckHost.Integrations.FileSystem.Native;

internal enum FolderSizeState
{
	Measured,
	Missing,
	Denied,
	TooLarge,
	Failed
}

internal sealed record FolderSize(FolderSizeState State, long Bytes, int Files)
{
	public static FolderSize Problem(FolderSizeState state)
	{
		return new FolderSize(state, 0, 0);
	}
}

// Read only: it enumerates entries and their metadata and never opens a file or changes anything.
internal static class FolderMeasurer
{
	public static FolderSize Measure(string folder, CancellationToken cancellationToken)
	{
		return Measure(folder, TreeWalker.SearchLimit, cancellationToken);
	}

	internal static FolderSize Measure(string folder, int limit, CancellationToken cancellationToken)
	{
		if (!Directory.Exists(folder))
		{
			return FolderSize.Problem(FolderSizeState.Missing);
		}

		try
		{
			ProbeRoot(folder);
			var items = TreeWalker.Search(folder, true, limit, cancellationToken);
			long bytes = 0;
			var files = 0;
			foreach (var item in items.Where(item => item is { IsFolder: false, IsLink: false }))
			{
				bytes += item.Length;
				files++;
			}

			return new FolderSize(FolderSizeState.Measured, bytes, files);
		}
		catch (FileSystemActionException)
		{
			return FolderSize.Problem(FolderSizeState.TooLarge);
		}
		catch (UnauthorizedAccessException)
		{
			return FolderSize.Problem(FolderSizeState.Denied);
		}
		catch (DirectoryNotFoundException)
		{
			return FolderSize.Problem(FolderSizeState.Missing);
		}
		catch (IOException)
		{
			return FolderSize.Problem(FolderSizeState.Failed);
		}
	}

	// The recursive walk skips what it cannot read, so an unreadable root has to be caught here: it would
	// otherwise measure as an empty folder of 0 bytes.
	private static void ProbeRoot(string folder)
	{
		using var entries = Directory.EnumerateFileSystemEntries(folder,
				"*",
				new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false })
			.GetEnumerator();
		entries.MoveNext();
	}
}
