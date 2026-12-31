using System.Runtime.Versioning;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.FileSystem;
using MacroDeckHost.Integrations.FileSystem.Native;
using Serilog.Core;

namespace MacroDeckHost.Tests.UnitTests.FileSystem;

[TestFixture]
internal sealed class FileSystemIntegrityTests
{
	private TempFolder _folder = null!;
	private FakeTrash _trash = null!;
	private FakeFileSystemContext _context = null!;
	private FileSystemIntegration _integration = null!;
	private Action<string, string> _moveDirectory = null!;

	[SetUp]
	public async Task SetUp()
	{
		_folder = new TempFolder();
		_trash = new FakeTrash();
		_context = new FakeFileSystemContext();
		_moveDirectory = Directory.Move;
		_integration = new FileSystemIntegration(_trash,
			TimeProvider.System,
			Logger.None,
			(source, target) => _moveDirectory(source, target));
		await _integration.InitializeAsync(_context);
	}

	[TearDown]
	public async Task TearDown()
	{
		await _integration.ShutdownAsync();
		_integration.Dispose();
		_folder.Dispose();
	}

	private static IEnumerable<TestCaseData> ChangingActionsWithABadPath()
	{
		string[] shapes = ["doubled", "parent", "trailing"];
		foreach (var shape in shapes)
		{
			yield return Case("create-file", shape, ("path", "file"));
			yield return Case("write-file", shape, ("path", "file"), ("mode", "replace"));
			yield return Case("rename-file", shape, ("path", "file"), ("newName", "renamed.txt"));
			yield return Case("delete-file", shape, ("path", "file"), ("deleteMode", "permanent"));
			yield return Case("copy-file", shape, ("source", "file"), ("destination", "good-file"));
			yield return Case("copy-file", shape, ("source", "good-file"), ("destination", "file"));
			yield return Case("move-file", shape, ("source", "file"), ("destination", "good-file"));
			yield return Case("move-file", shape, ("source", "good-file"), ("destination", "file"));
			yield return Case("create-folder", shape, ("path", "folder"));
			yield return Case("rename-folder", shape, ("path", "folder"), ("newName", "renamed"));
			yield return Case("delete-folder", shape, ("path", "folder"), ("includeContents", true));
			yield return Case("copy-folder", shape, ("source", "folder"), ("destination", "good-folder"));
			yield return Case("copy-folder", shape, ("source", "good-folder"), ("destination", "folder"));
			yield return Case("move-folder", shape, ("source", "folder"), ("destination", "good-folder"));
			yield return Case("move-folder", shape, ("source", "good-folder"), ("destination", "folder"));
		}

		static TestCaseData Case(string actionId, string shape, params (string Name, object Value)[] parameters)
		{
			return new TestCaseData(actionId, shape, parameters)
				.SetName($"{actionId} refuses a {shape} path in {string.Join(", ", parameters.Select(p => p.Name))}");
		}
	}

