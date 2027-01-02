using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Application.Secrets;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Accounts;
using MacroDeckHost.Infrastructure.Backups;
using MacroDeckHost.Infrastructure.Backups.Restore;
using MacroDeckHost.Infrastructure.Persistence;
using MacroDeckHost.Infrastructure.Persistence.Repositories;
using MacroDeckHost.Infrastructure.Secrets;
using MacroDeckHost.Tests.UnitTests.Backups;
using MacroDeckHost.Tests.UnitTests.Backups.Reference;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

[TestFixture]
[NonParallelizable]
public class AccountCredentialIsolationTests
{
	private static readonly string[] _storedKeys =
	[
		"connect.credentialCachedDisplayName",
		"connect.credentialCachedPictureUrl",
		"connect.credentialIssuedAt",
		"connect.credentialIssuer",
		"connect.credentialSecretId",
		"connect.credentialSubject"
	];

	private string _dataDir = null!;
	private string? _previousDataDir;
	private MacroDeckPaths _paths = null!;
	private ServiceProvider _provider = null!;
	private SecretServiceAccountCredentialStore _store = null!;

	[SetUp]
	public void SetUp()
	{
		_dataDir = Path.Combine(Path.GetTempPath(), "macro-deck-tests", Guid.NewGuid().ToString("N"));
		_previousDataDir = Environment.GetEnvironmentVariable("MACRODECK_DATA_DIR");
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _dataDir);

		_paths = new MacroDeckPaths();
		_paths.EnsureDirectoriesExist();
		DatabaseMigrationHelper.MigrateDatabase(_paths);

		var services = new ServiceCollection();
		services.AddSingleton<ILogger>(Log.Logger);
		services.AddSingleton<IMacroDeckPaths>(_paths);
		services.AddDbContext<DatabaseContext>();
		services.AddScoped<ISecretRepository, SecretRepository>();
		services.AddScoped<ISecretService, SecretService>();
		services.AddScoped<IAppPreferenceRepository, AppPreferenceRepository>();
		services.AddDataProtection()
			.PersistKeysToFileSystem(new DirectoryInfo(_paths.KeysDirectory))
			.SetApplicationName("MacroDeck");

