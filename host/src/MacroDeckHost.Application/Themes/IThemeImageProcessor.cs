namespace MacroDeckHost.Application.Themes;

public interface IThemeImageProcessor
{
	string? ReadExtension(ReadOnlyMemory<byte> content, ThemeAssetKind kind);

	Task<ReadOnlyMemory<byte>?> Normalize(
		ReadOnlyMemory<byte> content,
		string fileName,
		ThemeAssetKind kind,
		CancellationToken cancellationToken);

	byte[]? Preview(ReadOnlyMemory<byte> content, string fileName, int edge);
}
