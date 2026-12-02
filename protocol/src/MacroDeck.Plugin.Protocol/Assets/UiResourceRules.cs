using System.Text.RegularExpressions;

namespace MacroDeck.Plugin.Protocol.Assets;

/// <summary>
/// What a plugin may register as a UI resource: the name grammar and the media types. The SDK checks a
/// registration against these before sending anything, and the host enforces the same rules.
/// </summary>
public static partial class UiResourceRules
{
	/// <summary>The longest name <see cref="IsValidName" /> accepts.</summary>
	public const int MaxNameLength = 64;

	/// <summary>
	/// The media types a UI resource is stored and served as: raster images, and plain text for the content of
	/// a code input. Text is served as UTF-8 and never as a document. A host that predates text refuses a text
	/// registration as an unsupported media type. A registration may also be <see cref="SvgMediaType" />, which
	/// the host turns into one of these; see <see cref="RegistrableMediaTypes" />.
	/// </summary>
	public static readonly IReadOnlyList<string> SupportedMediaTypes =
		Array.AsReadOnly(new[] { "image/png", "image/jpeg", "image/webp", "image/gif", "text/plain" });

	/// <summary>
	/// SVG, which a registration may carry but no resource is served as. The host sanitizes the document and
	/// draws it into a PNG, so the handle it answers is <c>image/png</c> with the PNG's hash and length. A
	/// document with scripts, foreign objects, event handlers, entities or a reference to anything outside
	/// itself is refused, and so is one too complex to draw; a document type declaration is ignored. A host
	/// that predates SVG refuses the registration as an unsupported media type.
	/// </summary>
	public const string SvgMediaType = "image/svg+xml";

	/// <summary>The media types a plugin may register a UI resource as: <see cref="SupportedMediaTypes" /> and
	/// <see cref="SvgMediaType" />.</summary>
	public static readonly IReadOnlyList<string> RegistrableMediaTypes =
		Array.AsReadOnly(SupportedMediaTypes.Append(SvgMediaType).ToArray());

	[GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9_-]{0,63}\z", RegexOptions.CultureInvariant)]
	private static partial Regex NamePattern();

	/// <summary>
	/// True when <paramref name="name" /> is an ASCII letter or digit followed by up to 63 more letters,
	/// digits, hyphens or underscores. Never throws, including on <c>null</c>.
	/// </summary>
	public static bool IsValidName(string? name)
	{
		return name is not null && NamePattern().IsMatch(name);
	}

	/// <summary>True when <paramref name="mediaType" /> is one of <see cref="SupportedMediaTypes" />,
	/// compared case-insensitively.</summary>
	public static bool IsSupportedMediaType(string? mediaType)
	{
		return mediaType is not null && SupportedMediaTypes.Contains(mediaType, StringComparer.OrdinalIgnoreCase);
	}

	/// <summary>True when <paramref name="mediaType" /> is one of <see cref="RegistrableMediaTypes" />,
	/// compared case-insensitively.</summary>
	public static bool IsRegistrableMediaType(string? mediaType)
	{
		return mediaType is not null && RegistrableMediaTypes.Contains(mediaType, StringComparer.OrdinalIgnoreCase);
	}
}