		_provider = services.BuildServiceProvider();
		_store = new SecretServiceAccountCredentialStore(_provider.GetRequiredService<IServiceScopeFactory>(),
			AccountEndpoints.Production,
			Log.Logger);
	}

	[TearDown]
	public void TearDown()
	{
		_provider.Dispose();
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _previousDataDir);

		if (Directory.Exists(_dataDir))
		{
			Directory.Delete(_dataDir, true);
		}
	}

	[Test]
	public async Task A_saved_refresh_token_appears_nowhere_in_the_data_directory()
	{
		var marker = Marker();
		await _store.Save(new AccountCredential(marker, "sub-1", "Ada", null, DateTimeOffset.UnixEpoch));

		Assert.That(FilesContaining(marker), Is.Empty, "the refresh token was written in the clear");
		Assert.That((await _store.Load())!.RefreshToken, Is.EqualTo(marker));

		await _store.Clear();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(await _store.Load(), Is.Null);
			Assert.That(FilesContaining(marker), Is.Empty);
		});
	}

	[Test]
	public async Task A_credential_is_stored_under_the_names_of_earlier_releases()
	{
		await _store.Save(new AccountCredential(Marker(), "sub-1", "Ada", null, DateTimeOffset.UnixEpoch));

		Assert.Multiple(() =>
		{
			Assert.That(Query("SELECT ap_key FROM app_preference WHERE ap_key LIKE 'connect.%' ORDER BY ap_key;"),
				Is.EqualTo(_storedKeys));
			Assert.That(Query("SELECT s_kind FROM secret;"), Is.EqualTo(new[] { "2" }));
			Assert.That(JsonSerializer.Serialize((SecretKind)2, PersistenceJsonOptions.Default),
				Is.EqualTo("\"ConnectCredential\""));
		});
	}

	[Test]
	public async Task A_credential_stored_by_an_earlier_release_is_loaded()
	{
		var token = Marker();
		var issuedAt = new DateTimeOffset(2026, 11, 5, 8, 30, 0, TimeSpan.Zero);
		using (var scope = _provider.CreateScope())
		{
			var secretId = await scope.ServiceProvider.GetRequiredService<ISecretService>()
				.Create(token, (SecretKind)2);
			var preferences = scope.ServiceProvider.GetRequiredService<IAppPreferenceRepository>();
			await preferences.SetValue("connect.credentialSecretId", secretId.ToString("D"));
			await preferences.SetValue("connect.credentialIssuer", "https://auth.macro-deck.app");
			await preferences.SetValue("connect.credentialSubject", "sub-1");
			await preferences.SetValue("connect.credentialCachedDisplayName", "Ada");
			await preferences.SetValue("connect.credentialCachedPictureUrl", "https://auth.macro-deck.app/assets/a");
			await preferences.SetValue("connect.credentialIssuedAt", "2026-11-05T08:30:00.0000000+00:00");
		}

		Assert.That(await _store.Load(),
			Is.EqualTo(new AccountCredential(token,
				"sub-1",
				"Ada",
				"https://auth.macro-deck.app/assets/a",
				issuedAt)));
	}

	[Test]
	public async Task The_suspension_floor_is_stored_under_the_name_of_earlier_releases()
	{
		var notBefore = new DateTimeOffset(2026, 11, 5, 8, 30, 0, TimeSpan.Zero);
		var floor = new AccountSuspensionFloor(_provider.GetRequiredService<IServiceScopeFactory>());

		await floor.Write(notBefore);

		Assert.That(Query("SELECT ap_value FROM app_preference WHERE ap_key = 'connect.suspensionRetryNotBefore';"),
			Is.EqualTo(new[] { "2026-11-05T08:30:00.0000000+00:00" }));
		Assert.That(await floor.Read(), Is.EqualTo(notBefore));
	}

	[Test]
	public async Task A_credential_is_only_loaded_for_the_issuer_that_saved_it()
	{
		await _store.Save(new AccountCredential(Marker(), "sub-1", "Ada", null, DateTimeOffset.UnixEpoch));
		var other = new SecretServiceAccountCredentialStore(_provider.GetRequiredService<IServiceScopeFactory>(),
			new AccountEndpoints("https://auth.test", "client-1"),
			Log.Logger);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(await other.Load(), Is.Null);
			Assert.That(AccountSecretRows(), Is.Zero);
		});
	}

	[TestCase("")]
	[TestCase("https://accounts.macro-deck.app/")]
	public async Task A_credential_from_the_previous_identity_provider_is_dropped_on_load(string storedIssuer)
	{
		await _store.Save(new AccountCredential(Marker(), "sub-1", "Ada", null, DateTimeOffset.UnixEpoch));

		using (var scope = _provider.CreateScope())
		{
			await scope.ServiceProvider.GetRequiredService<IAppPreferenceRepository>()
				.SetValue(AppPreferenceService.AccountCredentialIssuerKey, storedIssuer);
		}

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(await _store.Load(), Is.Null);
			Assert.That(AccountSecretRows(), Is.Zero, "the old refresh token was kept");
		});
	}

	[Test]
	public async Task A_backup_archive_carries_no_account_credential()
	{
		var marker = Marker();
		await _store.Save(new AccountCredential(marker, "sub-1", "Ada", null, DateTimeOffset.UnixEpoch));

		var recoveryKey = RandomNumberGenerator.GetBytes(32);
		var source = new BackupSnapshotSource(_paths);
		var snapshot = Path.Combine(_dataDir, "snapshot.db");
		await source.CopyDatabase(snapshot);

		using (var copy = new SqliteConnection($"Data Source={snapshot};Pooling=False"))
		{
			copy.Open();
			using var mode = copy.CreateCommand();
			mode.CommandText = "PRAGMA journal_mode;";
			Assert.That(mode.ExecuteScalar(), Is.EqualTo("delete"), "the snapshot kept the live WAL journal");
		}

		using var archive
			= new MemoryStream(await ArchiveRequests.Write(Manifest(), source.Plan(), snapshot, recoveryKey));
		var payload = Path.Combine(_dataDir, "payload.zip");
		await new BackupArchiveReader().DecryptPayload(archive, recoveryKey, payload);

		var hits = new List<string>();
		using (var inner = await ZipFile.OpenReadAsync(payload))
		{
			foreach (var entry in inner.Entries)
			{
				using var stream = await entry.OpenAsync();
				using var buffer = new MemoryStream();
				await stream.CopyToAsync(buffer);

				if (ContainsMarker(buffer.ToArray(), marker))
				{
					hits.Add(entry.FullName);
				}
			}
		}

		Assert.That(hits, Is.Empty, "the archive carried the account credential");
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task The_archived_database_holds_no_bytes_of_any_credential(bool signedOut)
	{
		using var scope = _provider.CreateScope();
		var secrets = scope.ServiceProvider.GetRequiredService<ISecretService>();
		var stored = new List<string>();
		for (var i = 0; i < 40; i++)
		{
			// Growing tokens between other secrets move the row, so the live database keeps bytes of earlier ones.
			await secrets.Create(Marker(), SecretKind.Secret);
			var token = string.Concat(Enumerable.Repeat(Marker(), i + 1));
			await _store.Save(new AccountCredential(token, "sub-1", "Ada", null, DateTimeOffset.UnixEpoch));
			stored.Add(StoredCredential());
		}

		if (signedOut)
		{
			await _store.Clear();
		}

		var snapshot = Path.Combine(_dataDir, "snapshot.db");
		await new BackupSnapshotSource(_paths).CopyDatabase(snapshot);

		var content = await File.ReadAllBytesAsync(snapshot);
		Assert.Multiple(() =>
		{
			Assert.That(stored.Count(value => LeavesTraces(content, value)), Is.Zero);
			Assert.That(Directory.EnumerateFiles(_dataDir, "snapshot.db*"), Is.EqualTo(new[] { snapshot }));
		});
	}

	[Test]
	public async Task Restoring_an_archive_from_another_machine_does_not_resurrect_a_session()
	{
		// The archive is built on another machine that was signed in; this installation is not.
		await _store.Save(new AccountCredential(Marker(), "sub-elsewhere", "Ada", null, DateTimeOffset.UnixEpoch));

		var foreignDatabase = Path.Combine(_dataDir, "foreign.db");
		using (var live = new SqliteConnection($"Data Source={_paths.DatabasePath};Pooling=False"))
		{
			live.Open();
			using var copy = live.CreateCommand();
			copy.CommandText = $"VACUUM INTO '{foreignDatabase.Replace("'", "''")}';";
			copy.ExecuteNonQuery();
		}

		await _store.Clear();

		var applyDirectory = Path.Combine(_paths.RestoreStagingDirectory, "apply");
		Directory.CreateDirectory(applyDirectory);

		var document = new PendingRestoreDocument
		{
			RestoreId = Guid.NewGuid(),
			BackupId = Guid.NewGuid(),
			StagedAt = DateTimeOffset.UnixEpoch,
			Components = [.. BackupComponentGroups.AllIds],
			StagingDirectory = _paths.RestoreStagingDirectory,
			ApplyDirectory = applyDirectory,
			DatabasePath = foreignDatabase,
			Tables = ["secret", "app_preference"]
		};

		await File.WriteAllBytesAsync(Path.Combine(_paths.RestoreStagingDirectory, PendingRestoreDocument.FileName),
			JsonSerializer.SerializeToUtf8Bytes(document, PersistenceJsonOptions.Default));

		Assert.That(StagedRestoreApplier.ApplyPending(_paths), Is.EqualTo(StagedRestoreOutcome.Applied));

		// The foreign archive really did carry an account secret row; what must not survive is the pointer
		// that would turn it back into a session.
		Assert.That(AccountSecretRows(), Is.GreaterThan(0));
		Assert.That(await _store.Load(), Is.Null);
	}

	private static bool ContainsMarker(byte[] content, string marker)
	{
		return Contains(content, Encoding.UTF8.GetBytes(marker))
			|| Contains(content, Encoding.Unicode.GetBytes(marker))
			|| Contains(content, Encoding.UTF8.GetBytes(Convert.ToBase64String(Encoding.UTF8.GetBytes(marker))));
	}

	private static bool Contains(byte[] haystack, byte[] needle)
	{
		return haystack.AsSpan().IndexOf(needle) >= 0;
	}

	private static bool LeavesTraces(byte[] content, string value)
	{
		return value.Chunk(48).Any(part => part.Length == 48 && Contains(content, Encoding.UTF8.GetBytes(part)));
	}

	private static string Marker()
	{
		return Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
	}

	private static BackupArchiveManifest Manifest()
	{
		return new BackupArchiveManifest
		{
			BackupId = Guid.NewGuid(),
			MacroDeckVersion = "3.0.0",
			CreatedAt = DateTimeOffset.UnixEpoch,
			Trigger = BackupTrigger.Manual,
			RecoveryKeyId = "test",
			HostPlatform = "test",
			Components = [.. BackupComponentGroups.AllIds]
		};
	}

	private List<string> FilesContaining(string marker)
	{
		var hits = new List<string>();

		foreach (var file in Directory.EnumerateFiles(_dataDir, "*", SearchOption.AllDirectories))
		{
			try
			{
				if (ContainsMarker(File.ReadAllBytes(file), marker))
				{
					hits.Add(file);
				}
			}
			catch (IOException)
			{
			}
		}

		return hits;
	}

	private List<string> Query(string sql)
	{
		using var connection = new SqliteConnection(
			new SqliteConnectionStringBuilder { DataSource = _paths.DatabasePath }.ToString());
		connection.Open();

		using var command = connection.CreateCommand();
		command.CommandText = sql;
		using var reader = command.ExecuteReader();
		var values = new List<string>();
		while (reader.Read())
		{
			values.Add(reader.GetString(0));
		}

		return values;
	}

	private string StoredCredential()
	{
		using var connection = new SqliteConnection(
			new SqliteConnectionStringBuilder { DataSource = _paths.DatabasePath }.ToString());
		connection.Open();

		using var command = connection.CreateCommand();
		command.CommandText
			= $"SELECT s_encrypted_value FROM secret WHERE s_kind = {(int)SecretKind.ConnectCredential};";

		return (string)command.ExecuteScalar()!;
	}

	private int AccountSecretRows()
	{
		using var connection = new SqliteConnection(
			new SqliteConnectionStringBuilder { DataSource = _paths.DatabasePath }.ToString());
		connection.Open();

		using var command = connection.CreateCommand();
		command.CommandText = $"SELECT COUNT(*) FROM secret WHERE s_kind = {(int)SecretKind.ConnectCredential};";

		return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
	}
}
