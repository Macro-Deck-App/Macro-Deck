using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Cryptography;
using MacroDeck.Localization;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Backups.Storage;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Backups;
using MacroDeckHost.Infrastructure.Backups.Retention;
using MacroDeckHost.Infrastructure.Backups.Storage;
using MacroDeckHost.Infrastructure.Backups.Store;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Mediator;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Backups;

internal sealed class BackupStoreHarness : IDisposable
{
	private readonly ServiceProvider _services;

	public BackupStoreHarness(ILocalizationResolver? localization = null)
	{
		Paths = new TestPaths();
		Paths.EnsureDirectoriesExist();
		Execute("CREATE TABLE app_preference (ap_key TEXT PRIMARY KEY, ap_value TEXT);");

		Keys = new FakeRecoveryKeys();
		Provider = new FaultingProvider(new LocalBackupStorageProvider(Paths));
		Progress = new RecordingProgress();
		Gate = new BackupOperationGate();

		var preferences = DispatchProxy.Create<IAppPreferenceService, PreferencesProxy>();
		((PreferencesProxy)(object)preferences).Harness = this;

		_services = new ServiceCollection()
			.AddSingleton<IBackupRecoveryKeyService>(Keys)
			.AddSingleton(preferences)
			.AddSingleton<IPublisher>(new RecordingPublisher(Published))
			.AddSingleton(localization ?? new LocalizationResolver(new LocalizationCatalogRegistry()))
			.BuildServiceProvider();
		var scopes = _services.GetRequiredService<IServiceScopeFactory>();
		var logger = new LoggerConfiguration().CreateLogger();

		var registry = new BackupStorageRegistry([Provider]);
		Health = new BackupHealthRegistry(Paths, logger);
		Stores = new BackupSnapshotStores(Health, Paths, logger);
		Sources = new BackupContentSources(registry, Stores, scopes);
		Catalog = new BackupCatalog(registry, scopes, Paths, Health, logger);
		Snapshot = new PlannedSnapshotSource(new BackupSnapshotSource(Paths));

		Service = new BackupService(Gate,
			new BackupOperationCancellation(),
			Progress,
			Snapshot,
			registry,
			Catalog,
			new BackupRetentionService(scopes,
				Catalog,
				registry,
				[new KeepLatestBackupRetentionPolicy()],
				Health,
				logger),
			Stores,
			Sources,
			Health,
			Paths,
			scopes,
			TimeProvider.System,
			logger);
	}

	public TestPaths Paths { get; }

	public FakeRecoveryKeys Keys { get; }

	public FaultingProvider Provider { get; }

	public RecordingProgress Progress { get; }

	public BackupOperationGate Gate { get; }

	public BackupHealthRegistry Health { get; }

	public BackupSnapshotStores Stores { get; }

	public BackupContentSources Sources { get; }

	public BackupCatalog Catalog { get; }

	public PlannedSnapshotSource Snapshot { get; }

	public BackupService Service { get; }

	public ConcurrentQueue<object> Published { get; } = new();

	public int KeepLatest { get; set; } = 100;

	public Guid InstallationId { get; set; }

	public string StoreRoot => Path.Combine(Paths.BackupsDirectory, "store");

	public byte[] Seed(string relativePath, int size)
	{
		var content = RandomNumberGenerator.GetBytes(size);
		Write(relativePath, content);

		return content;
	}

