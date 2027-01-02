using MacroDeckHost.Application.Services;

namespace MacroDeckHost.Application.Themes;

public enum ThemeAssetRejection
{
	TooLarge,
	InvalidImage
}

public sealed record ThemeAssetResult(string? File, ThemeAssetRejection? Rejection);

public interface IThemeManager
{
	Task<ThemeImportResult> Save(string id, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

	Task<ThemeImportResult> Import(ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

	Task<bool> Delete(string id, CancellationToken cancellationToken);

	Task<ThemeImportResult> InstallFromStore(
		string packageId,
		string version,
		ReadOnlyMemory<byte> content,
		CancellationToken cancellationToken);

	Task<bool> RemoveFromStore(string packageId, CancellationToken cancellationToken);

	Task<AppearanceSettings?> Use(string id, CancellationToken cancellationToken);

	Task<ThemeAssetResult> AddAsset(
		ReadOnlyMemory<byte> content,
		string fileName,
		ThemeAssetKind kind,
		CancellationToken cancellationToken);
}
