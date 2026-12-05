using System.Text;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.FileSystem.Actions;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem.Errors;

namespace MacroDeckHost.Integrations.FileSystem.Native;

internal static class TextFileReader
{
	public const int ByteLimit = 1024 * 1024;

	private const int SharingRetries = 3;

	private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
	private static readonly TimeSpan _retryDelay = TimeSpan.FromMilliseconds(100);

	public static async Task<string> ReadAsync(string path, CancellationToken cancellationToken)
	{
		if (Directory.Exists(path))
		{
			throw FileSystemErrors.NotAFile(path);
		}

		if (!File.Exists(path))
		{
			throw FileSystemErrors.FileNotFound(path);
		}

		// Opening a FIFO or an unreachable share can block indefinitely, so the read runs detached
		// and only the wait honours the timeout.
		var read = Task.Run(() => ReadWithRetriesAsync(path, cancellationToken), CancellationToken.None);
		try
		{
			return await read.WaitAsync(_timeout, cancellationToken).ConfigureAwait(false);
		}
		catch (TimeoutException)
		{
			throw FileSystemErrors.Fail(ActionErrorCodes.Timeout, Strings.ReadTimedOut(path));
		}
	}

	private static async Task<string> ReadWithRetriesAsync(string path, CancellationToken cancellationToken)
	{
		for (var attempt = 0;; attempt++)
		{
			try
			{
				return await ReadOnceAsync(path, cancellationToken).ConfigureAwait(false);
			}
			catch (IOException exception) when (FileSystemErrors.IsSharingViolation(exception)
				&& attempt < SharingRetries)
			{
				await Task.Delay(_retryDelay, cancellationToken).ConfigureAwait(false);
			}
		}
	}

	private static async Task<string> ReadOnceAsync(string path, CancellationToken cancellationToken)
	{
		await using var stream = new FileStream(path,
			FileMode.Open,
			FileAccess.Read,
			FileShare.ReadWrite | FileShare.Delete,
			4096,
			FileOptions.Asynchronous);
		if (!stream.CanSeek)
		{
			throw FileSystemErrors.NotAFile(path);
		}

		if (stream.Length > ByteLimit)
		{
			throw TooLarge(path);
		}

		var buffer = new byte[ByteLimit + 1];
		var total = 0;
		while (total < buffer.Length)
		{
			var count = await stream.ReadAsync(buffer.AsMemory(total), cancellationToken).ConfigureAwait(false);
			if (count == 0)
			{
				break;
			}

			total += count;
		}

		if (total > ByteLimit)
		{
			throw TooLarge(path);
		}

		using var reader = new StreamReader(new MemoryStream(buffer, 0, total), new UTF8Encoding(false), true);
		return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
	}

	private static FileSystemActionException TooLarge(string path)
	{
		return FileSystemErrors.Fail(ActionErrorCodes.InvalidParameter, Strings.FileTooLarge(path));
	}
}
