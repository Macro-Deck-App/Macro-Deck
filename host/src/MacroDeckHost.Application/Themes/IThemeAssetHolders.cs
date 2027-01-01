namespace MacroDeckHost.Application.Themes;

public interface IThemeAssetHolders
{
	// Null when it is not known what is still needed; then no unused picture may be deleted.
	IReadOnlySet<string>? HeldAssets();
}
