namespace MacroDeck.Sdk.Devices;

/// <summary>
/// The picture a provider gives one of its devices, shown next to the device in Macro Deck's device list.
/// Macro Deck accepts <c>image/png</c>, <c>image/webp</c> and <c>image/jpeg</c> up to
/// <see cref="MaxBytes" /> bytes. An icon outside that is ignored, and the device shows the icon of its
/// <see cref="DeviceDescriptor.Kind" /> instead; the rest of the descriptor is unaffected.
/// </summary>
public sealed record DeviceIcon
{
	/// <summary>The most bytes one icon may hold.</summary>
	public const int MaxBytes = 16 * 1024;

	public const string Png = "image/png";

	public const string Webp = "image/webp";

	public const string Jpeg = "image/jpeg";

	public required string ContentType { get; init; }

	public required byte[] Data { get; init; }

	/// <summary>Whether Macro Deck would accept this icon.</summary>
	public bool IsValid => Data.Length is > 0 and <= MaxBytes && IsSupportedContentType(ContentType);

	public static bool IsSupportedContentType(string? contentType)
	{
		return contentType is Png or Webp or Jpeg;
	}
}
