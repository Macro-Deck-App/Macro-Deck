using System.Text.Json;
using MacroDeckHost.Infrastructure.Reset;
using MacroDeckHost.Infrastructure.Security.KeyRing.KeyStore;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Windows.Reset;

[TestFixture]
[Platform("Win")]
public class PendingResetFileLockTests
{
	private TestPaths _paths = null!;

	[SetUp]
	public void SetUp()
	{
		_paths = new TestPaths();
		_paths.EnsureDirectoriesExist();
	}

	[TearDown]
	public void TearDown()
	{
		_paths.Cleanup();
	}

	[Test]
	public async Task A_file_another_program_holds_open_leaves_the_installation_as_it_was()
	{
		var plugin = Path.Combine(_paths.PluginsDirectory, "plugin.dll");
		await File.WriteAllTextAsync(_paths.DatabasePath, "database");
		await File.WriteAllTextAsync(plugin, "plugin");

		Request();
		PendingResetOutcome whileHeld;
		await using (new FileStream(plugin, FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			whileHeld = await Apply();
		}

		var databaseAfterFailure = await File.ReadAllTextAsync(_paths.DatabasePath);
		var pluginAfterFailure = await File.ReadAllTextAsync(plugin);
		var retriedByItself = await Apply();

		Request();
		var released = await Apply();

		Assert.Multiple(() =>
		{
			Assert.That(whileHeld, Is.EqualTo(PendingResetOutcome.Failed));
			Assert.That(databaseAfterFailure, Is.EqualTo("database"));
			Assert.That(pluginAfterFailure, Is.EqualTo("plugin"));
			Assert.That(retriedByItself, Is.EqualTo(PendingResetOutcome.NothingPending));
			Assert.That(released, Is.EqualTo(PendingResetOutcome.Applied));
			Assert.That(File.Exists(_paths.DatabasePath), Is.False);
			Assert.That(File.Exists(plugin), Is.False);
		});
	}

	private void Request()
	{
		File.WriteAllText(PendingResetApplier.MarkerPath(_paths),
			JsonSerializer.Serialize(new PendingResetDocument { ResetId = Guid.NewGuid() }, JsonSerializerOptions.Web));
	}

	private Task<PendingResetOutcome> Apply()
	{
		return PendingResetApplier.ApplyPending(_paths,
			() => new NullKekStore("test"),
			_ => Task.CompletedTask);
	}
}
