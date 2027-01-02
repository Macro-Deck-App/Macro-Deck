using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;

namespace MacroDeckHost.Infrastructure.Backups;

public sealed class BackupSnapshotSource : IBackupSnapshotSource
{
	private const int SqliteFull = 13;

	private static readonly TimeSpan _busyTimeout = TimeSpan.FromSeconds(10);

	private readonly IMacroDeckPaths _paths;

	public BackupSnapshotSource(IMacroDeckPaths paths)
	{
		_paths = paths;
	}

	public BackupSnapshotPlan Plan()
	{
		var files = new List<BackupSnapshotFile>();
		var skipped = new List<BackupSkippedEntry>();
		var total = 0L;

		foreach (var absolute in Directory.EnumerateFiles(_paths.DataRootDirectory, "*", SearchOption.AllDirectories))
		{
			var relative = Path.GetRelativePath(_paths.DataRootDirectory, absolute).Replace('\\', '/');

			if (BackupComponentGroups.IsExcluded(relative) || BackupComponentGroups.IsSidecar(relative))
			{
				continue;
			}

			var owner = BackupComponentGroups.Owner(relative);
			if (owner is null)
			{
				continue;
			}

			try
			{
				total += new FileInfo(absolute).Length;
				files.Add(new BackupSnapshotFile(relative, absolute, owner.Value));
			}
			catch (IOException e)
			{
				skipped.Add(new BackupSkippedEntry { Path = relative, Reason = e.Message });
			}
		}

		return new BackupSnapshotPlan(files, skipped, total);
	}

	public async Task<string> CopyDatabase(string destinationPath, CancellationToken cancellationToken = default)
	{
		try
		{
			return await CopyAndStrip(destinationPath, cancellationToken);
		}
		catch (SqliteException e)
		{
			throw new BackupSnapshotException(e.SqliteErrorCode == SqliteFull
					? BackupError.InsufficientDiskSpace
					: BackupError.SnapshotFailed,
				$"The database snapshot failed: {e.Message}",
				e);
		}
	}

	private async Task<string> CopyAndStrip(string destinationPath, CancellationToken cancellationToken)
	{
		await using var source = new SqliteConnection(Unpooled(_paths.DatabasePath));
		await using var destination = new SqliteConnection(Unpooled(destinationPath));

		await source.OpenAsync(cancellationToken);
		await destination.OpenAsync(cancellationToken);
		await SetBusyTimeout(source, cancellationToken);
		source.BackupDatabase(destination);
		// The copy inherits WAL; rollback mode writes the strip into the archived file itself instead of a
		// -wal sidecar only a checkpoint on close would fold in, and keeps archives in their old format.
		await SetRollbackJournal(destination, cancellationToken);
		await StripAccountCredential(destination, cancellationToken);

		await using var check = destination.CreateCommand();
		check.CommandText = "PRAGMA integrity_check;";
		var result = (string?)await check.ExecuteScalarAsync(cancellationToken);

		if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidOperationException($"The database snapshot failed its integrity check: {result}.");
		}

		return destinationPath;
	}

	// The account credential is bound to the machine that signed in. It is removed from the copy, never from
	// the live database, and a copy that may still hold it must not be archived. No setting may turn this off.
	private static async Task StripAccountCredential(SqliteConnection destination, CancellationToken ct)
	{
		(string Table, string Filter)[] credentialRows =
		[
			("secret", $"s_kind = {(int)SecretKind.ConnectCredential}"),
			("app_preference", "ap_key LIKE 'connect.%'")
		];

		await Execute(destination, "PRAGMA secure_delete=ON;", ct);

		var stripped = new List<(string Table, string Filter)>();
		foreach (var rows in credentialRows)
		{
			if (await Count(destination, $"sqlite_master WHERE type = 'table' AND name = '{rows.Table}'", ct) == 0)
			{
				continue;
			}

			await Execute(destination, $"DELETE FROM {rows.Table} WHERE {rows.Filter};", ct);
			stripped.Add(rows);
		}

		// Free space copied from the live database holds bytes of earlier credentials, which only a rebuild drops.
		await Execute(destination, "VACUUM;", ct);

		foreach (var rows in stripped)
		{
			if (await Count(destination, $"{rows.Table} WHERE {rows.Filter}", ct) != 0)
			{
				throw new BackupSnapshotException(BackupError.SnapshotFailed,
					$"The account credential could not be removed from the table '{rows.Table}' of the snapshot.");
			}
		}
	}

	private static async Task Execute(SqliteConnection connection, string sql, CancellationToken ct)
	{
		await using var command = connection.CreateCommand();
		command.CommandText = sql;
		await command.ExecuteNonQueryAsync(ct);
	}

	private static async Task<long> Count(SqliteConnection connection, string rows, CancellationToken ct)
	{
		await using var command = connection.CreateCommand();
		command.CommandText = $"SELECT COUNT(*) FROM {rows};";

		return (long)(await command.ExecuteScalarAsync(ct))!;
	}

	// BackupDatabase does not retry a busy database the way Microsoft.Data.Sqlite commands do; SQLite's own
	// busy handler makes it wait for a host write that holds the lock instead of failing the backup.
	private static async Task SetBusyTimeout(SqliteConnection source, CancellationToken ct)
	{
		await using var command = source.CreateCommand();
		command.CommandText = $"PRAGMA busy_timeout = {(int)_busyTimeout.TotalMilliseconds};";
		await command.ExecuteNonQueryAsync(ct);
	}

	private static async Task SetRollbackJournal(SqliteConnection destination, CancellationToken ct)
	{
		await using var command = destination.CreateCommand();
		command.CommandText = "PRAGMA journal_mode=DELETE;";
		await command.ExecuteNonQueryAsync(ct);
	}

	public string ReadSchemaVersion(string databasePath)
	{
		using var connection = new SqliteConnection(Unpooled(databasePath));
		connection.Open();

		return ReadScalar(connection,
				$"SELECT \"MigrationId\" FROM \"{DatabaseMigrationHelper.HistoryTable}\" "
				+ "ORDER BY \"MigrationId\" DESC LIMIT 1;")
			?? ReadScalar(connection,
				$"SELECT version FROM {DatabaseMigrationHelper.LegacyHistoryTable} ORDER BY id DESC LIMIT 1;")
			?? string.Empty;
	}

	private static string? ReadScalar(SqliteConnection connection, string sql)
	{
		using var command = connection.CreateCommand();
		command.CommandText = sql;

		try
		{
			return command.ExecuteScalar() as string;
		}
		catch (SqliteException)
		{
			return null;
		}
	}

	// Pooling is off for every snapshot connection: a pooled connection keeps the sqlite3 file handle
	// open after it is disposed, and SQLite holds that handle for writing. On Windows the next opener
	// of the staged copy - the archive writer, which asks for FileShare.Read - then hits a sharing
	// violation, and the staging directory cannot be deleted either.
	private static string Unpooled(string databasePath)
	{
		return new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString();
	}
}
