namespace MacroDeckHost.Integrations.Voicemod.Protocol;

internal static class VoicemodImageFormat
{
	public static string? Sniff(ReadOnlySpan<byte> data)
	{
		if (data.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
		{
			return "image/png";
		}

		if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
		{
			return "image/jpeg";
		}

		if (data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8))
		{
			return "image/gif";
		}

		if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8))
		{
			return "image/webp";
		}

		return null;
	}
}
