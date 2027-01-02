using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Tests.UnitTests.TestSupport;

internal sealed class TestThemes : IThemeCatalog
{
	public IReadOnlyList<ThemeListEntry> List()
	{
		return BuiltInThemes.Ids.Select(id => new ThemeListEntry(BuiltInThemes.Resolve(id), true, null)).ToList();
	}

	public bool Contains(string? id)
	{
		return BuiltInThemes.IsBuiltIn(id);
	}

	public ResolvedTheme Resolve(string? id)
	{
		return Contains(id) ? BuiltInThemes.Resolve(id!) : BuiltInThemes.Default;
	}

	public ThemeSource? Source(string id)
	{
		return Contains(id) ? new ThemeSource(BuiltInThemes.Document(id), [], true) : null;
	}

	public ThemeReadResult Read(ReadOnlyMemory<byte> content)
	{
		return ThemeDocumentReader.Read(content);
	}

	public ThemeExport? Export(string id)
	{
		throw new NotSupportedException();
	}

	public ThemeImportResult Save(string id, ReadOnlyMemory<byte> content)
	{
		throw new NotSupportedException();
	}

	public ThemeImportResult Import(ReadOnlyMemory<byte> content)
	{
		throw new NotSupportedException();
	}

	public bool Delete(string id)
	{
		throw new NotSupportedException();
	}

	public ThemeImportResult InstallFromStore(string packageId, string version, ReadOnlyMemory<byte> content)
	{
		throw new NotSupportedException();
	}

	public bool RemoveFromStore(string packageId)
	{
		throw new NotSupportedException();
	}

	public bool HasStoreFile(string packageId)
	{
		throw new NotSupportedException();
	}

	public void RemoveUnusedAssets(IReadOnlySet<string> heldElsewhere)
	{
		throw new NotSupportedException();
	}
}
