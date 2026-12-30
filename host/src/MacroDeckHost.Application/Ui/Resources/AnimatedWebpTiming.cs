using System.Buffers.Binary;

namespace MacroDeckHost.Application.Ui.Resources;

internal static class AnimatedWebpTiming
{
	private const int FileHeaderLength = 12;
	private const int ChunkHeaderLength = 8;
	private const int DurationOffset = 12;
	private const int FrameHeaderLength = 16;
	private const int LongestClampedDurationMs = 10;
	private const byte ClampedFrameShownForMs = 100;

	// Android before 14 plays frames of 10 ms or less at the display's rate, every browser for 100 ms.
	public static void StretchShortFrames(Span<byte> webp)
	{
		if (webp.Length < FileHeaderLength || !webp.StartsWith("RIFF"u8) || !webp[8..].StartsWith("WEBP"u8))
		{
			return;
		}

		var rest = webp[FileHeaderLength..];
		while (rest.Length >= ChunkHeaderLength)
		{
			var length = BinaryPrimitives.ReadUInt32LittleEndian(rest[4..]);
			var payload = rest[ChunkHeaderLength..];
			if (length > payload.Length)
			{
				return;
			}

			if (rest.StartsWith("ANMF"u8) && length >= FrameHeaderLength)
			{
				StretchShortFrame(payload.Slice(DurationOffset, 3));
			}

			var padded = (int)Math.Min(length + (length & 1), payload.Length);
			rest = payload[padded..];
		}
	}

	private static void StretchShortFrame(Span<byte> duration)
	{
		if ((duration[0] | duration[1] << 8 | duration[2] << 16) <= LongestClampedDurationMs)
		{
			duration[0] = ClampedFrameShownForMs;
		}
	}
}
