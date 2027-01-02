using System.Text;
using System.Text.Json.Nodes;

namespace MacroDeck.Signing.Packages;

internal static class AttributedPackageDigest
{
	public static PackageDigestResult Compute(string documentHeader, string packageName, JsonObject manifest)
	{
		ArgumentNullException.ThrowIfNull(manifest);

		if (manifest["id"] is not JsonValue idValue || !idValue.TryGetValue<string>(out var id) || id.Length == 0)
		{
			return PackageDigestResult.Fail(SigningError.ManifestMalformed,
				$"The {packageName} manifest has no non-empty 'id'.");
		}

		if (manifest["name"] is not JsonValue nameValue
			|| !nameValue.TryGetValue<string>(out var name)
			|| name.Length == 0)
		{
			return PackageDigestResult.Fail(SigningError.ManifestMalformed,
				$"The {packageName} manifest has no non-empty 'name'.");
		}

		var author = manifest["author"] is JsonValue authorValue && authorValue.TryGetValue<string>(out var authorText)
			? authorText
			: string.Empty;

		var version = manifest["version"] is JsonValue versionValue
			&& versionValue.TryGetValue<string>(out var versionText)
				? versionText
				: string.Empty;

		if (!DeclaredPackageFiles.TryParse(manifest, out var files, out var filesError))
		{
			return PackageDigestResult.Fail(SigningError.ManifestMalformed, filesError!);
		}

		var builder = new StringBuilder();
		builder.Append(documentHeader).Append('\n');
		builder.Append(id).Append('\n');
		builder.Append(name).Append('\n');
		builder.Append(author).Append('\n');
		builder.Append(version).Append('\n');

		foreach (var file in files.OrderBy(entry => entry.Path, StringComparer.Ordinal))
		{
			builder.Append("f\t")
				.Append(file.Path)
				.Append('\t')
				.Append(file.Sha256)
				.Append('\t')
				.Append(file.Size)
				.Append('\n');
		}

		return PackageDigestResult.Ok(Encoding.UTF8.GetBytes(builder.ToString()));
	}
}
