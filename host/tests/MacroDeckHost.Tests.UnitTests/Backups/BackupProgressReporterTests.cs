using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups;
using MacroDeckHost.Tests.UnitTests.Auth;
using MacroDeckHost.Tests.UnitTests.VideoStreams;
using Mediator;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Tests.UnitTests.Backups;

[TestFixture]
public class BackupProgressReporterTests
{
	private ManualTimeProvider _time = null!;
	private RecordingPublisher _publisher = null!;
	private ServiceProvider _services = null!;
	private InMemoryBackupTimingHistory _history = null!;
	private BackupProgressReporter _reporter = null!;

	[SetUp]
	public void SetUp()
	{
		_time = new ManualTimeProvider();
		_publisher = new RecordingPublisher();
		_services = new ServiceCollection().AddSingleton<IPublisher>(_publisher).BuildServiceProvider();
		_history = new InMemoryBackupTimingHistory();
		_reporter = new BackupProgressReporter(_services.GetRequiredService<IServiceScopeFactory>(), _time, _history);
	}

	[TearDown]
	public void TearDown()
	{
		_services.Dispose();
	}

	[Test]
	public void A_new_operation_replaces_a_finished_one()
	{
		_reporter.Report(Status(Guid.NewGuid(), BackupOperationStage.Completed, 1));
		var next = Guid.NewGuid();

		_reporter.Report(Status(next, BackupOperationStage.Preparing, null));

		Assert.That(_reporter.Current.OperationId, Is.EqualTo(next));
	}

	[Test]
	public void Stage_changes_are_published_in_the_order_they_were_reported()
	{
		var operationId = Guid.NewGuid();
		BackupOperationStage[] stages =
		[
			BackupOperationStage.Preparing,
			BackupOperationStage.CreatingSnapshot,
			BackupOperationStage.Saving,
			BackupOperationStage.Validating,
			BackupOperationStage.Completed
		];

		foreach (var stage in stages)
		{
			_reporter.Report(Status(operationId, stage, null));
		}

		Assert.That(() => PublishedStages(), Is.EqualTo(stages).After(2000, 10));
	}

