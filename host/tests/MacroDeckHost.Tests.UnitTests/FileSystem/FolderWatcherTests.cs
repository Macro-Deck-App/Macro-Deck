using System.Text.Json;
using MacroDeck.Sdk.Identity;
using MacroDeckHost.Application.Triggers;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Integrations.FileSystem;
using MacroDeckHost.Integrations.FileSystem.Events;
using Serilog.Core;

namespace MacroDeckHost.Tests.UnitTests.FileSystem;

[TestFixture]
[NonParallelizable]
internal sealed class FolderWatcherTests
{
	private static readonly TimeSpan _settle = TimeSpan.FromSeconds(2);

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
	public async Task A_new_matching_file_raises_created_with_its_path_and_the_bound_values()
	{
		_context.Bind(FakeFileSystemContext.Binding(FileSystemEventIds.FileCreated, _folder.Root, "*.mkv"));
		await WaitForWatchingAsync();

		_folder.Write("notes.txt", "ignored");
		var clip = _folder.Write("clip.mkv", "video");

		var created = await WaitForAsync(FileSystemEventIds.FileCreated);
		await Task.Delay(_settle);

		Assert.Multiple(() =>
		{
			Assert.That(created[FileSystemEventPayload.Name], Is.EqualTo("clip.mkv"));
			Assert.That(Path.GetFileName((string)created[FileSystemEventPayload.Path]!), Is.EqualTo("clip.mkv"));
			Assert.That(created[FileSystemEventPayload.Folder], Is.EqualTo(_folder.Root));
			Assert.That(created[FileSystemEventPayload.Filter], Is.EqualTo("*.mkv"));
			Assert.That(created[FileSystemEventPayload.Recursive], Is.EqualTo(false));
			Assert.That(created[FileSystemEventPayload.IsFolder], Is.EqualTo(false));
			Assert.That(Payloads(FileSystemEventIds.FileCreated), Has.Count.EqualTo(1));
			Assert.That(File.Exists(clip), Is.True);
		});
	}

	[Test]
	public async Task A_new_file_saved_under_a_temporary_name_and_renamed_into_place_raises_created()
	{
		_context.Bind(FakeFileSystemContext.Binding(FileSystemEventIds.FileCreated, _folder.Root),
			FakeFileSystemContext.Binding(FileSystemEventIds.FileRenamed, _folder.Root));
		await WaitForWatchingAsync();

		var temporary = _folder.Write("new.json.tmp", "{}");
		File.Move(temporary, _folder.Combine("new.json"));
		var created = await WaitForAsync(FileSystemEventIds.FileCreated);
		await Task.Delay(_settle);

		Assert.Multiple(() =>
		{
			Assert.That(created[FileSystemEventPayload.Name], Is.EqualTo("new.json"));
			Assert.That(Payloads(FileSystemEventIds.FileCreated), Has.Count.EqualTo(1));
			Assert.That(Payloads(FileSystemEventIds.FileRenamed), Is.Empty);
		});
	}

	[Test]
	public async Task A_burst_of_writes_to_an_existing_file_raises_one_modification()
	{
		var log = _folder.Write("app.log", "start");
		await Task.Delay(TimeSpan.FromSeconds(3));
		_context.Bind(FakeFileSystemContext.Binding(FileSystemEventIds.FileModified, _folder.Root, "*.log"));
		await WaitForWatchingAsync();

		for (var index = 0; index < 20; index++)
		{
			await File.AppendAllTextAsync(log, "line " + index + "\n");
		}

		await WaitForAsync(FileSystemEventIds.FileModified);
		await Task.Delay(_settle);

		Assert.Multiple(() =>
		{
			Assert.That(Payloads(FileSystemEventIds.FileModified), Has.Count.EqualTo(1));
			Assert.That(Payloads(FileSystemEventIds.FileCreated), Is.Empty);
		});
	}

