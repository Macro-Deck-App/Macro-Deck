using MacroDeckHost.Domain.Enums;

namespace MacroDeckHost.Infrastructure.Backups.Store;

public sealed class BackupStoreException : Exception
{
	public BackupStoreException(BackupError error, string message)
		: base(message)
	{
		Error = error;
	}

	public BackupError Error { get; }
}