	public void Write(string relativePath, byte[] content)
	{
		var path = Path.Combine(Paths.BaseDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllBytes(path, content);
	}

	public async Task<BackupDescriptor> Backup()
	{
		var result = await Service.Create(new CreateBackupRequest(BackupTrigger.Manual));
		Assert.That(result.Success, Is.True, $"{result.Error}: {result.ErrorMessage}");

		return result.Data!;
	}

	public async Task<Dictionary<string, byte[]>> ReadAll(BackupDescriptor backup, string? recoveryKey = null)
	{
		var work = Path.Combine(Paths.BackupsDirectory, "read-" + Guid.NewGuid().ToString("N"));
		var opened = await Sources.Open(backup, recoveryKey, work, null, CancellationToken.None);
		Assert.That(opened.Success, Is.True, $"{opened.Error}: {opened.ErrorMessage}");

		var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
		await using (var source = opened.Data!)
		{
			foreach (var entry in source.Index.Entries)
			{
				await using var content = await source.OpenEntry(entry, CancellationToken.None);
				using var buffer = new MemoryStream();
				await content.CopyToAsync(buffer);
				files[entry.Path] = buffer.ToArray();
			}
		}

		if (Directory.Exists(work))
		{
			Directory.Delete(work, true);
		}

		return files;
	}

	public List<string> ObjectFiles()
	{
		return Directory.Exists(StoreRoot)
			?
			[
				.. Directory.EnumerateFiles(StoreRoot, "*", SearchOption.AllDirectories)
					.Where(path => Path.GetFileName(Path.GetDirectoryName(path)) == "objects")
			]
			: [];
	}

	public List<string> StoreFolders()
	{
		return Directory.Exists(StoreRoot) ? [.. Directory.EnumerateDirectories(StoreRoot)] : [];
	}

	public string SnapshotFile(BackupDescriptor backup)
	{
		return Path.Combine(Paths.BackupsDirectory, backup.StorageId.Replace('/', Path.DirectorySeparatorChar));
	}

	public void Execute(string sql)
	{
		using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
			{ DataSource = Paths.DatabasePath, Pooling = false }.ToString());
		connection.Open();

		using var command = connection.CreateCommand();
		command.CommandText = sql;
		command.ExecuteNonQuery();
	}

	public void Dispose()
	{
		Gate.Dispose();
		_services.Dispose();
		SqliteConnection.ClearAllPools();
		Paths.Cleanup();
	}

	// DispatchProxy derives from this type at run time, so it cannot be sealed.
#pragma warning disable CA1852
	public class PreferencesProxy : DispatchProxy
	{
		public BackupStoreHarness Harness { get; set; } = null!;

		protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
		{
			return targetMethod!.Name switch
			{
				nameof(IAppPreferenceService.GetInstallationId) => Task.FromResult(Harness.InstallationId),
				nameof(IAppPreferenceService.GetLocalization) => Task.FromResult(new LocalizationSettings("de")),
				nameof(IAppPreferenceService.GetBackups) => Task.FromResult(new BackupSettings("Never",
					"03:00",
					DayOfWeek.Monday,
					1,
					KeepLatestBackupRetentionPolicy.Id,
					Harness.KeepLatest,
					false,
					false)),
				_ => throw new NotSupportedException(targetMethod.Name)
			};
		}
	}

	private sealed class RecordingPublisher : IPublisher
	{
		private readonly ConcurrentQueue<object> _published;

		public RecordingPublisher(ConcurrentQueue<object> published)
		{
			_published = published;
		}

		public ValueTask Publish<TNotification>(
			TNotification notification,
			CancellationToken cancellationToken = default)
			where TNotification : INotification
		{
			_published.Enqueue(notification);

			return ValueTask.CompletedTask;
		}

		public ValueTask Publish(object notification, CancellationToken cancellationToken = default)
		{
			_published.Enqueue(notification);

			return ValueTask.CompletedTask;
		}
	}
}

internal sealed class FakeRecoveryKeys : IBackupRecoveryKeyService
{
	public byte[] Current { get; private set; } = RandomNumberGenerator.GetBytes(32);

	public string CurrentText => Convert.ToHexString(Current);

	public void Use(byte[] key)
	{
		Current = key;
	}

	public string Replace()
	{
		var previous = CurrentText;
		Current = RandomNumberGenerator.GetBytes(32);

		return previous;
	}

