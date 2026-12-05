using System.Text.Json;
using System.Text.RegularExpressions;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using MacroDeckHost.Integrations.FileSystem;
using MacroDeckHost.Integrations.FileSystem.Widgets;
using MacroDeckHost.Integrations.Ui;
using Serilog.Core;

namespace MacroDeckHost.Tests.UnitTests.FileSystem;

[TestFixture]
internal sealed partial class FileSystemFoldersPageTests
{
	private TempFolder _folder = null!;
	private FakeFileSystemContext _context = null!;
	private FileSystemIntegration _integration = null!;
	private UiViewSession? _session;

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
		if (_session is not null)
		{
			await _session.DisposeAsync();
		}

		await _integration.ShutdownAsync();
		_integration.Dispose();
		_folder.Dispose();
	}

	[Test]
	public async Task The_integration_offers_the_monitored_folders_page()
	{
		var session = await _integration.CreateSessionAsync(new MacroDeck.Sdk.Ui.UiSessionRequest
			{
				Surface = Surface("folders"), UiModelVersion = 1
			},
			CancellationToken.None);
		var other = await _integration.CreateSessionAsync(new MacroDeck.Sdk.Ui.UiSessionRequest
			{
				Surface = Surface("scripts"), UiModelVersion = 1
			},
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(_integration.Pages.Select(page => page.Id), Is.EqualTo(new[] { "folders" }));
			Assert.That(session, Is.Not.Null);
			Assert.That(other, Is.Null);
		});
		if (session is not null)
		{
			await session.DisposeAsync();
		}
	}

	[Test]
	public void The_folder_is_chosen_with_the_folder_picker()
	{
		var host = Open();

		Activate(host, "empty-add");

		Assert.That(FindByKey(host, "edit-path")!.Type, Is.EqualTo(UiConfigPrimitives.Folder));
	}

	[Test]
	public async Task Adding_a_folder_from_the_dialog_stores_it_with_the_default_interval()
	{
		var host = Open();

		Activate(host, "empty-add");
		FindByKey(host, "edit-name")!.Change("Downloads");
		FindByKey(host, "edit-path")!.Change(_folder.Root);
		var defaultInterval = FindByKey(host, "edit-interval")!.Number("value");
		Activate(host, "edit-save");
		await host.SettleAsync();

		var folder = _integration.Folders!.Folders.Single();
		Assert.Multiple(() =>
		{
			Assert.That(defaultInterval, Is.EqualTo(5));
			Assert.That(folder.Name, Is.EqualTo("Downloads"));
			Assert.That(folder.Path, Is.EqualTo(_folder.Root));
			Assert.That(folder.IntervalMinutes, Is.EqualTo(5));
			Assert.That(FindByKey(host, "edit-dialog"), Is.Null);
			Assert.That(host.ByType(UiConfigPrimitives.ListItem), Has.Count.EqualTo(1));
		});
	}

	[Test]
	public async Task Activating_a_row_edits_that_folder()
	{
		var folder = await _integration.Folders!.AddAsync("Videos", _folder.Root, 5);
		var other = _folder.Combine("other");
		var host = Open();

		RowOf(host, folder.Id).Activate();
		await host.SettleAsync();
		var shownName = FindByKey(host, "edit-name")!.Text("value");
		FindByKey(host, "edit-name")!.Change("Clips");
		FindByKey(host, "edit-path")!.Change(other);
		FindByKey(host, "edit-interval")!.Change(30);
		Activate(host, "edit-save");
		await host.SettleAsync();

		var updated = _integration.Folders.Find(folder.Id)!;
		Assert.Multiple(() =>
		{
			Assert.That(shownName, Is.EqualTo("Videos"));
			Assert.That(updated.Name, Is.EqualTo("Clips"));
			Assert.That(updated.Path, Is.EqualTo(other));
			Assert.That(updated.IntervalMinutes, Is.EqualTo(30));
			Assert.That(updated.Slug, Is.EqualTo(folder.Slug));
		});
	}

	[Test]
	public async Task Remove_stops_monitoring_and_leaves_the_folder_on_disk()
	{
		_folder.Write("keep.txt", "keep");
		var folder = await _integration.Folders!.AddAsync("Videos", _folder.Root, 5);
		var host = Open();

		var remove = FindByKey(RowOf(host, folder.Id), "remove")!;
		var asksFirst = remove.Text("confirmMessage") is not null || remove.HasProperty("confirmMessage");
		remove.Activate();
		await host.SettleAsync();

		Assert.Multiple(() =>
		{
			Assert.That(asksFirst, Is.True);
			Assert.That(_integration.Folders.Folders, Is.Empty);
			Assert.That(File.ReadAllText(_folder.Combine("keep.txt")), Is.EqualTo("keep"));
			Assert.That(host.ByType(UiConfigPrimitives.ListItem), Is.Empty);
		});
	}

	[TestCase("", "/abs", 5, TestName = "An empty name is refused")]
	[TestCase("A", "relative/path", 5, TestName = "A relative path is refused")]
	[TestCase("A", "/abs", 0, TestName = "An interval below one minute is refused")]
	[TestCase("A", "/abs", 1441, TestName = "An interval above one day is refused")]
	[TestCase("A", "/abs", 2.5, TestName = "A fractional interval is refused")]
	public async Task Invalid_input_keeps_the_dialog_open_with_a_message_and_stores_nothing(
		string name,
		string path,
		double interval)
	{
		var host = Open();
		var fullPath = path == "/abs" ? _folder.Root : path;

		Activate(host, "empty-add");
		FindByKey(host, "edit-name")!.Change(name);
		FindByKey(host, "edit-path")!.Change(fullPath);
		FindByKey(host, "edit-interval")!.Change(interval);
		Activate(host, "edit-save");
		await host.SettleAsync();

		Assert.Multiple(() =>
		{
			Assert.That(_integration.Folders!.Folders, Is.Empty);
			Assert.That(FindByKey(host, "edit-dialog"), Is.Not.Null);
			Assert.That(FindByKey(host, "edit-status"), Is.Not.Null, host.Describe);
		});
	}

	[Test]
	public async Task A_second_folder_with_the_same_name_is_refused_with_a_message()
	{
		await _integration.Folders!.AddAsync("Videos", _folder.Root, 5);
		var host = Open();

		Activate(host, "add");
		FindByKey(host, "edit-name")!.Change("VIDEOS");
		FindByKey(host, "edit-path")!.Change(_folder.Root);
		Activate(host, "edit-save");
		await host.SettleAsync();

		Assert.Multiple(() =>
		{
			Assert.That(_integration.Folders.Folders, Has.Count.EqualTo(1));
			Assert.That(FindByKey(host, "edit-status"), Is.Not.Null);
		});
	}

	[Test]
	public async Task A_row_shows_the_measured_size_once_the_folder_has_been_measured()
	{
		_folder.Write("a.bin", new string('a', 1000));
		var host = Open();
		var folder = await _integration.Folders!.AddAsync("Media", _folder.Root, 5);
		await FolderSizeMonitorTests.WaitUntilAsync(() => _integration.Monitor.Find(folder.Id) is not null);
		await host.SettleAsync();

		var row = RowOf(host, folder.Id);
		Assert.Multiple(() =>
		{
			Assert.That(row.Text("severity"), Is.EqualTo("success"));
			Assert.That(row.HasProperty("badge"), Is.True, host.Describe);
		});
	}

	private UiTestHost Open()
	{
		var page = new FileSystemFoldersPage(_integration, "en", Logger.None);
		var view = new UiView(Surface("folders"), page.Build());
		_session = new UiViewSession(view, page.DisposeAsync);
		return UiTestHost.Render(view);
	}

	private static UiSurface Surface(string pageId)
	{
		return new UiSurface
		{
			Kind = UiSurfaceKinds.Page,
			SessionMode = UiSessionModes.Exclusive,
			Attributes = new Dictionary<string, JsonElement>
			{
				[UiPageSurfaceAttributes.PageId] = JsonSerializer.SerializeToElement(pageId)
			}
		};
	}

	private static UiTestNode RowOf(UiTestHost host, Guid id)
	{
		var row = host.ByType(UiConfigPrimitives.ListItem)
			.SingleOrDefault(node => node.Id.Contains(id.ToString("N"), StringComparison.Ordinal));
		Assert.That(row, Is.Not.Null, host.Describe);
		return row!;
	}

	private static void Activate(UiTestHost host, string key)
	{
		var node = FindByKey(host, key)
			?? throw new AssertionException($"No node {key} in{Environment.NewLine}{host.Describe()}");
		node.Activate();
	}

	private static UiTestNode? FindByKey(UiTestHost host, string key)
	{
		return FindByKey(host.Root, key);
	}

	private static UiTestNode? FindByKey(UiTestNode root, string key)
	{
		return AllNodes(root).FirstOrDefault(node => LastSegment().Match(node.Id).Value == key);
	}

	private static IEnumerable<UiTestNode> AllNodes(UiTestNode node)
	{
		yield return node;
		foreach (var child in node.Children.SelectMany(AllNodes))
		{
			yield return child;
		}
	}

	[GeneratedRegex(@"[^/.:]+\z")]
	private static partial Regex LastSegment();
}
