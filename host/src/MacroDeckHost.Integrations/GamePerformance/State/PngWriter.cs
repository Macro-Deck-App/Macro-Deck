using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace MacroDeckHost.Integrations.GamePerformance.State;

internal static class PngWriter
{
	private static readonly byte[] _signature = [137, 80, 78, 71, 13, 10, 26, 10];
	private static readonly uint[] _crcTable = CreateCrcTable();

	public static byte[] FromBgra(ReadOnlySpan<byte> pixels, int width, int height)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
		if (pixels.Length != width * height * 4)
		{
			throw new ArgumentException("The pixel buffer does not match the size.", nameof(pixels));
		}

		using var output = new MemoryStream();
		output.Write(_signature);

		var header = new byte[13];
		BinaryPrimitives.WriteInt32BigEndian(header, width);
		BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
		header[8] = 8;
		header[9] = 6;
		WriteChunk(output, "IHDR", header);

		using (var compressed = new MemoryStream())
		{
			using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, true))
			{
				var row = new byte[width * 4 + 1];
				for (var y = 0; y < height; y++)
				{
					row[0] = 0;
					var source = pixels.Slice(y * width * 4, width * 4);
					for (var x = 0; x < width; x++)
					{
						row[1 + x * 4] = source[x * 4 + 2];
						row[2 + x * 4] = source[x * 4 + 1];
						row[3 + x * 4] = source[x * 4];
						row[4 + x * 4] = source[x * 4 + 3];
					}

					zlib.Write(row);
				}
			}

			WriteChunk(output, "IDAT", compressed.ToArray());
		}

		WriteChunk(output, "IEND", []);
		return output.ToArray();
	}

	private static void WriteChunk(Stream output, string type, byte[] data)
	{
		Span<byte> length = stackalloc byte[4];
		BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
		output.Write(length);

		var typeBytes = Encoding.ASCII.GetBytes(type);
		output.Write(typeBytes);
		output.Write(data);

		var crc = Crc(Crc(uint.MaxValue, typeBytes), data) ^ uint.MaxValue;
		Span<byte> checksum = stackalloc byte[4];
		BinaryPrimitives.WriteUInt32BigEndian(checksum, crc);
		output.Write(checksum);
	}

	private static uint Crc(uint crc, byte[] data)
	{
		foreach (var value in data)
		{
			crc = _crcTable[(crc ^ value) & 0xFF] ^ crc >> 8;
		}

		return crc;
	}

	private static uint[] CreateCrcTable()
	{
		var table = new uint[256];
		for (var index = 0u; index < table.Length; index++)
		{
			var value = index;
			for (var bit = 0; bit < 8; bit++)
			{
				value = (value & 1) != 0 ? 0xEDB88320 ^ value >> 1 : value >> 1;
			}

			table[index] = value;
		}

		return table;
	}
}