	public Task<BackupRecoveryKeyState> GetState(CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	public Task<Result<byte[], BackupError>> EnsureCreated(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(Result.Ok<byte[], BackupError>(Current));
	}

	public Task<Result<byte[], BackupError>> Resolve(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(Result.Ok<byte[], BackupError>(Current));
	}

	public Task<Result<string, BackupError>> Export(CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	public Task<Result<BackupError>> Acknowledge(CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	public Task<Result<string, BackupError>> Regenerate(CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	public Task RememberBeforeRestore(CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	public Task<Result<BackupError>> Keep(CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	public bool TryParseExportedKey(string? text, out byte[] key)
	{
		try
		{
			key = Convert.FromHexString(text ?? string.Empty);

			return key.Length == 32;
		}
		catch (FormatException)
		{
			key = [];

			return false;
		}
	}
}

internal sealed class PlannedSnapshotSource : IBackupSnapshotSource
{
	private readonly IBackupSnapshotSource _inner;

	public PlannedSnapshotSource(IBackupSnapshotSource inner)
	{
		_inner = inner;
	}

	public Func<BackupSnapshotPlan, BackupSnapshotPlan>? Replan { get; set; }

	public Action<string>? DatabaseStaged { get; set; }

	public BackupSnapshotPlan Plan()
	{
		var plan = _inner.Plan();

		return Replan?.Invoke(plan) ?? plan;
	}

	public Task<string> CopyDatabase(string destinationPath, CancellationToken cancellationToken = default)
	{
		return _inner.CopyDatabase(destinationPath, cancellationToken);
	}

	public string ReadSchemaVersion(string databasePath)
	{
		var version = _inner.ReadSchemaVersion(databasePath);
		DatabaseStaged?.Invoke(databasePath);

		return version;
	}
}

internal sealed class RecordingProgress : IBackupProgressReporter
{
	private readonly ConcurrentQueue<BackupOperationStatus> _reports = new();

	public IReadOnlyList<BackupOperationStatus> Reports => [.. _reports];

	public BackupOperationStatus Current { get; private set; } = BackupOperationStatus.Idle(DateTimeOffset.UtcNow);

	public void Report(BackupOperationStatus status)
	{
		Current = status;
		_reports.Enqueue(status);
	}
}

internal sealed class FaultingProvider : IBackupStorageProvider
{
	private readonly IBackupStorageProvider _inner;

	public FaultingProvider(IBackupStorageProvider inner)
	{
		_inner = inner;
	}

	public Func<string, bool>? FailWrite { get; set; }

	public Func<string, bool>? FailDelete { get; set; }

	public Func<string, bool>? FailList { get; set; }

	public List<string> Written { get; } = [];

	public string ProviderId => _inner.ProviderId;

	public string DisplayName => _inner.DisplayName;

	public BackupStorageCapabilities Capabilities => _inner.Capabilities;

	public ValueTask<BackupStorageAvailability> GetAvailability(CancellationToken cancellationToken = default)
	{
		return _inner.GetAvailability(cancellationToken);
	}

	public IAsyncEnumerable<BackupStorageObject> List(string prefix, CancellationToken cancellationToken = default)
	{
		return FailList?.Invoke(prefix) == true
			? throw new IOException("The disk is gone.")
			: _inner.List(prefix, cancellationToken);
	}

	public IAsyncEnumerable<string> ListPrefixes(string prefix, CancellationToken cancellationToken = default)
	{
		return _inner.ListPrefixes(prefix, cancellationToken);
	}

	public Task<Result<Stream, BackupError>> OpenRead(string storageId, CancellationToken cancellationToken = default)
	{
		return _inner.OpenRead(storageId, cancellationToken);
	}

	public Task<Result<BackupStorageObject, BackupError>> Write(
		BackupStorageWriteRequest request,
		CancellationToken cancellationToken = default)
	{
		if (FailWrite?.Invoke(request.StorageId) == true)
		{
			return Task.FromResult(Result.Fail<BackupStorageObject, BackupError>(BackupError.StorageFailure,
				"The disk is gone."));
		}

		Written.Add(request.StorageId);

		return _inner.Write(request, cancellationToken);
	}

	public Task<Result<BackupError>> Delete(string storageId, CancellationToken cancellationToken = default)
	{
		return FailDelete?.Invoke(storageId) == true
			? Task.FromResult(Result.Fail(BackupError.StorageFailure, "The disk is gone."))
			: _inner.Delete(storageId, cancellationToken);
	}
}
