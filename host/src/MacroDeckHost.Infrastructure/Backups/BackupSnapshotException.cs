using MacroDeckHost.Domain.Enums;

namespace MacroDeckHost.Infrastructure.Backups;

public sealed class BackupSnapshotException : Exception
{
	public BackupSnapshotException(BackupError error, string message, Exception? inner = null)
		: base(message, inner)
	{
		Error = error;
	}

	public BackupError Error { get; }
}
