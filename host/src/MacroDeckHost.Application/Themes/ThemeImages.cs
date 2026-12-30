using System.Text.RegularExpressions;

namespace MacroDeckHost.Application.Themes;

public sealed record ThemeImage(string File, string Fit, double Opacity);

public static partial class ThemeImages
{
	public const string DefaultFit = "cover";

	private const int MaxPathLength = 200;

	public static IReadOnlyList<string> Slots { get; } = ["navigation", "deck"];

	public static IReadOnlyList<string> Fits { get; } = [DefaultFit, "contain", "tile"];

	public static bool IsAssetPath(string path)
	{
		return path.Length <= MaxPathLength
			&& AssetPathRegex().IsMatch(path)
			&& path.Split('/').All(segment => segment is not ("." or ".."));
	}

	[GeneratedRegex(@"^[A-Za-z0-9._-]+(/[A-Za-z0-9._-]+)*\z")]
	private static partial Regex AssetPathRegex();
}
