using MacroDeckHost.Domain.Enums;
using SecureSnapshot;

namespace MacroDeckHost.Infrastructure.Backups.Store;

// An IOException, so the library treats a failing provider as failing storage and not as damage.
public sealed class BackupStoreException : IOException
{
	public BackupStoreException(BackupError error, string message)
		: base(message)
	{
		Error = error;
	}

	public BackupError Error { get; }
}

internal static class BackupErrors
{
	// The library refuses the id of a backup in a store folder somebody renamed or copied.
	public static bool IsUnaddressable(ArgumentException exception)
	{
		return exception.ParamName == "storageId";
	}

	public static BackupError Of(SecureSnapshotException exception)
	{
		return exception.Error switch
		{
			SecureSnapshotError.WrongKey => BackupError.RecoveryKeyInvalid,
			SecureSnapshotError.Corrupt or SecureSnapshotError.Truncated => BackupError.IntegrityFailure,
			SecureSnapshotError.Unsupported => BackupError.UnsupportedEncryption,
			SecureSnapshotError.TooLarge => BackupError.TooLarge,
			_ => BackupError.InvalidArchive
		};
	}
}
