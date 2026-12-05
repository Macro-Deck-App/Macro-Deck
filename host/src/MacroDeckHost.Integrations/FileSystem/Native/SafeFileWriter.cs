using MacroDeckHost.Integrations.FileSystem.Actions;

namespace MacroDeckHost.Integrations.FileSystem.Native;

internal static class SafeFileWriter
{
	public static async Task ReplaceAsync(
		string path,
		byte[] content,
		OwnChanges own,
		CancellationToken cancellationToken)
	{
		if (PathIdentity.IsLink(path))
		{
			throw FileSystemErrors.DestinationIsLink(path);
		}

		var temp = Path.Join(Path.GetDirectoryName(path),
			"." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp");
		using var registration = own.Begin(temp);
		try
		{
			await using (var stream = new FileStream(temp,
				FileMode.CreateNew,
				FileAccess.Write,
				FileShare.None,
				4096,
				true))
			{
				await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
			}

			Swap(temp, path);
		}
		catch
		{
			TryDelete(temp);
			throw;
		}
	}

	private static void Swap(string temp, string path)
	{
		if (!File.Exists(path))
		{
			File.Move(temp, path, false);
			return;
		}

		if (OperatingSystem.IsWindows())
		{
			File.Replace(temp, path, null);
			return;
		}

		File.SetUnixFileMode(temp, File.GetUnixFileMode(path));
		File.Move(temp, path, true);
	}

	private static void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
		}
	}
}
