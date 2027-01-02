namespace MacroDeckHost.Application.Themes;

public sealed record ThemeListEntry(ResolvedTheme Theme, bool BuiltIn, string? Preview, string? StorePackageId = null);

public sealed record ThemeImportResult(
	ResolvedTheme? Theme,
	ThemeRejection? Rejection,
	IReadOnlyList<string> IgnoredPaths,
	bool Replaced);

public sealed record ThemeSource(
	ThemeDocument Document,
	IReadOnlyList<string> IgnoredPaths,
	bool BuiltIn,
	string? StorePackageId = null);

public sealed record ThemeExport(string FileName, byte[] Content);

public interface IThemeCatalog
{
	IReadOnlyList<ThemeListEntry> List();

	bool Contains(string? id);

	ResolvedTheme Resolve(string? id);

	ThemeSource? Source(string id);

	ThemeReadResult Read(ReadOnlyMemory<byte> content);

	ThemeExport? Export(string id);

	ThemeImportResult Save(string id, ReadOnlyMemory<byte> content);

	ThemeImportResult Import(ReadOnlyMemory<byte> content);

	bool Delete(string id);

	ThemeImportResult InstallFromStore(string packageId, string version, ReadOnlyMemory<byte> content);

	bool RemoveFromStore(string packageId);

	bool HasStoreFile(string packageId);

	void RemoveUnusedAssets(IReadOnlySet<string> heldElsewhere);
}
