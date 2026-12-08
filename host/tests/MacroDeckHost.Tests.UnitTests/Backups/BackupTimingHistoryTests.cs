using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Serilog.Core;

namespace MacroDeckHost.Tests.UnitTests.Backups;

[TestFixture]
public class BackupTimingHistoryTests
{
	private TestPaths _paths = null!;

	[SetUp]
	public void SetUp()
	{
		_paths = new TestPaths();
		Directory.CreateDirectory(_paths.BackupsDirectory);
	}

	[TearDown]
	public void TearDown()
	{
		_paths.Cleanup();
	}

	[Test]
	public void The_timings_of_a_backup_are_still_known_after_a_restart()
	{
		var profile = new BackupTimingProfile(1000, [new BackupStageTiming(BackupOperationStage.Saving, 0, 0.9, 90)]);
		new BackupTimingHistory(_paths, Logger.None).Record(profile);

		var restored = new BackupTimingHistory(_paths, Logger.None).Latest();

		Assert.That(restored, Is.Not.Null);
		Assert.Multiple(() =>
		{
			Assert.That(restored!.TotalBytes, Is.EqualTo(1000));
			Assert.That(restored.Stages, Is.EqualTo(profile.Stages));
		});
	}

	[Test]
	public void Without_an_earlier_backup_there_are_no_timings()
	{
		Assert.That(new BackupTimingHistory(_paths, Logger.None).Latest(), Is.Null);
	}

	[Test]
	public void Unreadable_timings_count_as_none_and_are_replaced_by_the_next_backup()
	{
		File.WriteAllText(Path.Combine(_paths.BackupsDirectory, "backup-timings.json"), "{ not json");
		var history = new BackupTimingHistory(_paths, Logger.None);
		var before = history.Latest();

		history.Record(new BackupTimingProfile(1000, [new BackupStageTiming(BackupOperationStage.Saving, 0, 0.9, 90)]));

		Assert.Multiple(() =>
		{
			Assert.That(before, Is.Null);
			Assert.That(new BackupTimingHistory(_paths, Logger.None).Latest()?.TotalBytes, Is.EqualTo(1000));
		});
	}
}
