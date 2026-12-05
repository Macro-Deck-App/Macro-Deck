using MacroDeckHost.Integrations.FileSystem.Native;

namespace MacroDeckHost.Tests.UnitTests.FileSystem;

[TestFixture]
internal sealed class MountGuardTests
{
	private TempFolder _folder = null!;

	[SetUp]
	public void SetUp()
	{
		_folder = new TempFolder();
		Directory.CreateDirectory(_folder.Combine("media", "nas"));
	}

	[TearDown]
	public void TearDown()
	{
		_folder.Dispose();
	}

	[Test]
	public void A_drive_mounted_anywhere_inside_the_folder_is_found()
	{
		var mount = _folder.Combine("media", "nas");

		var found = PathIdentity.FindMountInside(_folder.Root, [Path.GetPathRoot(_folder.Root)!, mount]);

		Assert.That(found, Is.EqualTo(FileSystemPaths.Normalize(mount)));
	}

	[Test]
	public void The_folder_itself_its_parents_and_siblings_are_not_drives_inside_it()
	{
		var media = _folder.Combine("media");
		IEnumerable<string> mounts =
		[
			Path.GetPathRoot(media)!,
			_folder.Root,
			media,
			_folder.Combine("media-other")
		];

		Assert.That(PathIdentity.FindMountInside(media, mounts), Is.Null);
	}
}
