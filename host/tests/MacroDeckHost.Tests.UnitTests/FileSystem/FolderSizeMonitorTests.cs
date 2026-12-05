using System.Collections.Concurrent;
using MacroDeckHost.Integrations.FileSystem.Native;
using MacroDeckHost.Integrations.FileSystem.State;
using MacroDeckHost.Tests.UnitTests.Delegation;
using Serilog.Core;

namespace MacroDeckHost.Tests.UnitTests.FileSystem;

[TestFixture]
internal sealed class FolderSizeMonitorTests
{
	private TempFolder _folder = null!;

	[SetUp]
	public void SetUp()
	{
		_folder = new TempFolder();
	}

	[TearDown]
	public void TearDown()
	{
		_folder.Dispose();
	}

	[Test]
	public void A_tree_measures_the_sum_of_its_file_sizes_and_its_file_count()
	{
		_folder.Write("a.txt", new string('a', 100));
		_folder.Write("sub/b.bin", new string('b', 250));
		_folder.Write("sub/deeper/.hidden", new string('c', 50));
		Directory.CreateDirectory(_folder.Combine("empty"));

		var size = FolderMeasurer.Measure(_folder.Root, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(size.State, Is.EqualTo(FolderSizeState.Measured));
			Assert.That(size.Bytes, Is.EqualTo(400));
			Assert.That(size.Files, Is.EqualTo(3));
		});
	}

	[Test]
	public void Links_inside_the_tree_are_not_followed_or_counted()
	{
		using var outside = new TempFolder();
		var big = outside.Write("big.bin", new string('x', 10_000));
		_folder.Write("own.txt", new string('o', 10));
		_folder.Link("linked-folder", outside.Root);
		try
		{
			File.CreateSymbolicLink(_folder.Combine("linked-file"), big);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			Assert.Ignore("Symbolic links cannot be created here: " + exception.Message);
		}

		var size = FolderMeasurer.Measure(_folder.Root, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(size.State, Is.EqualTo(FolderSizeState.Measured));
			Assert.That(size.Bytes, Is.EqualTo(10));
			Assert.That(size.Files, Is.EqualTo(1));
		});
	}

	[Test]
	public void A_missing_folder_is_reported_as_missing_not_as_empty()
	{
		var size = FolderMeasurer.Measure(_folder.Combine("does-not-exist"), CancellationToken.None);

		Assert.That(size.State, Is.EqualTo(FolderSizeState.Missing));
	}

	[Test]
	public void An_unreadable_root_is_reported_as_denied_not_as_zero_bytes()
	{
		if (OperatingSystem.IsWindows() || Environment.UserName == "root")
		{
			Assert.Ignore("Needs a Unix account that file permissions apply to.");
			return;
		}

		var locked = _folder.Combine("locked");
		Directory.CreateDirectory(locked);
		File.WriteAllText(Path.Join(locked, "secret.txt"), "secret");
		File.SetUnixFileMode(locked, UnixFileMode.None);
		try
		{
			var size = FolderMeasurer.Measure(locked, CancellationToken.None);

			Assert.That(size.State, Is.EqualTo(FolderSizeState.Denied));
		}
		finally
		{
			File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		}
	}

	[Test]
	public void A_tree_over_the_entry_limit_is_reported_as_too_large()
	{
		for (var index = 0; index < 5; index++)
		{
			_folder.Write("file" + index + ".txt", "x");
		}

		var over = FolderMeasurer.Measure(_folder.Root, 4, CancellationToken.None);
		var within = FolderMeasurer.Measure(_folder.Root, 5, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(over.State, Is.EqualTo(FolderSizeState.TooLarge));
			Assert.That(within.State, Is.EqualTo(FolderSizeState.Measured));
		});
	}

	[Test]
	public void Measuring_leaves_every_entry_of_the_tree_exactly_as_it_was()
	{
		using var outside = new TempFolder();
		outside.Write("target.txt", "target");
		_folder.Write("a.txt", "a");
		_folder.Write("sub/b.txt", "bb");
		_folder.Write("sub/.dot", "c");
		_folder.Link("sub/link", outside.Root);
		var before = Snapshot(_folder.Root);
		var outsideBefore = Snapshot(outside.Root);

		FolderMeasurer.Measure(_folder.Root, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(Snapshot(_folder.Root), Is.EqualTo(before));
			Assert.That(Snapshot(outside.Root), Is.EqualTo(outsideBefore));
		});
	}

	[Test]
	public async Task A_folder_is_measured_at_once_and_then_again_only_after_its_interval()
	{
		var time = new FakeTimeProvider();
		var calls = new ConcurrentQueue<string>();
		using var monitor = new FolderSizeMonitor(time,
			Logger.None,
			(path, _) =>
			{
				calls.Enqueue(path);
				return new FolderSize(FolderSizeState.Measured, 1, 1);
			});
		var folder = Folder("Videos", _folder.Root, 5);

		monitor.Start([folder]);
		await WaitUntilAsync(() => time.ActiveDueTimes.Contains(time.Now + TimeSpan.FromMinutes(5)));
		var afterStart = calls.Count;
		time.Advance(TimeSpan.FromMinutes(4));
		await Task.Delay(200);
		var afterFourMinutes = calls.Count;
		time.Advance(TimeSpan.FromMinutes(1));
		await WaitUntilAsync(() => calls.Count == 2);

		Assert.Multiple(() =>
		{
			Assert.That(afterStart, Is.EqualTo(1));
			Assert.That(afterFourMinutes, Is.EqualTo(1));
			Assert.That(calls, Has.Count.EqualTo(2));
			Assert.That(monitor.Find(folder.Id)?.MeasuredAt, Is.EqualTo(time.Now));
		});
	}

	[Test]
	public async Task Each_folder_keeps_its_own_interval()
	{
		var time = new FakeTimeProvider();
		var calls = new ConcurrentQueue<string>();
		using var monitor = new FolderSizeMonitor(time,
			Logger.None,
			(path, _) =>
			{
				calls.Enqueue(path);
				return new FolderSize(FolderSizeState.Measured, 1, 1);
			});
		var fast = Folder("Fast", _folder.Combine("fast"), 1);
		var slow = Folder("Slow", _folder.Combine("slow"), 10);

		monitor.Start([fast, slow]);
		await WaitUntilAsync(() => calls.Count == 2 && time.ActiveTimerCount == 1);
		for (var minute = 0; minute < 3; minute++)
		{
			var expected = calls.Count + 1;
			time.Advance(TimeSpan.FromMinutes(1));
			await WaitUntilAsync(() => calls.Count == expected && time.ActiveDueTimes.Any(due => due > time.Now));
		}

		Assert.Multiple(() =>
		{
			Assert.That(calls.Count(path => path == fast.Path), Is.EqualTo(4));
			Assert.That(calls.Count(path => path == slow.Path), Is.EqualTo(1));
		});
	}

	[Test]
	public async Task An_added_folder_is_measured_right_away_and_a_removed_one_is_forgotten()
	{
		var time = new FakeTimeProvider();
		var calls = new ConcurrentQueue<string>();
		using var monitor = new FolderSizeMonitor(time,
			Logger.None,
			(path, _) =>
			{
				calls.Enqueue(path);
				return new FolderSize(FolderSizeState.Measured, 1, 1);
			});
		var first = Folder("First", _folder.Combine("first"), 60);
		var second = Folder("Second", _folder.Combine("second"), 60);
		monitor.Start([first]);
		await WaitUntilAsync(() => calls.Count == 1);

		monitor.Update([first, second]);
		await WaitUntilAsync(() => calls.Count == 2);
		monitor.Update([second]);

		Assert.Multiple(() =>
		{
			Assert.That(calls, Is.EqualTo(new[] { first.Path, second.Path }));
			Assert.That(monitor.Find(first.Id), Is.Null);
			Assert.That(monitor.Find(second.Id), Is.Not.Null);
		});
	}

	[Test]
	public async Task Stopping_cancels_a_running_measurement_and_schedules_nothing_more()
	{
		var time = new FakeTimeProvider();
		var started = new TaskCompletionSource();
		var cancelled = new TaskCompletionSource();
		var monitor = new FolderSizeMonitor(time,
			Logger.None,
			(_, token) =>
			{
				started.TrySetResult();
				token.WaitHandle.WaitOne(TimeSpan.FromSeconds(5));
				cancelled.TrySetResult();
				token.ThrowIfCancellationRequested();
				return new FolderSize(FolderSizeState.Measured, 1, 1);
			});
		monitor.Start([Folder("A", _folder.Root, 1)]);
		await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

		monitor.Stop();
		await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));

		Assert.That(time.ActiveTimerCount, Is.Zero);
	}

	[Test]
	public async Task Restarting_while_a_measurement_is_still_running_keeps_measuring()
	{
		var time = new FakeTimeProvider();
		var first = new TaskCompletionSource();
		var release = new TaskCompletionSource();
		var measuredAgain = new TaskCompletionSource();
		var calls = 0;
		var monitor = new FolderSizeMonitor(time,
			Logger.None,
			(_, _) =>
			{
				if (Interlocked.Increment(ref calls) == 1)
				{
					first.TrySetResult();
					release.Task.Wait(TimeSpan.FromSeconds(5), CancellationToken.None);
				}
				else
				{
					measuredAgain.TrySetResult();
				}

				return new FolderSize(FolderSizeState.Measured, 1, 1);
			});
		monitor.Start([Folder("A", _folder.Root, 1)]);
		await first.Task.WaitAsync(TimeSpan.FromSeconds(5));

		monitor.Stop();
		monitor.Start([Folder("B", _folder.Root, 1)]);
		release.TrySetResult();

		await measuredAgain.Task.WaitAsync(TimeSpan.FromSeconds(5));
		monitor.Dispose();
	}

	internal static MonitoredFolder Folder(string name, string path, int minutes)
	{
		return new MonitoredFolder
		{
			Id = Guid.NewGuid(),
			Name = name,
			Path = path,
			IntervalMinutes = minutes,
			Slug = name.ToLowerInvariant()
		};
	}

	internal static IReadOnlyList<string> Snapshot(string root)
	{
		var info = new DirectoryInfo(root);
		return
		[
			$"<root>|{info.LastWriteTimeUtc.Ticks}",
			.. info.EnumerateFileSystemInfos("*",
					new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 })
				.Select(entry => string.Join('|',
					Path.GetRelativePath(root, entry.FullName),
					entry.LinkTarget ?? string.Empty,
					entry is FileInfo { LinkTarget: null } file ? file.Length : -1,
					entry.LastWriteTimeUtc.Ticks))
				.Order(StringComparer.Ordinal)
		];
	}

	internal static async Task WaitUntilAsync(Func<bool> condition)
	{
		var deadline = DateTime.UtcNow.AddSeconds(10);
		while (!condition() && DateTime.UtcNow < deadline)
		{
			await Task.Delay(20);
		}

		Assert.That(condition(), Is.True, "Condition not met in time");
	}
}
