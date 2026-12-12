using System.Diagnostics;

namespace MacroDeckHost.Integrations.FileSystem.Native;

internal sealed class LinuxTrash : ITrash
{
	private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

	private readonly string? _gio;

	public LinuxTrash()
		: this(FindOnPath("gio"))
	{
	}

	internal LinuxTrash(string? gio)
	{
		_gio = gio;
	}

	public async Task<TrashOutcome> MoveToTrashAsync(string path, CancellationToken cancellationToken)
	{
		if (_gio is null)
		{
			return TrashOutcome.Unavailable;
		}

		var start = new ProcessStartInfo(_gio)
		{
			RedirectStandardError = true,
			RedirectStandardOutput = true,
			UseShellExecute = false
		};
		start.ArgumentList.Add("trash");
		start.ArgumentList.Add("--");
		start.ArgumentList.Add(path);

		using var process = Process.Start(start);
		if (process is null)
		{
			return TrashOutcome.Unavailable;
		}

		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeout.CancelAfter(_timeout);
		using var standardOutput = process.StandardOutput;
		using var standardError = process.StandardError;
		try
		{
			var drain = Task.WhenAll(standardOutput.ReadToEndAsync(timeout.Token),
				standardError.ReadToEndAsync(timeout.Token));
			await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
			await drain.ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
			process.Kill(true);
			throw;
		}

		return process.ExitCode == 0 && !File.Exists(path) && !Directory.Exists(path)
			? TrashOutcome.Moved
			: TrashOutcome.Unavailable;
	}

	private static string? FindOnPath(string tool)
	{
		var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
		return path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
			.Select(folder => Path.Join(folder, tool))
			.FirstOrDefault(File.Exists);
	}
}
