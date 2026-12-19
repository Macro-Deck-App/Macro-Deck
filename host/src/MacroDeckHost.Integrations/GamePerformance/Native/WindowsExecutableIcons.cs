using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using MacroDeckHost.Integrations.GamePerformance.State;

namespace MacroDeckHost.Integrations.GamePerformance.Native;

[SupportedOSPlatform("windows")]
internal sealed class WindowsExecutableIcons : IExecutableIcons
{
	private const int IconSize = 64;
	private const int SmallIconSize = 16;
	private const uint DibRgbColors = 0;
	private const int BiRgb = 0;
	private const int BitmapInfoHeaderSize = 40;

	public byte[]? ReadPng(string executablePath)
	{
		ArgumentNullException.ThrowIfNull(executablePath);

		try
		{
			return ReadCore(executablePath);
		}
		catch (Exception exception) when (exception is ExternalException or ArgumentException)
		{
			return null;
		}
	}

	private static byte[]? ReadCore(string executablePath)
	{
		if (SHDefExtractIcon(executablePath,
				0,
				0,
				out var large,
				out var small,
				IconSize | SmallIconSize << 16)
			!= 0
			|| large == nint.Zero)
		{
			return null;
		}

		try
		{
			if (!GetIconInfo(large, out var info))
			{
				return null;
			}

			try
			{
				return Encode(info);
			}
			finally
			{
				_ = DeleteObject(info.Color);
				_ = DeleteObject(info.Mask);
			}
		}
		finally
		{
			_ = DestroyIcon(large);
			if (small != nint.Zero)
			{
				_ = DestroyIcon(small);
			}
		}
	}

	private static byte[]? Encode(IconInfo info)
	{
		if (info.Color == nint.Zero || GetObject(info.Color, Marshal.SizeOf<Bitmap>(), out var bitmap) == 0)
		{
			return null;
		}

		var width = bitmap.Width;
		var height = Math.Abs(bitmap.Height);
		if (width <= 0 || height <= 0 || width > 256 || height > 256)
		{
			return null;
		}

		var pixels = Bits(info.Color, width, height);
		if (pixels is null)
		{
			return null;
		}

		// Icons without an alpha channel carry their transparency in the mask bitmap instead.
		if (!HasAlpha(pixels) && info.Mask != nint.Zero && Bits(info.Mask, width, height) is { } mask)
		{
			for (var index = 0; index < pixels.Length; index += 4)
			{
				pixels[index + 3] = mask[index] == 0 ? (byte)255 : (byte)0;
			}
		}

		return PngWriter.FromBgra(pixels, width, height);
	}

	private static byte[]? Bits(nint bitmap, int width, int height)
	{
		var header = new BitmapInfoHeader
		{
			Size = BitmapInfoHeaderSize,
			Width = width,
			Height = -height,
			Planes = 1,
			BitCount = 32,
			Compression = BiRgb
		};
		var pixels = new byte[width * height * 4];
		var screen = GetDC(nint.Zero);
		try
		{
			return GetDIBits(screen, bitmap, 0, (uint)height, pixels, ref header, DibRgbColors) == height
				? pixels
				: null;
		}
		finally
		{
			_ = ReleaseDC(nint.Zero, screen);
		}
	}

	private static bool HasAlpha(byte[] pixels)
	{
		for (var index = 3; index < pixels.Length; index += 4)
		{
			if (pixels[index] != 0)
			{
				return true;
			}
		}

		return false;
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHDefExtractIconW")]
	private static extern int SHDefExtractIcon(
		string iconFile,
		int iconIndex,
		uint flags,
		out nint largeIcon,
		out nint smallIcon,
		int iconSize);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool GetIconInfo(nint icon, out IconInfo info);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool DestroyIcon(nint icon);

	[DllImport("gdi32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool DeleteObject(nint handle);

	[DllImport("gdi32.dll", EntryPoint = "GetObjectW")]
	private static extern int GetObject(nint handle, int size, out Bitmap bitmap);

	[DllImport("gdi32.dll")]
	private static extern int GetDIBits(
		nint deviceContext,
		nint bitmap,
		uint startScan,
		uint scanLines,
		[Out] byte[] bits,
		ref BitmapInfoHeader info,
		uint usage);

	[DllImport("user32.dll")]
	private static extern nint GetDC(nint window);

	[DllImport("user32.dll")]
	private static extern int ReleaseDC(nint window, nint deviceContext);

	[StructLayout(LayoutKind.Sequential)]
	private struct IconInfo
	{
		[MarshalAs(UnmanagedType.Bool)]
		public bool IsIcon;

		public int HotspotX;
		public int HotspotY;
		public nint Mask;
		public nint Color;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct Bitmap
	{
		public int Type;
		public int Width;
		public int Height;
		public int WidthBytes;
		public ushort Planes;
		public ushort BitsPixel;
		public nint Bits;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct BitmapInfoHeader
	{
		public int Size;
		public int Width;
		public int Height;
		public ushort Planes;
		public ushort BitCount;
		public int Compression;
		public int SizeImage;
		public int XPelsPerMeter;
		public int YPelsPerMeter;
		public int ClrUsed;
		public int ClrImportant;
	}
}
