using MacroDeckHost.Integrations.FileSystem.State;
using MacroDeckHost.Tests.UnitTests.AutoHotkey;
using Serilog.Core;

namespace MacroDeckHost.Tests.UnitTests.FileSystem;

[TestFixture]
internal sealed class MonitoredFolderStoreTests
{
	private TempFolder _folder = null!;
	private InMemoryStorage _storage = null!;
	private MonitoredFolderStore _store = null!;

	[SetUp]
	public async Task SetUp()
	{
		_folder = new TempFolder();
		_storage = new InMemoryStorage();
		_store = new MonitoredFolderStore(_storage, Logger.None);
		await _store.LoadAsync();
	}

	[TearDown]
	public void TearDown()
	{
		_store.Dispose();
		_folder.Dispose();
	}

	[Test]
	public async Task Added_folders_survive_a_reload_with_their_name_path_interval_and_slug()
	{
		var added = await _store.AddAsync("  Downloads  ", _folder.Root + Path.DirectorySeparatorChar, 15);

		using var reloaded = new MonitoredFolderStore(_storage, Logger.None);
		await reloaded.LoadAsync();

		var folder = reloaded.Folders.Single();
		Assert.Multiple(() =>
		{
			Assert.That(folder.Id, Is.EqualTo(added.Id));
			Assert.That(folder.Name, Is.EqualTo("Downloads"));
			Assert.That(folder.Path, Is.EqualTo(_folder.Root));
			Assert.That(folder.IntervalMinutes, Is.EqualTo(15));
			Assert.That(folder.Slug, Is.EqualTo("downloads"));
			Assert.That(reloaded.IsReadOnly, Is.False);
		});
	}

	[TestCase(0)]
	[TestCase(1441)]
	[TestCase(-5)]
	public async Task An_interval_outside_one_minute_to_one_day_is_refused(int minutes)
	{
		var exception = await Assert.ThrowsAsync<MonitoredFolderException>(() => _store.AddAsync("A", _folder.Root, minutes));

		Assert.Multiple(() =>
		{
			Assert.That(exception!.Error, Is.EqualTo(MonitoredFolderError.InvalidInterval));
			Assert.That(_store.Folders, Is.Empty);
		});
	}

	[TestCase(1)]
	[TestCase(1440)]
	public async Task The_interval_bounds_themselves_are_accepted(int minutes)
	{
		var folder = await _store.AddAsync("A", _folder.Root, minutes);

		Assert.That(folder.IntervalMinutes, Is.EqualTo(minutes));
	}

	[Test]
	public async Task A_fifty_first_folder_is_refused()
	{
		for (var index = 0; index < MonitoredFolderStore.MaxFolders; index++)
		{
			await _store.AddAsync("Folder " + index, _folder.Root, 5);
		}

		var exception
			= await Assert.ThrowsAsync<MonitoredFolderException>(() => _store.AddAsync("One more", _folder.Root, 5));

		Assert.Multiple(() =>
		{
			Assert.That(exception!.Error, Is.EqualTo(MonitoredFolderError.TooMany));
			Assert.That(_store.Folders, Has.Count.EqualTo(50));
		});
	}

	[Test]
	public async Task Names_are_unique_ignoring_case_but_a_folder_may_keep_its_own_name()
	{
		var first = await _store.AddAsync("Videos", _folder.Root, 5);

		var duplicate = await Assert.ThrowsAsync<MonitoredFolderException>(() => _store.AddAsync("videos", _folder.Root, 5));
		var updated = await _store.UpdateAsync(first.Id, "Videos", _folder.Root, 10);

		Assert.Multiple(() =>
		{
			Assert.That(duplicate!.Error, Is.EqualTo(MonitoredFolderError.DuplicateName));
			Assert.That(updated.IntervalMinutes, Is.EqualTo(10));
		});
	}

