using System.Text;

namespace MacroDeckHost.Application.Mcp.Assets;

public static class McpPictureFormat
{
	public const string Svg = ".svg";

	private const int SvgProbeLength = 4096;

	// The type comes from the content alone: whatever name or media type a client sends is not looked at.
	public static string? ExtensionOf(ReadOnlySpan<byte> content)
	{
		if (content.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
		{
			return ".png";
		}

		if (content.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
		{
			return ".jpg";
		}

		if (content.StartsWith("GIF87a"u8) || content.StartsWith("GIF89a"u8))
		{
			return ".gif";
		}

		if (content.Length >= 12 && content.StartsWith("RIFF"u8) && content[8..].StartsWith("WEBP"u8))
		{
			return ".webp";
		}

		return IsSvg(content) ? Svg : null;
	}

	private static bool IsSvg(ReadOnlySpan<byte> content)
	{
		var text = Encoding.UTF8.GetString(content[..Math.Min(content.Length, SvgProbeLength)])
			.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
		return text.StartsWith('<') && text.Contains("<svg", StringComparison.Ordinal);
	}
}
