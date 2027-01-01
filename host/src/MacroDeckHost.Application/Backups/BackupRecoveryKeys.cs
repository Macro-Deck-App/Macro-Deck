using SecureSnapshot;

namespace MacroDeckHost.Application.Backups;

// Needs nothing but the key itself: the key ring unlock path runs when the database and every
// protector are unreadable.
public static class BackupRecoveryKeys
{
	public const int KeyBytes = RecoveryKey.Length;

	public static RecoveryKey Open(ReadOnlySpan<byte> key)
	{
		return RecoveryKey.FromBytes(BackupFormat.Current, key);
	}

	public static string IdOf(ReadOnlySpan<byte> key)
	{
		using var opened = Open(key);

		return opened.Id;
	}

	public static string Export(ReadOnlySpan<byte> key)
	{
		using var opened = Open(key);

		return opened.Export();
	}

	public static bool TryParse(string? text, out byte[] key)
	{
		if (!RecoveryKey.TryParse(BackupFormat.Current, text, out var parsed, out _))
		{
			key = [];

			return false;
		}

		using (parsed)
		{
			key = new byte[KeyBytes];
			parsed.CopyTo(key);

			return true;
		}
	}
}
