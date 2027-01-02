using MacroDeck.Plugin.Packaging.IconPacks;

namespace MacroDeck.Signing.Packages;

internal static class PackageEntryLimit
{
	public const int MaxThemeEntries = 512;

	public static int? For(SignablePackageFormat format)
	{
		return format switch
		{
			SignablePackageFormat.IconPack => IconPackArchiveLimits.MaxEntries,
			SignablePackageFormat.Theme => MaxThemeEntries,
			_ => null
		};
	}
}