	[Test]
	public async Task Renaming_and_deleting_existing_files_raise_renamed_and_deleted()
	{
		var notes = _folder.Write("notes.txt", "x");
		var clip = _folder.Write("clip.mkv", "x");
		await Task.Delay(TimeSpan.FromSeconds(3));
		_context.Bind(FakeFileSystemContext.Binding(FileSystemEventIds.FileRenamed, _folder.Root),
			FakeFileSystemContext.Binding(FileSystemEventIds.FileDeleted, _folder.Root));
		await WaitForWatchingAsync();

		File.Move(notes, _folder.Combine("renamed.txt"));
		File.Delete(clip);
		var renamed = await WaitForAsync(FileSystemEventIds.FileRenamed);
		var deleted = await WaitForAsync(FileSystemEventIds.FileDeleted);
		await Task.Delay(_settle);

		Assert.Multiple(() =>
		{
			Assert.That(renamed[FileSystemEventPayload.OldName], Is.EqualTo("notes.txt"));
			Assert.That(renamed[FileSystemEventPayload.Name], Is.EqualTo("renamed.txt"));
			Assert.That(deleted[FileSystemEventPayload.Name], Is.EqualTo("clip.mkv"));
			Assert.That(Payloads(FileSystemEventIds.FileCreated), Is.Empty);
			Assert.That(Payloads(FileSystemEventIds.FileDeleted), Has.Count.EqualTo(1));
		});
	}

	[Test]
	public async Task Changes_made_by_the_integrations_own_actions_raise_no_events()
	{
		_context.Bind(FakeFileSystemContext.Binding(FileSystemEventIds.FileCreated, _folder.Root),
			FakeFileSystemContext.Binding(FileSystemEventIds.FolderChanged, _folder.Root));
		await WaitForWatchingAsync();

		await FileSystemActions.RunAsync(_integration, "create-file", ("path", _folder.Combine("own.txt")));
		await FileSystemActions.RunAsync(_integration, "create-folder", ("path", _folder.Combine("own", "2026", "12")));
		await Task.Delay(_settle);
		var fromActions = _context.Published.Count;

		_folder.Write("outside.txt");
		var outside = await WaitForAsync(FileSystemEventIds.FileCreated);

		Assert.Multiple(() =>
		{
			Assert.That(fromActions, Is.Zero);
			Assert.That(outside[FileSystemEventPayload.Name], Is.EqualTo("outside.txt"));
		});
	}

	[Test]
	public async Task Own_changes_raise_no_events_when_the_watch_and_the_action_spell_the_folder_differently()
	{
		var real = Directory.CreateDirectory(_folder.Combine("real")).FullName;
		var alias = _folder.Link("alias", real);
		_context.Bind(FakeFileSystemContext.Binding(FileSystemEventIds.FileCreated, alias),
			FakeFileSystemContext.Binding(FileSystemEventIds.FileCreated, real));
		await WaitUntilAsync(() => _integration.Watchers.Watches.Count == 2
				&& _integration.Watchers.Problems.Count == 0,
			"both spellings were not watched");
		await Task.Delay(TimeSpan.FromMilliseconds(300));

		await FileSystemActions.RunAsync(_integration, "create-file", ("path", Path.Join(real, "via-real.txt")));
		await FileSystemActions.RunAsync(_integration, "create-file", ("path", Path.Join(alias, "via-alias.txt")));
		await Task.Delay(_settle);
		var fromActions = _context.Published.Count;

		File.WriteAllText(Path.Join(real, "outside.txt"), string.Empty);
		var outside = await WaitForAsync(FileSystemEventIds.FileCreated);

		Assert.Multiple(() =>
		{
			Assert.That(fromActions, Is.Zero);
			Assert.That(outside[FileSystemEventPayload.Name], Is.EqualTo("outside.txt"));
		});
	}

	[Test]
	public async Task Each_bound_trigger_fires_exactly_once_for_one_change()
	{
		var everything = FakeFileSystemContext.Binding(FileSystemEventIds.FileCreated, _folder.Root);
		var videos = FakeFileSystemContext.Binding(FileSystemEventIds.FileCreated, _folder.Root, "*.mkv");
		_context.Bind(everything, everything, videos);
		await WaitForWatchingAsync();

		_folder.Write("clip.mkv");
		await WaitForAsync(FileSystemEventIds.FileCreated);
		await Task.Delay(_settle);

		var everythingFired = await CountMatchesAsync(Subscription("*"));
		var videosFired = await CountMatchesAsync(Subscription("*.mkv"));
		var picturesFired = await CountMatchesAsync(Subscription("*.png"));

		Assert.Multiple(() =>
		{
			Assert.That(_integration.Watchers.Watches, Has.Count.EqualTo(1));
			Assert.That(everythingFired, Is.EqualTo(1));
			Assert.That(videosFired, Is.EqualTo(1));
			Assert.That(picturesFired, Is.Zero);
		});
	}

