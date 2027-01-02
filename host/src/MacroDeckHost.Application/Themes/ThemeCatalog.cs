using MacroDeckHost.Application.Logging;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Store.Model;
using Serilog;

namespace MacroDeckHost.Application.Themes;

public sealed class ThemeCatalog : IThemeCatalog
{
	private const string FileExtension = ".json";
	private const string StoreIdPrefix = "store.";

	private static readonly TimeSpan _unusedAssetAge = TimeSpan.FromDays(7);

	private readonly string _directory;
	private readonly string _storeDirectory;
	private readonly IThemeAssetStore _assets;
	private readonly ILogger _logger;
	private readonly Lock _gate = new();
	private Dictionary<string, CustomTheme>? _custom;
	private bool _loadedCompletely;

	public ThemeCatalog(IMacroDeckPaths paths, IThemeAssetStore assets, ILogger logger)
	{
		_directory = paths.ThemesDirectory;
		_storeDirectory = Path.Combine(paths.ThemesDirectory, "store", "packages");
		_assets = assets;
		_logger = logger.ForContext<ThemeCatalog>();
	}

	public IReadOnlyList<ThemeListEntry> List()
	{
		lock (_gate)
		{
			return BuiltInThemes.Ids
				.Select(id => new ThemeListEntry(BuiltInThemes.Resolve(id), true, null))
				.Concat(Custom()
					.Values
					.OrderBy(entry => entry.Theme.Name, StringComparer.OrdinalIgnoreCase)
					.ThenBy(entry => entry.Theme.Id, StringComparer.Ordinal)
					.Select(entry => new ThemeListEntry(entry.Theme,
						false,
						entry.Document.Preview,
						entry.StorePackageId)))
				.ToList();
		}
	}

	public bool Contains(string? id)
	{
		lock (_gate)
		{
			return id is not null && (BuiltInThemes.IsBuiltIn(id) || Custom().ContainsKey(id));
		}
	}

	public ResolvedTheme Resolve(string? id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return BuiltInThemes.Default;
		}

		if (BuiltInThemes.IsBuiltIn(id))
		{
			return BuiltInThemes.Resolve(id);
		}

