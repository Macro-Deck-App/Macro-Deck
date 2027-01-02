using System.Text.Json.Nodes;

namespace MacroDeck.Signing.Packages;

/// <summary>
/// The canonical byte sequence a theme (<c>.macroDeckTheme</c>, manifest entry <c>manifest.json</c>)
/// signature covers. Computed directly from the manifest's <see cref="JsonNode"/>, since themes have no
/// typed manifest model in the SDK.
/// </summary>
public static class ThemeDigest
{
	private const string DocumentHeader = "macro-deck-theme/1";

	/// <summary>
	/// Builds the digest document. The layout is a public contract - changing it invalidates every theme
	/// signature ever issued:
	/// <code>
	/// macro-deck-theme/1\n
	/// &lt;id&gt;\n
	/// &lt;name&gt;\n
	/// &lt;author&gt;\n                                     (empty when absent)
	/// &lt;version&gt;\n                                    (empty when absent)
	/// f\t&lt;path&gt;\t&lt;sha256&gt;\t&lt;size&gt;\n   (one per declared file, sorted ordinally by path)
	/// </code>
	/// </summary>
	public static PackageDigestResult Compute(JsonObject manifest)
	{
		return AttributedPackageDigest.Compute(DocumentHeader, "theme", manifest);
	}
}
