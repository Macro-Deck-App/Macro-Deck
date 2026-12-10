using MacroDeckHost.Infrastructure.Backups.Store;

namespace MacroDeckHost.Tests.UnitTests.Backups;

[TestFixture]
public class BackupWorkProgressTests
{
	private const long File = 1_000_000;

	[TestCase(0, TestName = "The_fraction_only_rises_and_ends_at_one(nothing is new)")]
	[TestCase(3, TestName = "The_fraction_only_rises_and_ends_at_one(some content is new)")]
	[TestCase(10, TestName = "The_fraction_only_rises_and_ends_at_one(everything is new)")]
	public void The_fraction_only_rises_and_ends_at_one(int newFiles)
	{
		var work = new BackupWorkProgress(10 * File);
		var fractions = new List<double>();

		for (var index = 0; index < 10; index++)
		{
			fractions.Add(work.Scan(File));
			if (index >= 10 - newFiles)
			{
				work.AddNew(File);
			}
		}

		fractions.Add(work.CompleteScan());
		for (var index = 0; index < newFiles; index++)
		{
			fractions.Add(work.Write(File));
			fractions.Add(work.CompleteFile());
		}

		for (var index = 0; index < newFiles; index++)
		{
			fractions.Add(work.Validate(File));
		}

		Assert.Multiple(() =>
		{
			Assert.That(fractions, Is.Ordered);
			Assert.That(fractions[^1], Is.EqualTo(1).Within(1e-9));
			Assert.That(fractions[0], Is.GreaterThan(0));
		});
	}

	[Test]
	public void Many_small_new_files_are_not_shown_as_done_once_the_one_large_file_is_stored()
	{
		const int smallFiles = 2000;
		const long small = 1024;
		var work = new BackupWorkProgress(100 * File + smallFiles * small);
		for (var index = 0; index < smallFiles; index++)
		{
			work.Scan(small);
			work.AddNew(small);
		}

		work.Scan(100 * File);
		work.AddNew(100 * File);
		work.CompleteScan();
		work.Write(100 * File);
		var afterLargeFile = work.CompleteFile();
		var steps = new List<double>();
		for (var index = 0; index < smallFiles; index++)
		{
			work.Write(small);
			steps.Add(work.CompleteFile());
		}

		Assert.Multiple(() =>
		{
			Assert.That(afterLargeFile, Is.LessThan(0.5), "two thousand files are still to be stored");
			Assert.That(steps, Is.Ordered);
			Assert.That(steps[smallFiles / 2] - afterLargeFile,
				Is.GreaterThan(0.1),
				"storing the small files moves the bar");
		});
	}

	[Test]
	public void Many_small_new_files_after_one_large_unchanged_file_still_move_the_bar()
	{
		const int smallFiles = 2000;
		const long small = 4;
		var work = new BackupWorkProgress(100 * File + smallFiles * small, smallFiles + 1);
		work.Scan(100 * File);
		var afterLargeFile = work.ScanFile();
		for (var index = 0; index < smallFiles; index++)
		{
			work.Scan(small);
			work.AddNew(small);
			work.ScanFile();
		}

		var afterScan = work.CompleteScan();
		var steps = new List<double>();
		for (var index = 0; index < smallFiles; index++)
		{
			work.Write(small);
			steps.Add(work.CompleteFile());
		}

		Assert.Multiple(() =>
		{
			Assert.That(afterLargeFile, Is.LessThan(0.5), "two thousand files are still to be read");
			Assert.That(afterScan, Is.LessThan(0.5), "two thousand files are still to be stored");
			Assert.That(steps, Is.Ordered);
			Assert.That(steps[^1] - afterScan, Is.GreaterThan(0.5), "storing the small files moves the bar");
		});
	}

	[Test]
	public void A_backup_with_one_small_new_file_is_almost_done_when_the_scan_ends()
	{
		var work = new BackupWorkProgress(1000 * File);
		work.AddNew(File / 100);
		for (var index = 0; index < 1000; index++)
		{
			work.Scan(File);
		}

		Assert.That(work.CompleteScan(), Is.GreaterThan(0.95));
	}
}
