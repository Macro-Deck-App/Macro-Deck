using System.Text.Json.Nodes;

namespace MacroDeck.Signing.Packages;

/// <summary>
/// The canonical byte sequence an icon pack (<c>.macroDeckIconPack</c>, manifest entry <c>pack.json</c>)
/// signature covers. Computed directly from the manifest's <see cref="JsonNode"/>, since icon packs have
/// no typed manifest model in the SDK.
/// </summary>
public static class IconPackDigest
{
	private const string DocumentHeader = "macro-deck-iconpack/1";

	/// <summary>
	/// Builds the digest document. The layout is a public contract - changing it invalidates every icon
	/// pack signature ever issued:
	/// <code>
	/// macro-deck-iconpack/1\n
	/// &lt;id&gt;\n
	/// &lt;name&gt;\n
	/// &lt;author&gt;\n                                     (empty when absent)
	/// &lt;version&gt;\n                                    (empty when absent)
	/// f\t&lt;path&gt;\t&lt;sha256&gt;\t&lt;size&gt;\n   (one per declared file, sorted ordinally by path)
	/// </code>
	/// </summary>
	public static PackageDigestResult Compute(JsonObject manifest)
	{
		return AttributedPackageDigest.Compute(DocumentHeader, "icon pack", manifest);
	}
}
