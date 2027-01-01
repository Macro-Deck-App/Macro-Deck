using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace MacroDeckHost.Application.Mcp.Assets;

// The same id the theme editor makes, so a theme cannot tell where it was made.
internal static partial class McpThemeId
{
	private const int MaxSlugLength = 50;
	private const string FallbackSlug = "theme";

	public static string Create(string name)
	{
		var plain = CombiningMarks().Replace(name.Normalize(NormalizationForm.FormKD).ToLowerInvariant(), string.Empty);
		var slug = Separators().Replace(plain, "-");
		slug = slug[..Math.Min(slug.Length, MaxSlugLength)].Trim('-');
		var random = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4));
		return $"{(slug.Length > 0 ? slug : FallbackSlug)}-{random}";
	}

	[GeneratedRegex("[\\u0300-\\u036f]")]
	private static partial Regex CombiningMarks();

	[GeneratedRegex("[^a-z0-9]+")]
	private static partial Regex Separators();
}
