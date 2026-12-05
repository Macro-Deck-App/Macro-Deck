using System.Diagnostics;
using System.Runtime.Versioning;
using MacroDeckHost.Integrations.FileSystem.Actions;
using MacroDeckHost.Integrations.FileSystem.Native;

namespace MacroDeckHost.Tests.UnitTests.Windows.FileSystem;

[TestFixture]
[Platform("Win")]
[SupportedOSPlatform("windows")]
public class FileSystemJunctionTests
{
	private string _root = null!;
	private string _target = null!;
	private string _junction = null!;

	[SetUp]
	public void SetUp()
	{
		_root = Path.Combine(Path.GetTempPath(), "md-fs-junction-" + Guid.NewGuid().ToString("N"));
		_target = Path.Combine(_root, "target");
		Directory.CreateDirectory(Path.Combine(_target, "sub"));
		File.WriteAllText(Path.Combine(_target, "precious.txt"), "precious");
		File.WriteAllText(Path.Combine(_target, "sub", "deep.txt"), "deep");
		_junction = Path.Combine(_root, "junction");
		CreateJunction(_junction, _target);
	}

	[TearDown]
	public void TearDown()
	{
		if (Directory.Exists(_junction) && new DirectoryInfo(_junction).LinkTarget is not null)
		{
			Directory.Delete(_junction, false);
		}

		if (Directory.Exists(_root))
		{
			Directory.Delete(_root, true);
		}
	}

	[Test]
	public void A_junction_counts_as_a_link_and_is_never_walked_into()
	{
		var items = TreeWalker.Walk(_root, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(PathIdentity.IsLink(_junction), Is.True);
			Assert.That(items.Single(item => item.Name == "junction").IsLink, Is.True);
			Assert.That(items.Count(item => item.Name == "precious.txt"), Is.EqualTo(1));
			Assert.That(PathIdentity.IsSameOrInside(_target, Path.Combine(_junction, "sub")), Is.True);
			Assert.That(WindowsFileIdentity.TryGet(_junction, out var junctionId), Is.True);
			Assert.That(WindowsFileIdentity.TryGet(_target, out var targetId), Is.True);
			Assert.That(junctionId, Is.EqualTo(targetId));
		});
	}

	[Test]
	public async Task Deleting_a_junction_permanently_removes_only_the_junction()
	{
		await FileOperations.DeleteFolderAsync(_junction,
			true,
			FileSystemParameters.DeletePermanently,
			new UnavailableTrash(),
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(Directory.Exists(_junction), Is.False);
			Assert.That(File.ReadAllText(Path.Combine(_target, "precious.txt")), Is.EqualTo("precious"));
			Assert.That(File.ReadAllText(Path.Combine(_target, "sub", "deep.txt")), Is.EqualTo("deep"));
		});
	}

	[Test]
	public async Task Moving_a_junction_to_the_recycle_bin_keeps_its_target()
	{
		TrashOutcome outcome;
		try
		{
			await FileOperations.DeleteFolderAsync(_junction,
				true,
				FileSystemParameters.DeleteToTrash,
				new WindowsTrash(),
				CancellationToken.None);
			outcome = TrashOutcome.Moved;
		}
		catch (FileSystemActionException)
		{
			outcome = TrashOutcome.Unavailable;
		}

		Assert.Multiple(() =>
		{
			Assert.That(File.ReadAllText(Path.Combine(_target, "precious.txt")), Is.EqualTo("precious"));
			Assert.That(File.ReadAllText(Path.Combine(_target, "sub", "deep.txt")), Is.EqualTo("deep"));
			Assert.That(outcome == TrashOutcome.Unavailable || !Directory.Exists(_junction), Is.True);
		});
	}

	private static void CreateJunction(string path, string target)
	{
		var start = new ProcessStartInfo("cmd.exe")
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true
		};
		start.ArgumentList.Add("/c");
		start.ArgumentList.Add("mklink");
		start.ArgumentList.Add("/J");
		start.ArgumentList.Add(path);
		start.ArgumentList.Add(target);
		using var process = Process.Start(start)!;
		process.WaitForExit(10_000);
		Assert.That(Directory.Exists(path), Is.True, "the junction could not be created");
	}
}
