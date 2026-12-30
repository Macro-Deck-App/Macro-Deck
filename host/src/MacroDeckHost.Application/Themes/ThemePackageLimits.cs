namespace MacroDeckHost.Application.Themes;

public static class ThemePackageLimits
{
	public const int MaxArchiveBytes = 32 * 1024 * 1024;
	public const int MaxEntries = 512;
	public const int MaxAssetBytes = 8 * 1024 * 1024;
	public const int MaxManifestBytes = 256 * 1024;
	public const long MaxUnpackedBytes = 64 * 1024 * 1024;

	// Leaves room for the manifest and the archive itself, so every export can be imported again.
	public const int MaxThemeAssetBytes = 30 * 1024 * 1024;

	public const int MaxImageEdge = 4096;
	public const int MaxIconEdge = 512;
}