	[TestCase("")]
	[TestCase("   ")]
	public async Task An_empty_name_is_refused(string name)
	{
		var exception = await Assert.ThrowsAsync<MonitoredFolderException>(() => _store.AddAsync(name, _folder.Root, 5));

		Assert.That(exception!.Error, Is.EqualTo(MonitoredFolderError.InvalidName));
	}

	[TestCase("relative/folder")]
	[TestCase("")]
	public async Task A_path_that_is_not_a_full_path_is_refused_with_a_message(string path)
	{
		var exception = await Assert.ThrowsAsync<MonitoredFolderException>(() => _store.AddAsync("A", path, 5));

		Assert.Multiple(() =>
		{
			Assert.That(exception!.Error, Is.EqualTo(MonitoredFolderError.InvalidPath));
			Assert.That(exception.Detail.IsEmpty, Is.False);
		});
	}

	[Test]
	public async Task A_slug_is_kept_when_the_folder_is_renamed()
	{
		var added = await _store.AddAsync("Downloads", _folder.Root, 5);

		var renamed = await _store.UpdateAsync(added.Id, "Incoming", _folder.Root, 5);

		Assert.Multiple(() =>
		{
			Assert.That(renamed.Name, Is.EqualTo("Incoming"));
			Assert.That(renamed.Slug, Is.EqualTo("downloads"));
		});
	}

	[Test]
	public async Task Names_that_slugify_to_the_same_text_get_a_numbered_suffix()
	{
		var first = await _store.AddAsync("My Folder", _folder.Root, 5);
		var second = await _store.AddAsync("my-folder", _folder.Root, 5);

		Assert.Multiple(() =>
		{
			Assert.That(first.Slug, Is.EqualTo("my_folder"));
			Assert.That(second.Slug, Is.EqualTo("my_folder_2"));
		});
	}

	[Test]
	public async Task A_name_without_latin_letters_gets_a_slug_from_its_id()
	{
		var folder = await _store.AddAsync("ダウンロード", _folder.Root, 5);

		Assert.That(folder.Slug, Is.EqualTo("folder_" + folder.Id.ToString("N")[..8]));
	}

	[Test]
	public async Task A_long_name_gives_a_slug_of_at_most_thirty_characters_even_with_a_suffix()
	{
		var name = new string('a', 80);
		var first = await _store.AddAsync(name, _folder.Root, 5);
		var second = await _store.AddAsync(name + " copy", _folder.Root, 5);

		Assert.Multiple(() =>
		{
			Assert.That(first.Slug, Has.Length.EqualTo(30));
			Assert.That(second.Slug, Has.Length.LessThanOrEqualTo(30));
			Assert.That(second.Slug, Is.Not.EqualTo(first.Slug));
			Assert.That(("file-system-folder-" + second.Slug + "-size-gb").Length, Is.LessThanOrEqualTo(64));
		});
	}

	[Test]
	public async Task Removing_a_folder_drops_it_from_the_stored_list()
	{
		var kept = await _store.AddAsync("Kept", _folder.Root, 5);
		var removed = await _store.AddAsync("Removed", _folder.Root, 5);

		await _store.RemoveAsync(removed.Id);
		using var reloaded = new MonitoredFolderStore(_storage, Logger.None);
		await reloaded.LoadAsync();

		Assert.That(reloaded.Folders.Select(folder => folder.Id), Is.EqualTo(new[] { kept.Id }));
	}

	[Test]
	public async Task An_unreadable_list_is_read_only_and_refuses_changes()
	{
		_storage.Put(MonitoredFolderStore.IndexKey, "{ not json");
		using var store = new MonitoredFolderStore(_storage, Logger.None);
		await store.LoadAsync();

		var exception = await Assert.ThrowsAsync<MonitoredFolderException>(() => store.AddAsync("A", _folder.Root, 5));

		Assert.Multiple(() =>
		{
			Assert.That(store.IsReadOnly, Is.True);
			Assert.That(exception!.Error, Is.EqualTo(MonitoredFolderError.ReadOnly));
			Assert.That(_storage.Documents[MonitoredFolderStore.IndexKey], Is.EqualTo("{ not json"));
		});
	}
}
