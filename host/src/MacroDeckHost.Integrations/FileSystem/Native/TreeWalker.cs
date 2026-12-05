using System.IO.Enumeration;
using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Actions;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem.Errors;

namespace MacroDeckHost.Integrations.FileSystem.Native;

internal readonly record struct FileSystemItem(
	string FullPath,
	string Name,
	bool IsFolder,
	bool IsLink,
	DateTime LastWriteTimeUtc,
	long Length);

internal static class TreeWalker
{
	public const int EntryLimit = 10_000;
	public const int SearchLimit = 100_000;

	public static IReadOnlyList<FileSystemItem> Walk(string root, CancellationToken cancellationToken)
	{
		return Collect(Enumerate(root, true, false),
			EntryLimit,
			() => Strings.TooManyEntries(root, EntryLimit),
			cancellationToken);
	}

	public static IReadOnlyList<FileSystemItem> Search(string root, bool recursive, CancellationToken cancellationToken)
	{
		return Search(root, recursive, SearchLimit, cancellationToken);
	}

	public static IReadOnlyList<FileSystemItem> Search(
		string root,
		bool recursive,
		int limit,
		CancellationToken cancellationToken)
	{
		return Collect(Enumerate(root, recursive, true),
			recursive ? limit : int.MaxValue,
			() => Strings.TooManyToSearch(root, limit),
			cancellationToken);
	}

	public static bool HasEntries(string folder)
	{
		using var entries = Directory.EnumerateFileSystemEntries(folder,
				"*",
				new EnumerationOptions { AttributesToSkip = 0 })
			.GetEnumerator();
		return entries.MoveNext();
	}

	private static FileSystemEnumerable<FileSystemItem> Enumerate(string root, bool recursive, bool skipInaccessible)
	{
		var options = new EnumerationOptions
		{
			RecurseSubdirectories = recursive,
			AttributesToSkip = 0,
			IgnoreInaccessible = skipInaccessible,
			ReturnSpecialDirectories = false
		};
		return new FileSystemEnumerable<FileSystemItem>(root,
			(ref entry) => new FileSystemItem(entry.ToFullPath(),
				entry.FileName.ToString(),
				entry.IsDirectory,
				IsLink(ref entry),
				entry.LastWriteTimeUtc.UtcDateTime,
				entry.IsDirectory ? 0 : entry.Length),
			options)
		{
			ShouldRecursePredicate = (ref entry) => !IsLink(ref entry)
		};
	}

	private static bool IsLink(ref FileSystemEntry entry)
	{
		if ((entry.Attributes & FileAttributes.ReparsePoint) == 0)
		{
			return false;
		}

		// A cloud placeholder is a reparse point too, but only a symbolic link or junction counts as a link.
		// One that cannot be read is treated as a link, so it is never followed or moved.
		try
		{
			return entry.ToFileSystemInfo().LinkTarget is not null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return true;
		}
	}

	private static List<FileSystemItem> Collect(
		IEnumerable<FileSystemItem> entries,
		int limit,
		Func<LocalizedText> tooMany,
		CancellationToken cancellationToken)
	{
		var items = new List<FileSystemItem>();
		foreach (var item in entries)
		{
			cancellationToken.ThrowIfCancellationRequested();
			if (items.Count == limit)
			{
				throw FileSystemErrors.Fail(ActionErrorCodes.InvalidParameter, tooMany());
			}

			items.Add(item);
		}

		return items;
	}
}
