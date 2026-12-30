using MacroDeckHost.Application.Rendering;

namespace MacroDeckHost.Application.Themes;

public static class ThemeFonts
{
	public static string Installed(IFontCatalog? fonts, ResolvedTheme theme)
	{
		return theme.Typography.FontFamilies
				.Select(family => fonts?.FindAppFontFamily(family))
				.FirstOrDefault(family => family is not null)
			?? string.Empty;
	}
}