		lock (_gate)
		{
			return Custom().TryGetValue(id, out var entry) ? entry.Theme : BuiltInThemes.Default;
		}
	}

	public ThemeSource? Source(string id)
	{
		if (BuiltInThemes.IsBuiltIn(id))
		{
			return new ThemeSource(BuiltInThemes.Document(id), [], true);
		}

		lock (_gate)
		{
			return Custom().TryGetValue(id, out var entry)
				? new ThemeSource(entry.Document, entry.IgnoredPaths, false, entry.StorePackageId)
				: null;
		}
	}

	public ThemeReadResult Read(ReadOnlyMemory<byte> content)
	{
		return WithoutMissingAssets(ThemeDocumentReader.Read(content));
	}

	public ThemeExport? Export(string id)
	{
		ThemeDocument document;
		lock (_gate)
		{
			if (!Custom().TryGetValue(id, out var entry) || entry.StorePackageId is not null)
			{
				return null;
			}

			document = entry.Document;
		}

		return new ThemeExport(id + ThemePackage.FileExtension,
			ThemePackage.Write(document,
				name => _assets.Read(name) ?? throw new FileNotFoundException("A theme asset is missing.", name)));
	}

	public void RemoveUnusedAssets(IReadOnlySet<string> heldElsewhere)
	{
		lock (_gate)
		{
			var used = Custom()
				.Values
				.SelectMany(entry => ThemeAssets.Uses(entry.Document))
				.Select(use => use.File)
				.Concat(heldElsewhere)
				.ToHashSet(StringComparer.Ordinal);
			if (_loadedCompletely)
			{
				_assets.RemoveUnused(used, DateTime.UtcNow - _unusedAssetAge);
			}
		}
	}

	public ThemeImportResult Import(ReadOnlyMemory<byte> content)
	{
		if (ThemePackage.IsPackage(content.Span))
		{
			return ImportPackage(content);
		}

		var read = ReadCustom(content);
		return Store(read, content, read.IgnoredPaths);
	}

	public ThemeImportResult Save(string id, ReadOnlyMemory<byte> content)
	{
		var read = ReadCustom(content);
		if (read.Document is { } document && document.Id != id)
		{
			read = ThemeReadResult.Rejected(ThemeRejection.InvalidId);
		}

		return Store(read, read.Document is null ? content : ThemeDocumentWriter.Write(read.Document), []);
	}

	public bool Delete(string id)
	{
		lock (_gate)
		{
			if (!Custom().TryGetValue(id, out var entry) || entry.StorePackageId is not null)
			{
				return false;
			}

			File.Delete(entry.Path);
			Custom().Remove(id);
			return true;
		}
	}

	public ThemeImportResult InstallFromStore(string packageId, string version, ReadOnlyMemory<byte> content)
	{
		if (StoreId(packageId) is not { } id)
		{
			return Failed(ThemeRejection.InvalidId);
		}

		var read = ReadPackage(content);
		if (read.Document is not { } document)
		{
			return Failed(read.Rejection);
		}

		// The file keeps the author's id, which the reader accepts; its name decides the id in use.
		var stored = document with { Version = version };
		return Store(read with { Document = stored with { Id = id } },
			ThemeDocumentWriter.Write(stored),
			[],
			id[StoreIdPrefix.Length..]);
	}

	public bool RemoveFromStore(string packageId)
	{
		if (StoreId(packageId) is not { } id)
		{
			return false;
		}

		lock (_gate)
		{
			var path = Path.Combine(_storeDirectory, id + FileExtension);
			var existed = File.Exists(path);
			if (existed)
			{
				File.Delete(path);
			}

			Custom().Remove(id);
			return existed;
		}
	}

	public bool HasStoreFile(string packageId)
	{
		return StoreId(packageId) is { } id && File.Exists(Path.Combine(_storeDirectory, id + FileExtension));
	}

	private static string? StoreId(string packageId)
	{
		var id = packageId.ToLowerInvariant();
		return StorePackageIds.IsValid(id) ? StoreIdPrefix + id : null;
	}

	private ThemeImportResult ImportPackage(ReadOnlyMemory<byte> content)
	{
		var read = ReadPackage(content);
		return read.Document is { } document
			? Store(read, ThemeDocumentWriter.Write(document), [])
			: Failed(read.Rejection);
	}

	private ThemeReadResult ReadPackage(ReadOnlyMemory<byte> content)
	{
		var package = ThemePackage.Read(content.ToArray());
		if (package.Content is not { Document: var document, Files: var files })
		{
			return ThemeReadResult.Rejected(package.Rejection ?? ThemeRejection.InvalidPackage);
		}

		if (BuiltInThemes.IsBuiltIn(document.Id))
		{
			return ThemeReadResult.Rejected(ThemeRejection.ReservedId);
		}

		if (ThemeAssets.Uses(document).Sum(use => (long)(files.GetValueOrDefault(use.File)?.Length ?? 0))
			> ThemePackageLimits.MaxThemeAssetBytes)
		{
			return ThemeReadResult.Rejected(ThemeRejection.AssetsTooLarge);
		}

		return Resolved(document,
			package.IgnoredPaths,
			use => files.TryGetValue(use.File, out var file) ? _assets.Add(file, use.Kind) : null);
	}

	private ThemeImportResult Store(
		ThemeReadResult read,
		ReadOnlyMemory<byte> content,
		IReadOnlyList<string> storedIgnoredPaths,
		string? storePackageId = null)
	{
		if (read.Document is not { } document)
		{
			return Failed(read.Rejection);
		}

		if (ThemeAssets.Uses(document).Sum(use => _assets.Size(use.File) ?? 0) > ThemePackageLimits.MaxThemeAssetBytes)
		{
			return Failed(ThemeRejection.AssetsTooLarge);
		}

		var theme = BuiltInThemes.Resolve(document);
		lock (_gate)
		{
			var replaced = Custom().TryGetValue(document.Id, out var existing);
			var directory = storePackageId is null ? _directory : _storeDirectory;
			var path = existing?.Path ?? Path.Combine(directory, document.Id + FileExtension);
			Directory.CreateDirectory(directory);
			var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
			try
			{
				File.WriteAllBytes(temporary, content.Span);
				File.Move(temporary, path, true);
			}
			finally
			{
				File.Delete(temporary);
			}

			Custom()[document.Id] = new CustomTheme(document, theme, storedIgnoredPaths, path, storePackageId);
			return new ThemeImportResult(theme, null, read.IgnoredPaths, replaced);
		}
	}

	private static ThemeImportResult Failed(ThemeRejection? rejection)
	{
		return new ThemeImportResult(null, rejection, [], false);
	}

	private ThemeReadResult WithoutMissingAssets(ThemeReadResult read)
	{
		return read.Document is { } document
			? Resolved(document, read.IgnoredPaths, use => _assets.Size(use.File) is null ? null : use.File)
			: read;
	}

	private static ThemeReadResult Resolved(
		ThemeDocument document,
		IReadOnlyList<string> ignoredPaths,
		Func<ThemeAssetUse, string?> asset)
	{
		var missing = new List<string>();
		var resolved = ThemeAssets.Replace(document,
			use =>
			{
				var name = asset(use);
				if (name is null)
				{
					missing.Add(use.ValuePath);
				}

				return name;
			});
		return new ThemeReadResult(resolved,
			null,
			ignoredPaths.Concat(missing).Take(ThemeDocumentReader.MaxReportedPaths).ToList());
	}

	private ThemeReadResult ReadCustom(ReadOnlyMemory<byte> content)
	{
		var result = Read(content);
		return BuiltInThemes.IsBuiltIn(result.Document?.Id)
			? ThemeReadResult.Rejected(ThemeRejection.ReservedId)
			: result;
	}

	private Dictionary<string, CustomTheme> Custom()
	{
		return _custom ??= Load();
	}

	private Dictionary<string, CustomTheme> Load()
	{
		var themes = new Dictionary<string, CustomTheme>(StringComparer.Ordinal);
		var files = Files(_directory);
		var storeFiles = Files(_storeDirectory);
		foreach (var (path, fromStore) in (files ?? []).Select(path => (path, false))
			.Concat((storeFiles ?? []).Select(path => (path, true))))
		{
			try
			{
				if (new FileInfo(path).Length > ThemeDocumentReader.MaxBytes)
				{
					_logger.Warning("Theme file {File} is skipped: {Reason}", path, ThemeRejection.TooLarge);
					continue;
				}

				var result = ReadCustom(File.ReadAllBytes(path));
				if (result.Document is not { } document)
				{
					_logger.Warning("Theme file {File} is skipped: {Reason}", path, result.Rejection);
					continue;
				}

				string? storePackageId = null;
				if (fromStore)
				{
					var id = Path.GetFileNameWithoutExtension(path);
					storePackageId = id.StartsWith(StoreIdPrefix, StringComparison.Ordinal)
						? id[StoreIdPrefix.Length..]
						: null;
					if (!StorePackageIds.IsValid(storePackageId))
					{
						_logger.Warning("Theme file {File} is skipped: {Reason}", path, ThemeRejection.InvalidId);
						continue;
					}

					document = document with { Id = id };
				}

				if (result.IgnoredPaths.Count > 0)
				{
					_logger.Warning("Theme file {File} has values that are ignored: {Paths}",
						path,
						result.IgnoredPaths.Select(LogText.Neutralize).ToList());
				}

				if (!themes.TryAdd(document.Id,
					new CustomTheme(document,
						BuiltInThemes.Resolve(document),
						result.IgnoredPaths,
						path,
						storePackageId)))
				{
					_logger.Warning("Theme file {File} is skipped: the id {Id} is already used", path, document.Id);
				}
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				_logger.Warning(exception, "Theme file {File} cannot be read", path);
			}
		}

		_loadedCompletely = files is not null
			&& storeFiles is not null
			&& themes.Count == files.Length + storeFiles.Length;
		return themes;
	}

	private string[]? Files(string directory)
	{
		try
		{
			return Directory.Exists(directory)
				? Directory.GetFiles(directory, "*" + FileExtension).Order(StringComparer.Ordinal).ToArray()
				: [];
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "The themes folder {Directory} cannot be read", directory);
			return null;
		}
	}

	private sealed record CustomTheme(
		ThemeDocument Document,
		ResolvedTheme Theme,
		IReadOnlyList<string> IgnoredPaths,
		string Path,
		string? StorePackageId);
}
