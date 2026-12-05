namespace MacroDeckHost.Integrations.FileSystem.Native;

internal enum TrashOutcome
{
	Moved,
	Unavailable
}

internal interface ITrash
{
	Task<TrashOutcome> MoveToTrashAsync(string path, CancellationToken cancellationToken);
}

internal sealed class UnavailableTrash : ITrash
{
	public Task<TrashOutcome> MoveToTrashAsync(string path, CancellationToken cancellationToken)
	{
		return Task.FromResult(TrashOutcome.Unavailable);
	}
}

internal static class TrashFactory
{
	public static ITrash Create()
	{
		if (OperatingSystem.IsWindows())
		{
			return new WindowsTrash();
		}

		if (OperatingSystem.IsMacOS())
		{
			return new MacOsTrash();
		}

		return OperatingSystem.IsLinux() ? new LinuxTrash() : new UnavailableTrash();
	}
}
