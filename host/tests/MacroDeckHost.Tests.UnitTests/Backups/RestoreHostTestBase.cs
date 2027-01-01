using MacroDeckHost.Application.Paths;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups.Restore;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.Data.Sqlite;

namespace MacroDeckHost.Tests.UnitTests.Backups;

// Runs a restore the way a start does: stage it in one host, apply it while none runs, start the next one.
public abstract class RestoreHostTestBase
{
	protected string DataDirectory { get; private set; } = null!;
	private string? _previousDataDir;
	protected private InProcessHost Host { get; private set; } = null!;

	[SetUp]
	public async Task SetUp()
	{
		DataDirectory = Path.Combine(Path.GetTempPath(), "macro-deck-tests", Guid.NewGuid().ToString("N"));
		_previousDataDir = Environment.GetEnvironmentVariable("MACRODECK_DATA_DIR");
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", DataDirectory);
		await StartHost();
		await Host.SetUpAccountAsync();
	}

	[TearDown]
	public async Task TearDown()
	{
		await Host.DisposeAsync();
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _previousDataDir);
		SqliteConnection.ClearAllPools();
		if (Directory.Exists(DataDirectory))
		{
			Directory.Delete(DataDirectory, true);
		}
	}

	protected async Task<string> CreateBackup()
	{
		var response = await Host.SendAsync(HttpMethod.Post, "/api/backups", new { note = "restore" }, loopback: true);
		var created = await InProcessHost.ReadJsonAsync(response);
		Assert.That(created.GetProperty("success").GetBoolean(), Is.True, created.ToString());

		return created.GetProperty("backup").GetProperty("id").GetString()!;
	}

	protected async Task Restore(
		string backupId,
		BackupComponentGroup component,
		Action? beforeStart = null,
		string? recoveryKey = null,
		Action? beforeApply = null,
		StagedRestoreOutcome expected = StagedRestoreOutcome.Applied)
	{
		var response = await Host.SendAsync(HttpMethod.Post,
			"/api/backups/restore/prepare",
			new { backupId, components = new[] { component.ToString() }, recoveryKey },
			loopback: true);
		var prepared = await InProcessHost.ReadJsonAsync(response);
		Assert.That(prepared.GetProperty("success").GetBoolean(), Is.True, prepared.ToString());

		await Host.DisposeAsync();
		SqliteConnection.ClearAllPools();
		beforeApply?.Invoke();
		Assert.That(StagedRestoreApplier.ApplyPending(new MacroDeckPaths()), Is.EqualTo(expected));
		beforeStart?.Invoke();
		await StartHost();
	}

	protected static void Execute(string databasePath, string sql)
	{
		using var connection = new SqliteConnection($"Data Source={databasePath};Pooling=False");
		connection.Open();
		using var command = connection.CreateCommand();
		command.CommandText = sql;
		command.ExecuteNonQuery();
	}

	protected async Task StartHost()
	{
		Host = await InProcessHost.StartAsync(dataDirectory: DataDirectory, keepData: true);
	}
}
