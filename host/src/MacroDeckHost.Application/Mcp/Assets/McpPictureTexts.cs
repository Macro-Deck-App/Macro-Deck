using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Application.Mcp.Assets;

public static class McpPictureTexts
{
	private const int Mebibyte = 1024 * 1024;

	public static string Describe(McpImageRejection? rejection)
	{
		return rejection switch
		{
			McpImageRejection.TooLarge =>
				$"The picture is larger than {McpImageStore.MaxImageBytes / Mebibyte} MiB.",
			McpImageRejection.TooManyPixels => "The picture has too many pixels.",
			McpImageRejection.TooSlow => "Drawing the picture takes too long. Use a simpler one.",
			McpImageRejection.StoreFull => "Too many pictures are waiting to be used. Use them in apply_changes, "
				+ "or wait until they expire after an hour.",
			McpImageRejection.NotStored => "The picture could not be stored.",
			_ => "This is not a picture Macro Deck can read. Use SVG, PNG, JPEG, WebP or GIF."
		};
	}

	public static string Describe(McpPictureProblem problem)
	{
		return Describe(problem switch
		{
			McpPictureProblem.TooManyPixels => McpImageRejection.TooManyPixels,
			McpPictureProblem.TooSlow => McpImageRejection.TooSlow,
			_ => McpImageRejection.Unreadable
		});
	}

	public static string DescribeForTheme(ThemeAssetRejection? rejection)
	{
		return rejection == ThemeAssetRejection.TooLarge
			? $"A theme picture can be at most {ThemePackageLimits.MaxAssetBytes / Mebibyte} MiB."
			: "This is not a picture a theme can use.";
	}
}
