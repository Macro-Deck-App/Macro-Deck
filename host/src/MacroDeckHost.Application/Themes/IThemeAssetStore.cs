namespace MacroDeckHost.Application.Themes;

public interface IThemeAssetStore
{
	string? Add(ReadOnlyMemory<byte> content, ThemeAssetKind kind);

	long? Size(string name);

	byte[]? Read(string name);

	Stream? OpenRead(string name);

	void RemoveUnused(IReadOnlySet<string> used, DateTime unusedSinceUtc);
}
