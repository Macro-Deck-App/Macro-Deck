using MacroDeckHost.Infrastructure.Backups;

namespace MacroDeckHost.Tests.UnitTests.Backups;

internal sealed class InMemoryBackupTimingHistory : IBackupTimingHistory
{
	private BackupTimingProfile? _profile;

	public BackupTimingProfile? Latest()
	{
		return _profile;
	}

	public void Record(BackupTimingProfile profile)
	{
		_profile = profile;
	}
}
