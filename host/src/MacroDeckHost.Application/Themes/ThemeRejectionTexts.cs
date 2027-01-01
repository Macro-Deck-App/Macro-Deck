using MacroDeck.Localization;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Application.Themes;

public static class ThemeRejectionTexts
{
	private const int Mebibyte = 1024 * 1024;

	public static LocalizedText Describe(ThemeRejection? rejection)
	{
		return rejection switch
		{
			ThemeRejection.TooLarge => AppStrings.Errors.Themes.TooLarge(ThemeDocumentReader.MaxBytes / 1024),
			ThemeRejection.InvalidId => AppStrings.Errors.Themes.InvalidId(),
			ThemeRejection.ReservedId => AppStrings.Errors.Themes.ReservedId(),
			ThemeRejection.InvalidName => AppStrings.Errors.Themes.InvalidName(ThemeDocumentReader.MaxNameLength),
			ThemeRejection.InvalidSchemaVersion => AppStrings.Errors.Themes.InvalidSchemaVersion(),
			ThemeRejection.NewerSchemaVersion => AppStrings.Errors.Themes.NewerSchemaVersion(),
			ThemeRejection.InvalidPackage => AppStrings.Errors.Themes.InvalidPackage(),
			ThemeRejection.NewerPackageVersion => AppStrings.Errors.Themes.NewerSchemaVersion(),
			ThemeRejection.PackageTooLarge => AppStrings.Errors.Themes.PackageTooLarge(),
			ThemeRejection.AssetsTooLarge =>
				AppStrings.Errors.Themes.AssetsTooLarge(ThemePackageLimits.MaxThemeAssetBytes / Mebibyte),
			_ => AppStrings.Errors.Themes.NotATheme()
		};
	}

	public static LocalizedText Describe(ThemeAssetRejection? rejection)
	{
		return rejection == ThemeAssetRejection.TooLarge
			? AppStrings.Errors.Themes.ImageTooLarge(ThemePackageLimits.MaxAssetBytes / Mebibyte)
			: AppStrings.Errors.Themes.InvalidImage();
	}
}
