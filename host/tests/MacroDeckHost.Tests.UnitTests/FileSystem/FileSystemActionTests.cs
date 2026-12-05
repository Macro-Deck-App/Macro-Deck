using System.Text;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.FileSystem;
using MacroDeckHost.Integrations.FileSystem.Native;
using Serilog.Core;

namespace MacroDeckHost.Tests.UnitTests.FileSystem;

[TestFixture]
internal sealed class FileSystemActionTests
{
	private TempFolder _folder = null!;
	private FakeTrash _trash = null!;
	private FakeFileSystemContext _context = null!;
	private FileSystemIntegration _integration = null!;

	[SetUp]
	public async Task SetUp()
	{
		_folder = new TempFolder();
		_trash = new FakeTrash();
		_context = new FakeFileSystemContext();
		_integration = new FileSystemIntegration(_trash, TimeProvider.System, Logger.None);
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
	public async Task Creating_a_file_honours_the_chosen_overwrite_behaviour()
	{
		var path = _folder.Combine("notes.txt");

		var created = await RunAsync("create-file", ("path", path), ("content", "first"));
		var refused = await RunAsync("create-file", ("path", path), ("content", "second"));
		var kept = await RunAsync("create-file", ("path", path), ("content", "third"), ("ifExists", "keep"));
		var keptContent = await File.ReadAllTextAsync(path);
		var replaced = await RunAsync("create-file",
			("path", path),
			("content", "fourth"),
			("ifExists", "overwrite"));
		var noParent = await RunAsync("create-file", ("path", _folder.Combine("missing", "a.txt")));

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(created.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(refused.ErrorCode, Is.EqualTo(ActionErrorCodes.ProviderRejected));
			Assert.That(kept.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(keptContent, Is.EqualTo("first"));
			Assert.That(replaced.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(await File.ReadAllTextAsync(path), Is.EqualTo("fourth"));
			Assert.That(noParent.ErrorCode, Is.EqualTo(ActionErrorCodes.NotFound));
			Assert.That(Directory.Exists(_folder.Combine("missing")), Is.False);
		});
	}

	[Test]
	public async Task Paths_must_be_full_paths_and_tilde_means_the_home_folder()
	{
		_context.Variable("exists", VariableType.Boolean);
		var relative = await RunAsync("create-file", ("path", "notes.txt"));
		var home = await RunAsync("folder-exists", ("path", "~"), ("outputVariable", "exists"));

		Assert.Multiple(() =>
		{
			Assert.That(relative.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(File.Exists(Path.Join(Environment.CurrentDirectory, "notes.txt")), Is.False);
			Assert.That(home.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(_context.ValueOf("exists"), Is.EqualTo("true"));
		});
	}

	[Test]
	public async Task Reading_a_file_fills_the_variable_even_while_another_program_writes_to_it()
	{
		_context.Variable("log", VariableType.Text);
		var path = _folder.Combine("app.log");
		await using var writer = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
		await writer.WriteAsync(Encoding.UTF8.GetBytes("line one\nline two"));
		await writer.FlushAsync();

		var result = await RunAsync("read-file", ("path", path), ("outputVariable", "log"));

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(_context.ValueOf("log"), Is.EqualTo("line one\nline two"));
		});
	}

	[Test]
	public async Task Reading_refuses_folders_missing_files_and_files_over_one_megabyte()
	{
		_context.Variable("text", VariableType.Text);
		var large = _folder.Write("large.txt", new string('x', 1024 * 1024 + 1));

		var folder = await RunAsync("read-file", ("path", _folder.Root), ("outputVariable", "text"));
		var missing = await RunAsync("read-file", ("path", _folder.Combine("nope.txt")), ("outputVariable", "text"));
		var tooLarge = await RunAsync("read-file", ("path", large), ("outputVariable", "text"));

		Assert.Multiple(() =>
		{
			Assert.That(folder.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(missing.ErrorCode, Is.EqualTo(ActionErrorCodes.NotFound));
			Assert.That(tooLarge.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(_context.ValueOf("text"), Is.Null);
		});
	}

	[Test]
	public async Task Appending_adds_each_text_on_its_own_line_and_replacing_overwrites()
	{
		var path = _folder.Combine("log.txt");

		await RunAsync("write-file", ("path", path), ("content", "a"), ("mode", "append"));
		await RunAsync("write-file", ("path", path), ("content", "b"), ("mode", "append"));
		var appended = await File.ReadAllTextAsync(path);
		await RunAsync("write-file", ("path", path), ("content", "fresh"), ("mode", "replace"));

		Assert.Multiple(() =>
		{
			Assert.That(appended, Is.EqualTo("a" + Environment.NewLine + "b" + Environment.NewLine));
			Assert.That(File.ReadAllText(path), Is.EqualTo("fresh"));
		});
	}

	[Test]
	public async Task Copying_into_an_existing_folder_keeps_the_name_and_respects_existing_files()
	{
		var source = _folder.Write("clip.mp4", "video");
		var target = Directory.CreateDirectory(_folder.Combine("archive")).FullName;

		var copied = await RunAsync("copy-file", ("source", source), ("destination", target));
		File.WriteAllText(Path.Join(target, "clip.mp4"), "older");
		var refused = await RunAsync("copy-file", ("source", source), ("destination", target));
		var refusedContent = File.ReadAllText(Path.Join(target, "clip.mp4"));
		var replaced = await RunAsync("copy-file",
			("source", source),
			("destination", target),
			("ifExists", "overwrite"));

		Assert.Multiple(() =>
		{
			Assert.That(copied.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(refused.ErrorCode, Is.EqualTo(ActionErrorCodes.ProviderRejected));
			Assert.That(refusedContent, Is.EqualTo("older"));
			Assert.That(replaced.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(File.ReadAllText(Path.Join(target, "clip.mp4")), Is.EqualTo("video"));
			Assert.That(File.Exists(source), Is.True);
		});
	}

	[Test]
	public async Task Moving_and_renaming_a_file_changes_its_path()
	{
		var source = _folder.Write("raw.mkv", "video");
		var target = _folder.Combine("final.mkv");

		var moved = await RunAsync("move-file", ("source", source), ("destination", target));
		var renamed = await RunAsync("rename-file", ("path", target), ("newName", "Final.mkv"));
		var withFolder = await RunAsync("rename-file",
			("path", _folder.Combine("Final.mkv")),
			("newName", "sub/other.mkv"));

		Assert.Multiple(() =>
		{
			Assert.That(moved.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(renamed.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(Directory.GetFiles(_folder.Root).Select(Path.GetFileName),
				Is.EquivalentTo(new[] { "Final.mkv" }));
			Assert.That(withFolder.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
		});
	}

	[Test]
	public async Task Deleting_to_a_trash_that_is_not_available_keeps_the_file()
	{
		var path = _folder.Write("keep.txt", "data");
		_trash.Outcome = TrashOutcome.Unavailable;

		var trashed = await RunAsync("delete-file", ("path", path));
		var stillThere = File.Exists(path);
		var permanent = await RunAsync("delete-file", ("path", path), ("deleteMode", "permanent"));

		Assert.Multiple(() =>
		{
			Assert.That(trashed.ErrorCode, Is.EqualTo(ActionErrorCodes.Unavailable));
			Assert.That(stillThere, Is.True);
			Assert.That(permanent.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(File.Exists(path), Is.False);
		});
	}

	[Test]
	public async Task A_folder_with_contents_is_deleted_only_when_contents_are_included()
	{
		var folder = Directory.CreateDirectory(_folder.Combine("old")).FullName;
		_folder.Write(Path.Join("old", ".hidden"), "x");

		var refused = await RunAsync("delete-folder", ("path", folder), ("deleteMode", "permanent"));
		var stillThere = Directory.Exists(folder);
		var deleted = await RunAsync("delete-folder",
			("path", folder),
			("includeContents", true),
			("deleteMode", "permanent"));

		Assert.Multiple(() =>
		{
			Assert.That(refused.ErrorCode, Is.EqualTo(ActionErrorCodes.ProviderRejected));
			Assert.That(stillThere, Is.True);
			Assert.That(deleted.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(Directory.Exists(folder), Is.False);
		});
	}

	[Test]
	public async Task The_home_folder_and_drive_roots_are_never_deleted_or_moved()
	{
		var root = Path.GetPathRoot(_folder.Root)!;

		var home = await RunAsync("delete-folder", ("path", "~"), ("includeContents", true));
		var drive = await RunAsync("delete-folder", ("path", root), ("includeContents", true));
		var moved = await RunAsync("move-folder", ("source", "~"), ("destination", _folder.Combine("home")));
		var copied = await RunAsync("copy-folder", ("source", "~"), ("destination", _folder.Combine("home")));

		Assert.Multiple(() =>
		{
			Assert.That(home.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(drive.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(moved.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(copied.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(Directory.Exists(_folder.Combine("home")), Is.False);
			Assert.That(_trash.Requested, Is.Empty);
		});
	}

	[Test]
	public async Task A_folder_over_the_entry_limit_is_left_untouched_but_can_still_be_listed()
	{
		_context.Variable("count", VariableType.Numeric);
		_context.Variable("list", VariableType.Text);
		var folder = Directory.CreateDirectory(_folder.Combine("big")).FullName;
		for (var index = 0; index <= 10_000; index++)
		{
			File.WriteAllBytes(Path.Join(folder, index + ".bin"), []);
		}

		var result = await RunAsync("delete-folder",
			("path", folder),
			("includeContents", true),
			("deleteMode", "permanent"));

		var listed = await RunAsync("list-folder",
			("path", folder),
			("outputVariable", "list"),
			("countVariable", "count"));

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(Directory.GetFiles(folder), Has.Length.EqualTo(10_001));
			Assert.That(listed.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(_context.ValueOf("count"), Is.EqualTo("10001"));
		});
	}

	[Test]
	public async Task Copying_a_folder_includes_hidden_files_and_never_copies_into_itself()
	{
		var source = Directory.CreateDirectory(_folder.Combine("config")).FullName;
		_folder.Write(Path.Join("config", ".env"), "secret");
		_folder.Write(Path.Join("config", "nested", "app.json"), "{}");

		var copied = await RunAsync("copy-folder", ("source", source), ("destination", _folder.Combine("backup")));
		var intoItself = await RunAsync("copy-folder",
			("source", source),
			("destination", Path.Join(source, "nested")));

		Assert.Multiple(() =>
		{
			Assert.That(copied.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(File.ReadAllText(_folder.Combine("backup", ".env")), Is.EqualTo("secret"));
			Assert.That(File.Exists(_folder.Combine("backup", "nested", "app.json")), Is.True);
			Assert.That(intoItself.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(Directory.Exists(Path.Join(source, "nested", "config")), Is.False);
		});
	}

	[Test]
	public async Task Moving_a_folder_onto_an_existing_folder_of_the_same_name_changes_nothing()
	{
		var source = Directory.CreateDirectory(_folder.Combine("recordings")).FullName;
		_folder.Write(Path.Join("recordings", "new.mkv"), "new");
		var archive = Directory.CreateDirectory(_folder.Combine("archive")).FullName;
		_folder.Write(Path.Join("archive", "recordings", "old.mkv"), "old");

		var result = await RunAsync("move-folder", ("source", source), ("destination", archive));

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.ProviderRejected));
			Assert.That(Directory.GetFiles(Path.Join(archive, "recordings")).Select(Path.GetFileName),
				Is.EquivalentTo(new[] { "old.mkv" }));
			Assert.That(File.Exists(Path.Join(source, "new.mkv")), Is.True);
		});
	}

	[Test]
	public async Task Moving_a_folder_into_another_folder_keeps_its_name()
	{
		var source = Directory.CreateDirectory(_folder.Combine("today")).FullName;
		_folder.Write(Path.Join("today", "a.txt"), "a");
		var archive = Directory.CreateDirectory(_folder.Combine("archive")).FullName;

		var result = await RunAsync("move-folder", ("source", source), ("destination", archive));

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(File.ReadAllText(Path.Join(archive, "today", "a.txt")), Is.EqualTo("a"));
			Assert.That(Directory.Exists(source), Is.False);
		});
	}

	[Test]
	public async Task Listing_a_folder_applies_filter_kind_recursion_and_count()
	{
		_context.Variable("list", VariableType.Text);
		_context.Variable("count", VariableType.Numeric);
		_folder.Write("b.txt");
		_folder.Write("a.md");
		_folder.Write("c.log");
		_folder.Write(Path.Join("sub", "d.txt"));

		var flat = await RunAsync("list-folder",
			("path", _folder.Root),
			("filter", "*.txt;*.md"),
			("format", "names"),
			("outputVariable", "list"),
			("countVariable", "count"));
		var flatList = _context.ValueOf("list");
		var flatCount = _context.ValueOf("count");
		await RunAsync("list-folder",
			("path", _folder.Root),
			("filter", "*.txt"),
			("recursive", true),
			("outputVariable", "list"));
		var deepList = _context.ValueOf("list");
		await RunAsync("list-folder", ("path", _folder.Root), ("kind", "folders"), ("outputVariable", "list"));

		Assert.Multiple(() =>
		{
			Assert.That(flat.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(flatList, Is.EqualTo("a.md\nb.txt"));
			Assert.That(flatCount, Is.EqualTo("2"));
			Assert.That(deepList, Is.EqualTo(_folder.Combine("b.txt") + "\n" + _folder.Combine("sub", "d.txt")));
			Assert.That(_context.ValueOf("list"), Is.EqualTo(_folder.Combine("sub")));
		});
	}

	[Test]
	public async Task Finding_returns_the_newest_or_oldest_matching_file()
	{
		_context.Variable("found", VariableType.Text);
		var old = _folder.Write("old.mp4");
		var recent = _folder.Write("recent.mp4");
		var ignored = _folder.Write("newest.txt");
		File.SetLastWriteTimeUtc(old, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));
		File.SetLastWriteTimeUtc(recent, new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc));
		File.SetLastWriteTimeUtc(ignored, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

		await RunAsync("find-file", ("path", _folder.Root), ("filter", "*.mp4"), ("outputVariable", "found"));
		var newest = _context.ValueOf("found");
		await RunAsync("find-file",
			("path", _folder.Root),
			("filter", "*.mp4"),
			("which", "oldest"),
			("outputVariable", "found"));
		var oldest = _context.ValueOf("found");
		var none = await RunAsync("find-file",
			("path", _folder.Root),
			("filter", "*.mov"),
			("outputVariable", "found"));

		Assert.Multiple(() =>
		{
			Assert.That(newest, Is.EqualTo(recent));
			Assert.That(oldest, Is.EqualTo(old));
			Assert.That(none.ErrorCode, Is.EqualTo(ActionErrorCodes.NotFound));
		});
	}

	[Test]
	public async Task File_info_reports_size_as_a_number_and_the_extension_without_the_dot()
	{
		_context.Variable("size", VariableType.Numeric);
		_context.Variable("extension", VariableType.Text);
		_context.Variable("exists", VariableType.Boolean);
		var path = _folder.Write("clip.mp4", "12345");

		await RunAsync("file-info", ("path", path), ("property", "size"), ("outputVariable", "size"));
		await RunAsync("file-info", ("path", path), ("property", "extension"), ("outputVariable", "extension"));
		await RunAsync("file-exists", ("path", _folder.Combine("other.mp4")), ("outputVariable", "exists"));

		Assert.Multiple(() =>
		{
			Assert.That(_context.ValueOf("size"), Is.EqualTo("5"));
			Assert.That(_context.ValueOf("extension"), Is.EqualTo("mp4"));
			Assert.That(_context.ValueOf("exists"), Is.EqualTo("false"));
		});
	}

	[Test]
	public void Every_action_is_marked_as_touching_files()
	{
		Assert.That(_integration.Actions.Select(action => action.RiskCategory),
			Has.All.EqualTo(ActionRiskCategory.Files));
	}

	private Task<ActionResult> RunAsync(string actionId, params (string Name, object Value)[] parameters)
	{
		return FileSystemActions.RunAsync(_integration, actionId, parameters);
	}
}