	[Test]
	public void The_eta_is_unknown_until_a_rate_could_be_measured()
	{
		var operationId = Guid.NewGuid();
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0));
		_time.Advance(TimeSpan.FromSeconds(2));
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.05));

		Assert.That(_reporter.Current.EtaSeconds, Is.Null);
	}

	[Test]
	public void The_eta_follows_the_measured_rate()
	{
		var operationId = Guid.NewGuid();
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0));
		_time.Advance(TimeSpan.FromSeconds(10));

		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.25));

		Assert.That(_reporter.Current.EtaSeconds, Is.EqualTo(30));
	}

	[Test]
	public void A_slow_start_is_not_extrapolated_into_an_eta()
	{
		var operationId = Guid.NewGuid();
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0));
		_time.Advance(TimeSpan.FromSeconds(6));

		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.03));

		Assert.That(_reporter.Current.EtaSeconds, Is.Null);
	}

	[Test]
	public void The_eta_follows_the_recent_pace_once_a_slow_start_is_over()
	{
		var operationId = Guid.NewGuid();
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0));
		_time.Advance(TimeSpan.FromSeconds(20));
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.01));
		_time.Advance(TimeSpan.FromSeconds(10));

		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.21));

		Assert.That(_reporter.Current.EtaSeconds, Is.EqualTo(40).Within(1));
	}

	[Test]
	public void A_slow_start_stays_without_an_eta_however_long_it_lasts()
	{
		var operationId = Guid.NewGuid();
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0));
		_time.Advance(TimeSpan.FromSeconds(45));

		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.01));

		Assert.That(_reporter.Current.EtaSeconds, Is.Null);
	}

	[Test]
	public void A_backup_that_stays_slow_gets_an_eta_once_it_has_advanced()
	{
		var operationId = Guid.NewGuid();
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0));
		_time.Advance(TimeSpan.FromSeconds(150));

		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.05));

		Assert.That(_reporter.Current.EtaSeconds, Is.EqualTo(2850).Within(1));
	}

	[Test]
	public void A_later_report_refreshes_the_eta()
	{
		var operationId = Guid.NewGuid();
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0));
		_time.Advance(TimeSpan.FromSeconds(10));
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.25));
		_time.Advance(TimeSpan.FromSeconds(2));

		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.3));

		Assert.That(_reporter.Current.EtaSeconds, Is.EqualTo(28).Within(1));
	}

	[Test]
	public void The_eta_is_measured_again_after_a_stage_change()
	{
		var operationId = Guid.NewGuid();
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0));
		_time.Advance(TimeSpan.FromSeconds(10));
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.5));

		_reporter.Report(Status(operationId, BackupOperationStage.Validating, 0.8));

		Assert.That(_reporter.Current.EtaSeconds, Is.Null);
	}

	[Test]
	public void A_finished_operation_has_no_eta()
	{
		var operationId = Guid.NewGuid();
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0));
		_time.Advance(TimeSpan.FromSeconds(10));
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.5));

		_reporter.Report(Status(operationId, BackupOperationStage.Completed, 1));

		Assert.That(_reporter.Current.EtaSeconds, Is.Null);
	}

	[Test]
	public void A_finished_backup_records_how_long_its_stages_took()
	{
		var operationId = Guid.NewGuid();
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0, 1000));
		_time.Advance(TimeSpan.FromSeconds(90));
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.9, 1000));
		_reporter.Report(Status(operationId, BackupOperationStage.Validating, 0.9));
		_time.Advance(TimeSpan.FromSeconds(10));
		_reporter.Report(Status(operationId, BackupOperationStage.Validating, 1));

		_reporter.Report(Status(operationId, BackupOperationStage.Completed, 1));

		var profile = _history.Latest();
		Assert.That(profile, Is.Not.Null);
		Assert.Multiple(() =>
		{
			Assert.That(profile!.TotalBytes, Is.EqualTo(1000));
			Assert.That(profile.Stages.Select(stage => (stage.Stage, stage.Seconds)),
				Is.EqualTo(new[] { (BackupOperationStage.Saving, 90d), (BackupOperationStage.Validating, 10d) }));
		});
	}

	[Test]
	public void A_failed_backup_records_nothing()
	{
		var operationId = Guid.NewGuid();
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0));
		_time.Advance(TimeSpan.FromSeconds(90));
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.5));

		_reporter.Report(Status(operationId, BackupOperationStage.Failed, null));

		Assert.That(_history.Latest(), Is.Null);
	}

	[Test]
	public void A_restore_keeps_the_timings_of_the_last_backup()
	{
		_history.Record(LastRun(1000));
		var operationId = Guid.NewGuid();
		_reporter.Report(Restore(operationId, BackupOperationStage.Restoring));
		_time.Advance(TimeSpan.FromSeconds(20));

		_reporter.Report(Restore(operationId, BackupOperationStage.Completed));

		Assert.That(_history.Latest()!.Stages.Sum(stage => stage.Seconds), Is.EqualTo(100));
	}

	[Test]
	public void The_last_backup_gives_an_eta_from_the_first_moment()
	{
		_history.Record(LastRun(1000));

		_reporter.Report(Status(Guid.NewGuid(), BackupOperationStage.Saving, 0, 1000));

		Assert.That(_reporter.Current.EtaSeconds, Is.EqualTo(100));
	}

	[Test]
	public void The_eta_from_the_last_backup_grows_with_the_amount_of_data()
	{
		_history.Record(LastRun(1000));

		_reporter.Report(Status(Guid.NewGuid(), BackupOperationStage.Saving, 0, 2000));

		Assert.That(_reporter.Current.EtaSeconds, Is.EqualTo(200));
	}

	[Test]
	public void A_slow_start_does_not_inflate_the_eta_from_the_last_backup()
	{
		_history.Record(LastRun(1000));
		var operationId = Guid.NewGuid();
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0, 1000));
		_time.Advance(TimeSpan.FromSeconds(6));

		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.002, 1000));

		Assert.That(_reporter.Current.EtaSeconds, Is.EqualTo(100).Within(1));
	}

	[Test]
	public void A_backup_running_slower_than_the_last_one_gets_a_longer_eta()
	{
		_history.Record(LastRun(1000));
		var operationId = Guid.NewGuid();
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0, 1000));
		_time.Advance(TimeSpan.FromSeconds(80));
		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.4, 1000));
		_time.Advance(TimeSpan.FromSeconds(10));

		_reporter.Report(Status(operationId, BackupOperationStage.Saving, 0.45, 1000));

		Assert.That(_reporter.Current.EtaSeconds, Is.GreaterThan(55));
	}

	private BackupOperationStatus Restore(Guid operationId, BackupOperationStage stage)
	{
		return Status(operationId, stage, null) with { Kind = BackupOperationKind.Restore };
	}

	private static BackupTimingProfile LastRun(long totalBytes)
	{
		return new BackupTimingProfile(totalBytes,
		[
			new BackupStageTiming(BackupOperationStage.Saving, 0, 0.9, 90),
			new BackupStageTiming(BackupOperationStage.Validating, 0.9, 1, 10)
		]);
	}

	private BackupOperationStatus Status(
		Guid operationId,
		BackupOperationStage stage,
		double? fraction,
		long? totalBytes = null)
	{
		return new BackupOperationStatus(operationId,
			BackupOperationKind.Create,
			stage,
			BackupTrigger.Manual,
			fraction is null ? null : (int)(fraction * 100),
			null,
			totalBytes,
			null,
			null,
			null,
			_time.GetUtcNow()) { ProgressFraction = fraction };
	}

	private BackupOperationStage[] PublishedStages()
	{
		return [.. _publisher.Of<BackupOperationProgressNotification>().Select(n => n.Status.Stage)];
	}
}
