using System.Text.Json;
using MacroDeck.Localization;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Plugins.Capabilities;
using MacroDeckHost.Infrastructure.Persistence;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Plugins;

public sealed class PluginLocalizationCatalogStore : IPluginLocalizationCatalogStore, IDisposable
{
	private readonly object _fileLock = new();
	private readonly string _filePath;
	private readonly ILogger _logger;
	private readonly DurableJsonFile _files;
	private readonly Dictionary<string, PersistedCatalog> _byPluginId;

	private bool _disposed;
	private bool _unreadable;

	public PluginLocalizationCatalogStore(IMacroDeckPaths paths, ILogger logger)
	{
		_filePath = Path.Combine(paths.ConfigDirectory, "plugin-localization-catalogs.json");
		_logger = logger;
		_files = new DurableJsonFile("plugin localization catalog file", PersistenceJsonOptions.Default, logger);

		var loaded = _files.Read<Dictionary<string, PersistedCatalog>>(_filePath);
		_unreadable = loaded is null && File.Exists(_filePath);
		_byPluginId = new Dictionary<string, PersistedCatalog>(loaded ?? [], StringComparer.Ordinal);
	}

	public LocalizationCatalog? Find(string pluginId)
	{
		PersistedCatalog? persisted;
		lock (_fileLock)
		{
			_byPluginId.TryGetValue(pluginId, out persisted);
		}

		if (persisted?.DefaultCulture is not { Length: > 0 } defaultCulture || persisted.Cultures is null)
		{
			return null;
		}

		try
		{
			return new LocalizationCatalog(LocalizationScope.ForPlugin(pluginId),
				defaultCulture,
				persisted.Cultures.ToDictionary(culture => culture.Key,
					culture => (IReadOnlyDictionary<string, string>)culture.Value,
					StringComparer.OrdinalIgnoreCase));
		}
		catch (ArgumentException ex)
		{
			_logger.Warning(ex, "Ignoring the stored localization catalog of plugin '{PluginId}'", pluginId);
			return null;
		}
	}

	public void Save(
		string pluginId,
		string defaultCulture,
		IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> templatesByCulture)
	{
		var persisted = new PersistedCatalog
		{
			DefaultCulture = defaultCulture,
			Cultures = templatesByCulture.ToDictionary(culture => culture.Key,
				culture => new Dictionary<string, string>(culture.Value, StringComparer.Ordinal),
				StringComparer.OrdinalIgnoreCase)
		};

		lock (_fileLock)
		{
			_byPluginId[pluginId] = persisted;
			WriteToDisk();
		}
	}

	public void Remove(string pluginId)
	{
		lock (_fileLock)
		{
			if (_byPluginId.Remove(pluginId))
			{
				WriteToDisk();
			}
		}
	}

	// A plugin's registration can still finish after the host stopped; once disposed, the store must not
	// recreate files in a data directory that may already be being removed.
	public void Dispose()
	{
		lock (_fileLock)
		{
			_disposed = true;
		}
	}

	private void WriteToDisk()
	{
		if (_disposed)
		{
			return;
		}

		if (_unreadable)
		{
			_logger.Warning("The plugin localization catalog file {Path} could not be read; catalogs are not saved "
				+ "until it is repaired",
				_filePath);
			return;
		}

		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
			_files.Write(_filePath, _byPluginId);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
		{
			_logger.Error(ex, "Failed to write plugin localization catalogs to {Path}", _filePath);
		}
	}

	private sealed class PersistedCatalog
	{
		public string? DefaultCulture { get; init; }

		public Dictionary<string, Dictionary<string, string>>? Cultures { get; init; }
	}
}
