using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Persistence;
using MacroDeckHost.Application.Store.Installation;
using MacroDeckHost.Application.Store.Model;
using MacroDeckHost.Infrastructure.Persistence;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Store;

public sealed class JsonStoreInstallationStore : IStoreInstallationStore
{
	private const string FileName = "installations.json";

	private readonly Lock _gate = new();
	private readonly string _path;
	private readonly string _themesPath;
	private readonly ILogger _logger;
	private readonly DurableJsonFile _files;

	public JsonStoreInstallationStore(
		IMacroDeckPaths paths,
		ILogger logger,
		IPersistenceRecoveryReporter? recoveryReporter = null)
	{
		_path = Path.Combine(paths.StoreDirectory, FileName);
		// An older host cannot read a record of a kind it does not know and would lose the whole file.
		_themesPath = Path.Combine(paths.ThemesDirectory, "store", FileName);
		_logger = logger;
		_files = new DurableJsonFile("store installations",
			PersistenceJsonOptions.Default,
			logger,
			PersistenceBackup.KeepLastKnownGood,
			recoveryReporter);
	}

	public IReadOnlyList<StoreInstallationRecord> LoadAll()
	{
		lock (_gate)
		{
			return [.. Read(_path), .. Read(_themesPath)];
		}
	}

	public StoreInstallationRecord? Find(StoreExtensionKind kind, string packageId)
	{
		lock (_gate)
		{
			return Read(PathOf(kind)).FirstOrDefault(record => Same(record, kind, packageId));
		}
	}

	public void Save(StoreInstallationRecord record)
	{
		ArgumentNullException.ThrowIfNull(record);

		lock (_gate)
		{
			var path = PathOf(record.Kind);
			if (ReadForWrite(path) is not { } records)
			{
				return;
			}

			var previous = records.FirstOrDefault(existing => Same(existing, record.Kind, record.PackageId));
			records.RemoveAll(existing => Same(existing, record.Kind, record.PackageId));
			// An update keeps the first install time, so it cannot restart the rating prompt wait.
			records.Add(previous is not null
				&& string.Equals(previous.Origin, record.Origin, StringComparison.OrdinalIgnoreCase)
					? record with { InstalledAt = previous.InstalledAt }
					: record);
			_files.Write(path, records);
		}
	}

	public void Delete(StoreExtensionKind kind, string packageId)
	{
		lock (_gate)
		{
			var path = PathOf(kind);
			if (ReadForWrite(path) is { } records && records.RemoveAll(record => Same(record, kind, packageId)) > 0)
			{
				_files.Write(path, records);
			}
		}
	}

	private string PathOf(StoreExtensionKind kind)
	{
		return kind == StoreExtensionKind.Theme ? _themesPath : _path;
	}

	private List<StoreInstallationRecord> Read(string path)
	{
		return _files.Read<List<StoreInstallationRecord>>(path) ?? [];
	}

	private List<StoreInstallationRecord>? ReadForWrite(string path)
	{
		if (_files.Read<List<StoreInstallationRecord>>(path) is { } records)
		{
			return records;
		}

		if (!File.Exists(path) && !File.Exists(path + DurableJsonFile.BackupSuffix))
		{
			return [];
		}

		_logger.Warning("The store installation file {Path} could not be read; it is not saved until it is repaired",
			path);
		return null;
	}

	private static bool Same(StoreInstallationRecord record, StoreExtensionKind kind, string packageId)
	{
		return record.Kind == kind && string.Equals(record.PackageId, packageId, StringComparison.OrdinalIgnoreCase);
	}
}