	[Test]
	public async Task A_binding_on_a_missing_folder_is_reported_and_unbinding_stops_watching()
	{
		var missing = _folder.Combine("not-yet");
		_context.Bind(FakeFileSystemContext.Binding(FileSystemEventIds.FileCreated, missing));
		var issues = await _integration.GetIssuesAsync();

		_context.Bind();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(issues.Select(issue => issue.Id), Is.EqualTo(new[] { "watch:" + missing }));
			Assert.That(_integration.Watchers.Watches, Is.Empty);
			Assert.That(await _integration.GetIssuesAsync(), Is.Empty);
		});
	}

	[Test]
	public async Task A_trigger_on_a_folder_created_later_starts_working_within_seconds()
	{
		var later = _folder.Combine("later");
		_context.Bind(FakeFileSystemContext.Binding(FileSystemEventIds.FileCreated, later));
		await Task.Delay(TimeSpan.FromMilliseconds(500));

		Directory.CreateDirectory(later);
		await WaitForWatchingAsync();
		_folder.Write(Path.Join("later", "first.txt"));
		var created = await WaitForAsync(FileSystemEventIds.FileCreated);

		Assert.That(created[FileSystemEventPayload.Name], Is.EqualTo("first.txt"));
	}

	private EventSubscription Subscription(string filter)
	{
		return new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			Qualified(FileSystemEventIds.FileCreated),
			new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal)
			{
				[FileSystemEventPayload.Folder] = new(JsonSerializer.SerializeToElement(_folder.Root), "=="),
				[FileSystemEventPayload.Filter] = new(JsonSerializer.SerializeToElement(filter), "=="),
				[FileSystemEventPayload.Recursive] = new(JsonSerializer.SerializeToElement(false), "==")
			},
			null);
	}

	private async Task<int> CountMatchesAsync(EventSubscription subscription)
	{
		var definition
			= FileSystemEventDefinitions.All.Single(candidate => candidate.Id == FileSystemEventIds.FileCreated);
		var descriptor = new EventDefinitionDescriptor(QualifiedId.Parse(Qualified(definition.Id)),
			FileSystemIntegration.IntegrationId,
			"File System",
			false,
			definition);
		var matcher = new EventSubscriptionMatcher(
			new ActionConditionEvaluator(new VariableTemplateRenderer(new VariableRegistry())));
		var context = await new VariableTemplateRenderer(new VariableRegistry())
			.CreateContextAsync(VariableScope.Global, null);

		return _context.Published.Where(published => published.EventId == definition.Id)
			.Count(published => matcher.Matches(subscription, descriptor, context.WithEvent(published.Payload)));
	}

	private static string Qualified(string eventId)
	{
		return $"{FileSystemIntegration.IntegrationId}::{eventId}";
	}

	private List<IReadOnlyDictionary<string, object?>> Payloads(string eventId)
	{
		return
		[
			.. _context.Published.Where(published => published.EventId == eventId)
				.Select(published => published.Payload)
		];
	}

	private async Task WaitForWatchingAsync()
	{
		await WaitUntilAsync(() => _integration.Watchers.Watches.Count > 0
				&& _integration.Watchers.Problems.Count == 0,
			"the folder was not watched");
		await Task.Delay(TimeSpan.FromMilliseconds(300));
	}

	private async Task<IReadOnlyDictionary<string, object?>> WaitForAsync(string eventId)
	{
		await WaitUntilAsync(() => Payloads(eventId).Count > 0, eventId + " was not published");
		return Payloads(eventId)[0];
	}

	private static async Task WaitUntilAsync(Func<bool> condition, string failure)
	{
		var deadline = DateTime.UtcNow.AddSeconds(10);
		while (!condition())
		{
			Assert.That(DateTime.UtcNow, Is.LessThan(deadline), failure);
			await Task.Delay(20);
		}
	}
}