	[TestCaseSource(nameof(ChangingActionsWithABadPath))]
	public async Task A_changing_action_refuses_a_path_with_an_empty_or_parent_segment_and_changes_nothing(
		string actionId,
		string shape,
		(string Name, object Value)[] parameters)
	{
		_folder.Write(Path.Join("sub", "data.txt"), "sub data");
		_folder.Write("data.txt", "root data");
		_folder.Write(Path.Join("sub", "inner", "keep.txt"), "inner");
		_folder.Write(Path.Join("source", "a.txt"), "a");
		_folder.Write("source.txt", "source");
		var before = Snapshot();
		var resolved = parameters.Select(parameter => (parameter.Name, Resolve(parameter.Value, shape))).ToArray();

		var result = await RunAsync(actionId, resolved);

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(KeyOf(result), Does.EndWith("Errors.PathHasEmptySegment"));
			Assert.That(Snapshot(), Is.EqualTo(before));
		});
	}

	[Test]
	public async Task A_drive_root_is_a_valid_path_for_a_changing_action_and_reading_actions_stay_lenient()
	{
		_context.Variable("exists", VariableType.Boolean);
		_folder.Write(Path.Join("sub", "data.txt"), "x");
		var root = Path.GetPathRoot(_folder.Root)!;

		var createdRoot = await RunAsync("create-folder", ("path", root));
		await RunAsync("file-exists", ("path", _folder.Root + "/sub//data.txt"), ("outputVariable", "exists"));
		var doubled = _context.ValueOf("exists");
		await RunAsync("folder-exists", ("path", _folder.Root + "/sub/"), ("outputVariable", "exists"));
		var trailing = _context.ValueOf("exists");

		Assert.Multiple(() =>
		{
			Assert.That(createdRoot.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(FileSystemPaths.HasEmptySegment(root), Is.False);
			Assert.That(doubled, Is.EqualTo("true"));
			Assert.That(trailing, Is.EqualTo("true"));
		});
	}

	[Test]
	public async Task Writing_without_a_chosen_mode_appends_instead_of_replacing()
	{
		var path = _folder.Write("log.txt", "kept" + Environment.NewLine);

		var result = await RunAsync("write-file", ("path", path), ("content", "added"));

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(File.ReadAllText(path),
				Is.EqualTo("kept" + Environment.NewLine + "added" + Environment.NewLine));
		});
	}

	[Test]
	[Platform(Exclude = "Win")]
	[UnsupportedOSPlatform("windows")]
	public async Task Replacing_a_file_keeps_its_permissions_and_leaves_no_temporary_file()
	{
		var path = _folder.Write("secret.txt", "old");
		File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);

		var written = await RunAsync("write-file", ("path", path), ("content", "new"), ("mode", "replace"));
		var created = await RunAsync("create-file", ("path", path), ("content", "newer"), ("ifExists", "overwrite"));

		Assert.Multiple(() =>
		{
			Assert.That(written.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(created.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(File.ReadAllText(path), Is.EqualTo("newer"));
			Assert.That(File.GetUnixFileMode(path), Is.EqualTo(UnixFileMode.UserRead | UnixFileMode.UserWrite));
			Assert.That(Directory.GetFileSystemEntries(_folder.Root), Is.EqualTo(new[] { path }));
		});
	}

	[Test]
	public async Task A_replace_that_fails_keeps_the_old_content_and_leaves_no_temporary_file()
	{
		var path = _folder.Write("notes.txt", "old");
		using var cancelled = new CancellationTokenSource();
		await cancelled.CancelAsync();
		var action = _integration.Actions.Single(candidate => candidate.Id == "write-file");

		await Assert.CatchAsync<OperationCanceledException>(async () => await action.CreateExecutor()
			.ExecuteAsync(new ActionExecutionContext
			{
				Parameters = new Dictionary<string, object>
				{
					["path"] = path,
					["content"] = "new",
					["mode"] = "replace"
				},
				CancellationToken = cancelled.Token
			}));

		Assert.Multiple(() =>
		{
			Assert.That(File.ReadAllText(path), Is.EqualTo("old"));
			Assert.That(Directory.GetFileSystemEntries(_folder.Root), Is.EqualTo(new[] { path }));
		});
	}

	[Test]
	public async Task Replacing_or_overwriting_a_link_is_refused_and_its_target_keeps_its_content()
	{
		var elsewhere = _folder.Write(Path.Join("elsewhere", "target.txt"), "precious");
		var link = _folder.Combine("link.txt");
		CreateFileLink(link, elsewhere);
		var source = _folder.Write("source.txt", "incoming");

		var written = await RunAsync("write-file", ("path", link), ("content", "x"), ("mode", "replace"));
		var created = await RunAsync("create-file", ("path", link), ("content", "x"), ("ifExists", "overwrite"));
		var copied = await RunAsync("copy-file",
			("source", source),
			("destination", link),
			("ifExists", "overwrite"));
		var moved = await RunAsync("move-file",
			("source", source),
			("destination", link),
			("ifExists", "overwrite"));

		Assert.Multiple(() =>
		{
			foreach (var result in new[] { written, created, copied, moved })
			{
				Assert.That(KeyOf(result), Does.EndWith("Errors.DestinationIsLink"));
			}

			Assert.That(File.ReadAllText(elsewhere), Is.EqualTo("precious"));
			Assert.That(PathIdentity.IsLink(link), Is.True);
			Assert.That(File.ReadAllText(source), Is.EqualTo("incoming"));
		});
	}

	[Test]
	public async Task Overwriting_a_file_with_itself_under_another_spelling_is_refused()
	{
		var real = Directory.CreateDirectory(_folder.Combine("real")).FullName;
		var file = _folder.Write(Path.Join("real", "clip.txt"), "content");
		var alias = _folder.Link("alias", real);

		var copied = await RunAsync("copy-file",
			("source", file),
			("destination", Path.Join(alias, "clip.txt")),
			("ifExists", "overwrite"));

		Assert.Multiple(() =>
		{
			Assert.That(copied.ErrorCode, Is.EqualTo(ActionErrorCodes.ProviderRejected));
			Assert.That(File.ReadAllText(file), Is.EqualTo("content"));
		});
	}

	[Test]
	public async Task Copying_a_folder_onto_an_existing_folder_needs_merge_and_then_keeps_existing_files()
	{
		var source = _folder.Write(Path.Join("source", "new.txt"), "new");
		_folder.Write(Path.Join("source", "shared.txt"), "from source");
		_folder.Write(Path.Join("backup", "source", "old.txt"), "old");
		_folder.Write(Path.Join("backup", "source", "shared.txt"), "from target");
		var sourceFolder = Path.GetDirectoryName(source)!;
		var backup = _folder.Combine("backup");
		var target = Path.Join(backup, "source");
		var before = Snapshot();

		var refused = await RunAsync("copy-folder", ("source", sourceFolder), ("destination", backup));
		var afterRefusal = Snapshot();
		var clash = await RunAsync("copy-folder",
			("source", sourceFolder),
			("destination", backup),
			("merge", true));
		var afterClash = Snapshot();
		var merged = await RunAsync("copy-folder",
			("source", sourceFolder),
			("destination", backup),
			("merge", true),
			("ifExists", "keep"));

		Assert.Multiple(() =>
		{
			Assert.That(refused.ErrorCode, Is.EqualTo(ActionErrorCodes.ProviderRejected));
			Assert.That(afterRefusal, Is.EqualTo(before));
			Assert.That(clash.ErrorCode, Is.EqualTo(ActionErrorCodes.ProviderRejected));
			Assert.That(afterClash, Is.EqualTo(before));
			Assert.That(merged.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(File.ReadAllText(Path.Join(target, "new.txt")), Is.EqualTo("new"));
			Assert.That(File.ReadAllText(Path.Join(target, "shared.txt")), Is.EqualTo("from target"));
			Assert.That(File.ReadAllText(Path.Join(target, "old.txt")), Is.EqualTo("old"));
		});
	}

	[TestCase("root")]
	[TestCase("folder")]
	[TestCase("file")]
	public async Task Merging_never_writes_through_a_link_in_the_target(string where)
	{
		var source = Directory.CreateDirectory(_folder.Combine("source")).FullName;
		_folder.Write(Path.Join("source", "nested", "a.txt"), "incoming");
		var elsewhere = Directory.CreateDirectory(_folder.Combine("elsewhere")).FullName;
		_folder.Write(Path.Join("elsewhere", "a.txt"), "precious");
		_folder.Write(Path.Join("elsewhere", "nested", "a.txt"), "precious");
		var destination = Directory.CreateDirectory(_folder.Combine("target")).FullName;
		var merged = Path.Join(destination, "source");
		switch (where)
		{
			case "root":
				_folder.Link(Path.Join("target", "source"), elsewhere);
				break;
			case "folder":
				Directory.CreateDirectory(merged);
				_folder.Link(Path.Join("target", "source", "nested"), Path.Join(elsewhere, "nested"));
				break;
			default:
				Directory.CreateDirectory(Path.Join(merged, "nested"));
				CreateFileLink(Path.Join(merged, "nested", "a.txt"), Path.Join(elsewhere, "a.txt"));
				break;
		}

		var before = Snapshot("elsewhere");

		var result = await RunAsync("copy-folder",
			("source", source),
			("destination", destination),
			("merge", true),
			("ifExists", "overwrite"));

		Assert.Multiple(() =>
		{
			Assert.That(KeyOf(result), Does.EndWith("Errors.DestinationIsLink"));
			Assert.That(Snapshot("elsewhere"), Is.EqualTo(before));
		});
	}

	[Test]
	public async Task A_move_to_another_drive_copies_everything_and_then_removes_the_source()
	{
		var source = Directory.CreateDirectory(_folder.Combine("recordings")).FullName;
		_folder.Write(Path.Join("recordings", ".hidden"), "h");
		_folder.Write(Path.Join("recordings", "day", "clip.mkv"), "video");
		Directory.CreateDirectory(_folder.Combine("recordings", "empty"));
		_moveDirectory = (_, _) => throw CrossDevice();
		var target = _folder.Combine("archive");

		var result = await RunAsync("move-folder", ("source", source), ("destination", target));

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(Directory.Exists(source), Is.False);
			Assert.That(File.ReadAllText(Path.Join(target, ".hidden")), Is.EqualTo("h"));
			Assert.That(File.ReadAllText(Path.Join(target, "day", "clip.mkv")), Is.EqualTo("video"));
			Assert.That(Directory.Exists(Path.Join(target, "empty")), Is.True);
		});
	}

	[Test]
	public async Task A_failed_folder_move_that_is_not_a_drive_change_copies_and_deletes_nothing()
	{
		var source = _folder.Write(Path.Join("recordings", "clip.mkv"), "video");
		_moveDirectory = (_, _) => throw new IOException("device busy", 16);
		var before = Snapshot();

		var result = await RunAsync("move-folder",
			("source", Path.GetDirectoryName(source)!),
			("destination", _folder.Combine("archive")));

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.ProviderError));
			Assert.That(Snapshot(), Is.EqualTo(before));
		});
	}

	[Test]
	public async Task A_move_to_another_drive_refuses_a_folder_that_contains_a_link()
	{
		var elsewhere = _folder.Write(Path.Join("elsewhere", "precious.txt"), "precious");
		var source = Directory.CreateDirectory(_folder.Combine("source")).FullName;
		_folder.Write(Path.Join("source", "a.txt"), "a");
		_folder.Link(Path.Join("source", "shortcut"), Path.GetDirectoryName(elsewhere)!);
		_moveDirectory = (_, _) => throw CrossDevice();
		var before = Snapshot();

		var result = await RunAsync("move-folder", ("source", source), ("destination", _folder.Combine("target")));

		Assert.Multiple(() =>
		{
			Assert.That(KeyOf(result), Does.EndWith("Errors.LinkBlocksMove"));
			Assert.That(Snapshot(), Is.EqualTo(before));
		});
	}

	[Test]
	public async Task A_move_to_another_drive_keeps_a_target_that_appeared_meanwhile_and_the_source()
	{
		var source = Directory.CreateDirectory(_folder.Combine("source")).FullName;
		_folder.Write(Path.Join("source", "a.txt"), "a");
		var target = _folder.Combine("target");
		_moveDirectory = (_, _) =>
		{
			_folder.Write(Path.Join("target", "theirs.txt"), "theirs");
			throw CrossDevice();
		};

		var result = await RunAsync("move-folder", ("source", source), ("destination", target));

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.ProviderRejected));
			Assert.That(File.ReadAllText(Path.Join(target, "theirs.txt")), Is.EqualTo("theirs"));
			Assert.That(Directory.GetFileSystemEntries(target), Has.Length.EqualTo(1));
			Assert.That(File.ReadAllText(Path.Join(source, "a.txt")), Is.EqualTo("a"));
		});
	}

	[Test]
	[Platform(Exclude = "Win")]
	[UnsupportedOSPlatform("windows")]
	public async Task A_move_to_another_drive_leaves_what_it_could_not_remove_and_says_so()
	{
		var source = Directory.CreateDirectory(_folder.Combine("source")).FullName;
		_folder.Write(Path.Join("source", "a.txt"), "a");
		var locked = _folder.Write(Path.Join("source", "locked", "b.txt"), "b");
		var lockedFolder = Path.GetDirectoryName(locked)!;
		File.SetUnixFileMode(lockedFolder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
		try
		{
			if (CanCreateFileIn(lockedFolder))
			{
				Assert.Ignore("This user can write into read-only folders.");
			}

			_moveDirectory = (_, _) => throw CrossDevice();
			var target = _folder.Combine("target");

			var result = await RunAsync("move-folder", ("source", source), ("destination", target));

			Assert.Multiple(() =>
			{
				Assert.That(KeyOf(result), Does.EndWith("Errors.MovePartlyLeft"));
				Assert.That(File.ReadAllText(Path.Join(target, "a.txt")), Is.EqualTo("a"));
				Assert.That(File.ReadAllText(Path.Join(target, "locked", "b.txt")), Is.EqualTo("b"));
				Assert.That(File.ReadAllText(locked), Is.EqualTo("b"));
				Assert.That(File.Exists(Path.Join(source, "a.txt")), Is.False);
			});
		}
		finally
		{
			File.SetUnixFileMode(lockedFolder,
				UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		}
	}

	[Test]
	public async Task A_folder_is_never_copied_or_moved_into_itself_under_another_spelling()
	{
		var source = Directory.CreateDirectory(_folder.Combine("projects")).FullName;
		_folder.Write(Path.Join("projects", "sub", "a.txt"), "a");
		var alias = _folder.Link("alias", source);
		_moveDirectory = (_, _) => throw CrossDevice();
		var before = Snapshot();

		var moved = await RunAsync("move-folder",
			("source", source),
			("destination", Path.Join(alias, "sub", "inside")));
		var copied = await RunAsync("copy-folder", ("source", source), ("destination", Path.Join(alias, "sub")));

		Assert.Multiple(() =>
		{
			Assert.That(KeyOf(moved), Does.EndWith("Errors.IntoItself"));
			Assert.That(KeyOf(copied), Does.EndWith("Errors.IntoItself"));
			Assert.That(Snapshot(), Is.EqualTo(before));
		});
	}

	[TestCase("permanent", false)]
	[TestCase("permanent", true)]
	[TestCase("trash", true)]
	public async Task Deleting_a_folder_link_removes_only_the_link(string mode, bool includeContents)
	{
		var real = Directory.CreateDirectory(_folder.Combine("real")).FullName;
		_folder.Write(Path.Join("real", "precious.txt"), "precious");
		_folder.Write(Path.Join("real", "sub", "deep.txt"), "deep");
		var link = _folder.Link("shortcut", real);
		var before = Snapshot("real");

		var trailing = await RunAsync("delete-folder",
			("path", link + "/"),
			("includeContents", includeContents),
			("deleteMode", mode));
		var linkSurvivedTrailing = PathIdentity.IsLink(link);
		var result = await RunAsync("delete-folder",
			("path", link),
			("includeContents", includeContents),
			("deleteMode", mode));

		Assert.Multiple(() =>
		{
			Assert.That(trailing.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(linkSurvivedTrailing, Is.True);
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(PathIdentity.IsLink(link) || Directory.Exists(link), Is.False);
			Assert.That(Snapshot("real"), Is.EqualTo(before));
		});
	}

	[Test]
	public async Task Folders_that_contain_the_home_folder_and_mount_roots_are_protected()
	{
		var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		var homeParent = Path.GetDirectoryName(FileSystemPaths.Normalize(home))!;
		_trash.Outcome = TrashOutcome.Unavailable;

		var deleted = await RunAsync("delete-folder", ("path", homeParent));

		Assert.Multiple(() =>
		{
			Assert.That(deleted.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(KeyOf(deleted), Does.EndWith("Errors.Protected"));
			Assert.That(_trash.Requested, Is.Empty);
			Assert.That(PathIdentity.IsProtected(homeParent), Is.True);
			Assert.That(PathIdentity.IsProtected(home + Path.DirectorySeparatorChar), Is.True);
			foreach (var drive in DriveInfo.GetDrives())
			{
				Assert.That(PathIdentity.IsProtected(drive.RootDirectory.FullName), Is.True, drive.Name);
			}

			Assert.That(PathIdentity.IsProtected(_folder.Root), Is.False);
		});
	}

	private Task<ActionResult> RunAsync(string actionId, params (string Name, object Value)[] parameters)
	{
		return FileSystemActions.RunAsync(_integration, actionId, parameters);
	}

	private object Resolve(object value, string shape)
	{
		return value switch
		{
			"file" => shape switch
			{
				"doubled" => _folder.Root + "/sub//data.txt",
				"parent" => _folder.Root + "/sub/../data.txt",
				_ => _folder.Root + "/sub/data.txt/"
			},
			"folder" => shape switch
			{
				"doubled" => _folder.Root + "//sub",
				"parent" => _folder.Root + "/sub/inner/../../sub",
				_ => _folder.Root + "/sub/"
			},
			"good-file" => _folder.Combine("source.txt"),
			"good-folder" => _folder.Combine("source"),
			_ => value
		};
	}

	private SortedDictionary<string, string> Snapshot(string relative = "")
	{
		var root = _folder.Combine(relative);
		var entries = new SortedDictionary<string, string>(StringComparer.Ordinal);
		foreach (var path in Directory.EnumerateFileSystemEntries(root,
			"*",
			new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }))
		{
			var name = Path.GetRelativePath(root, path);
			entries[name] = PathIdentity.IsLink(path) ? "link"
				: Directory.Exists(path) ? "folder"
				: File.ReadAllText(path);
		}

		return entries;
	}

	private static void CreateFileLink(string path, string target)
	{
		try
		{
			File.CreateSymbolicLink(path, target);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			Assert.Ignore("Symbolic links cannot be created here: " + exception.Message);
		}
	}

	private static bool CanCreateFileIn(string folder)
	{
		var probe = Path.Join(folder, "probe");
		try
		{
			File.WriteAllText(probe, string.Empty);
			File.Delete(probe);
			return true;
		}
		catch (UnauthorizedAccessException)
		{
			return false;
		}
	}

	private static IOException CrossDevice()
	{
		return new IOException("cross-device link", OperatingSystem.IsWindows() ? unchecked((int)0x80070011) : 18);
	}

	private static string KeyOf(ActionResult result)
	{
		return result.ErrorMessage.Localized?.Key.ToString() ?? string.Empty;
	}
}
