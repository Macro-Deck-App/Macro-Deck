using System.Globalization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.FileSystem;
using MacroDeckHost.Integrations.FileSystem.Events;
using MacroDeckHost.Integrations.FileSystem.Native;
using Serilog.Core;

namespace MacroDeckHost.Tests.UnitTests.FileSystem;

[TestFixture]
[NonParallelizable]
internal sealed class FileSystemVariablesTests
{
	private TempFolder _folder = null!;
	private FakeFileSystemContext _context = null!;
	private FileSystemIntegration _integration = null!;

	[SetUp]
	public async Task SetUp()
	{
		_folder = new TempFolder();
		_context = new FakeFileSystemContext();
		_integration = new FileSystemIntegration(new FakeTrash(), TimeProvider.System, Logger.None);
		await _integration.InitializeAsync(_context);
	}

	[TearDown]
	public async Task TearDown()
	{
		await _integration.ShutdownAsync();
		_integration.Dispose();
		_folder.Dispose();
	}

	[Test]
	public async Task A_succeeded_action_is_readable_as_the_last_action_as_soon_as_it_returns()
	{
		var created = _folder.Combine("new");

		var result = await FileSystemActions.RunAsync(_integration, "create-folder", ("path", created));

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(await ReadAsync("file-system-last-action"), Is.EqualTo("create-folder"));
			Assert.That(await ReadAsync("file-system-last-path"), Is.EqualTo(created));
			Assert.That(await ReadAsync("file-system-last-result"), Is.EqualTo("succeeded"));
			Assert.That(await ReadAsync("file-system-last-error"), Is.EqualTo(string.Empty));
		});
	}

	[Test]
	public async Task A_failed_action_records_failed_and_its_error_message()
	{
		var missing = _folder.Combine("missing.txt");
		_context.Variable("content", VariableType.Text);

		var result = await FileSystemActions.RunAsync(_integration,
			"read-file",
			("path", missing),
			("outputVariable", "content"));

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Failed));
			Assert.That(await ReadAsync("file-system-last-action"), Is.EqualTo("read-file"));
			Assert.That(await ReadAsync("file-system-last-path"), Is.EqualTo(missing));
			Assert.That(await ReadAsync("file-system-last-result"), Is.EqualTo("failed"));
			Assert.That((string?)await ReadAsync("file-system-last-error"), Is.Not.Empty);
		});
	}

	[Test]
	public async Task A_cancelled_action_records_cancelled_with_its_path()
	{
		_folder.Write("sub/a.txt", "a");
		_context.Variable("listing", VariableType.Text);
		using var cancelled = new CancellationTokenSource();
		await cancelled.CancelAsync();
		var action = _integration.Actions.Single(candidate => candidate.Id == "list-folder");

		Assert.CatchAsync<OperationCanceledException>(() => action.CreateExecutor()
			.ExecuteAsync(new ActionExecutionContext
			{
				Parameters = new Dictionary<string, object>
				{
					["path"] = _folder.Root, ["recursive"] = true, ["outputVariable"] = "listing"
				},
				CancellationToken = cancelled.Token
			}));

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(await ReadAsync("file-system-last-action"), Is.EqualTo("list-folder"));
			Assert.That(await ReadAsync("file-system-last-path"), Is.EqualTo(_folder.Root));
			Assert.That(await ReadAsync("file-system-last-result"), Is.EqualTo("cancelled"));
			Assert.That(await ReadAsync("file-system-last-error"), Is.EqualTo(string.Empty));
		});
	}

	[Test]
	public async Task A_watched_change_is_the_last_event_before_the_event_is_published()
	{
		_context.Bind(FakeFileSystemContext.Binding(FileSystemEventIds.FileCreated, _folder.Root, "*.txt"));
		await WaitForWatchingAsync();

		var path = _folder.Write("report.txt", "x");
		await FolderSizeMonitorTests.WaitUntilAsync(() => !_context.Published.IsEmpty);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(await ReadAsync("file-system-last-event"), Is.EqualTo("created"));
			Assert.That(Path.GetFileName((string?)await ReadAsync("file-system-last-event-path")),
				Is.EqualTo("report.txt"));
			Assert.That(await ReadAsync("file-system-last-event-name"), Is.EqualTo("report.txt"));
			Assert.That(await ReadAsync("file-system-last-event-old-path"), Is.EqualTo(string.Empty));
			Assert.That(DateTimeOffset.TryParse((string?)await ReadAsync("file-system-last-event-time"), out _),
				Is.True);
			Assert.That(File.Exists(path), Is.True);
		});
	}

	[Test]
	public async Task A_change_no_binding_asks_for_leaves_the_last_event_alone()
	{
		_context.Bind(FakeFileSystemContext.Binding(FileSystemEventIds.FileDeleted, _folder.Root));
		await WaitForWatchingAsync();

		var path = _folder.Write("ignored.txt", "x");
		await Task.Delay(TimeSpan.FromSeconds(2));
		var afterCreate = await ReadAsync("file-system-last-event");
		File.Delete(path);
		await FolderSizeMonitorTests.WaitUntilAsync(() => _context.Published.Any(published
			=> published.EventId == FileSystemEventIds.FileDeleted));

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(afterCreate, Is.Null);
			Assert.That(await ReadAsync("file-system-last-event"), Is.EqualTo("deleted"));
		});
	}

	[Test]
	public async Task A_measured_folder_offers_its_size_in_gigabytes_and_its_file_count()
	{
		_folder.Write("a.bin", new string('a', 1500));
		_folder.Write("b/c.bin", new string('c', 500));
		var folder = await _integration.Folders!.AddAsync("Media", _folder.Root, 5);
		await FolderSizeMonitorTests.WaitUntilAsync(() => _integration.Monitor.Find(folder.Id) is not null);

		var ids = _integration.Variables.Select(variable => variable.ResolvedId).ToList();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(ids, Does.Contain("file-system-folder-media-size-gb"));
			Assert.That(ids, Does.Contain("file-system-folder-media-files"));
			Assert.That(ids, Has.Count.EqualTo(11));
			Assert.That(await ReadAsync("file-system-folder-media-size-gb"), Is.EqualTo(2000 / 1e9));
			Assert.That(Convert.ToDouble(await ReadAsync("file-system-folder-media-files"),
					CultureInfo.InvariantCulture),
				Is.EqualTo(2));
		});
	}

	[Test]
	public async Task Without_folders_the_catalog_declares_the_folder_variables_as_templates()
	{
		var declared = _integration.DeclaredVariables.Select(variable => variable.Name).ToList();

		Assert.Multiple(() =>
		{
			Assert.That(_integration.Variables, Has.Count.EqualTo(9));
			Assert.That(declared, Has.Count.EqualTo(11));
			Assert.That(declared.Count(name => VariableNameTemplate.IsTemplate(name)), Is.EqualTo(2));
		});
		await Task.CompletedTask;
	}

	[Test]
	public async Task A_missing_folder_reads_unavailable_and_raises_an_issue_until_it_exists()
	{
		var path = _folder.Combine("later");
		var folder = await _integration.Folders!.AddAsync("Later", path, 1);
		await FolderSizeMonitorTests.WaitUntilAsync(() => _integration.Monitor.Find(folder.Id) is not null);

		var reading = await _integration.ReadAsync("file-system-folder-later-size-gb");
		var issues = await _integration.GetIssuesAsync();

		Assert.Multiple(() =>
		{
			Assert.That(reading, Is.EqualTo(VariableReading.Unavailable));
			Assert.That(issues.Single().Id, Is.EqualTo("folder-size:" + folder.Id.ToString("N")));
			Assert.That(Directory.Exists(path), Is.False);
		});
	}

	[Test]
	public async Task A_folder_over_the_entry_limit_reads_unavailable_and_raises_an_issue()
	{
		var integration = new FileSystemIntegration(new FakeTrash(),
			TimeProvider.System,
			Logger.None,
			(_, _) => FolderSize.Problem(FolderSizeState.TooLarge));
		await integration.InitializeAsync(new FakeFileSystemContext());
		try
		{
			var folder = await integration.Folders!.AddAsync("Huge", _folder.Root, 5);
			await FolderSizeMonitorTests.WaitUntilAsync(() => integration.Monitor.Find(folder.Id) is not null);

			var size = await integration.ReadAsync("file-system-folder-huge-size-gb");
			var files = await integration.ReadAsync("file-system-folder-huge-files");
			var issues = await integration.GetIssuesAsync();

			Assert.Multiple(() =>
			{
				Assert.That(size, Is.EqualTo(VariableReading.Unavailable));
				Assert.That(files, Is.EqualTo(VariableReading.Unavailable));
				Assert.That(issues.Select(issue => issue.Id),
					Is.EqualTo(new[] { "folder-size:" + folder.Id.ToString("N") }));
			});
		}
		finally
		{
			await integration.ShutdownAsync();
			integration.Dispose();
		}
	}

	[Test]
	public async Task Removing_a_folder_deletes_its_two_variables_and_keeps_the_others()
	{
		var kept = await _integration.Folders!.AddAsync("Kept", _folder.Root, 5);
		var removed = await _integration.Folders.AddAsync("Removed", _folder.Root, 5);
		_context.OwnVariables.Add("file_system_folder_kept_size_gb", VariableType.Numeric);
		_context.OwnVariables.Add("file_system_folder_kept_files", VariableType.Numeric);
		_context.OwnVariables.Add("file_system_folder_removed_size_gb", VariableType.Numeric);
		_context.OwnVariables.Add("file_system_folder_removed_files", VariableType.Numeric);
		_context.OwnVariables.Add("file_system_last_action", VariableType.Text);

		await _integration.Folders.RemoveAsync(removed.Id);
		await FolderSizeMonitorTests.WaitUntilAsync(()
			=> !_context.OwnVariables.Names.Contains("file_system_folder_removed_files"));

		Assert.Multiple(() =>
		{
			Assert.That(_context.OwnVariables.Names,
				Is.EquivalentTo(new[]
				{
					"file_system_folder_kept_size_gb", "file_system_folder_kept_files", "file_system_last_action"
				}));
			Assert.That(_integration.Folders.Folders.Single().Id, Is.EqualTo(kept.Id));
		});
	}

	[Test]
	public async Task Monitoring_a_folder_changes_nothing_inside_it()
	{
		_folder.Write("a.txt", "a");
		_folder.Write("sub/b.txt", "bb");
		var before = FolderSizeMonitorTests.Snapshot(_folder.Root);

		var folder = await _integration.Folders!.AddAsync("Tree", _folder.Root, 1);
		await FolderSizeMonitorTests.WaitUntilAsync(() => _integration.Monitor.Find(folder.Id) is not null);
		await _integration.Folders.RemoveAsync(folder.Id);

		Assert.That(FolderSizeMonitorTests.Snapshot(_folder.Root), Is.EqualTo(before));
	}

	private async Task<object?> ReadAsync(string id)
	{
		var reading = await _integration.ReadAsync(id);
		return reading == VariableReading.Unavailable ? null : reading.Value;
	}

	private async Task WaitForWatchingAsync()
	{
		await FolderSizeMonitorTests.WaitUntilAsync(() => _integration.Watchers.Watches.Count > 0
			&& _integration.Watchers.Watches.All(watch => watch.State == WatchState.Watching));
		await Task.Delay(300);
	}
}
