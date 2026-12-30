using SkiaSharp;
using Svg.Skia;

namespace MacroDeckHost.Infrastructure.Icons;

internal static class SvgRasterizer
{
	public static bool LooksLikeSvg(string fileName, byte[] bytes)
	{
		if (Path.GetExtension(fileName).Equals(".svg", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}

		var prefix = System.Text.Encoding.UTF8
			.GetString(bytes, 0, Math.Min(bytes.Length, 256))
			.TrimStart('﻿', ' ', '\t', '\r', '\n');
		return prefix.StartsWith("<svg", StringComparison.OrdinalIgnoreCase)
			|| prefix.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase);
	}

	public static byte[]? TryRasterize(byte[] bytes, int edge)
	{
		using var svg = new SKSvg();
		using var stream = new MemoryStream(bytes);
		SKPicture? picture;
		try
		{
			picture = svg.Load(stream);
		}
		catch (Exception)
		{
			return null;
		}

		if (picture is null)
		{
			return null;
		}

		var rect = picture.CullRect;
		if (rect.Width <= 0 || rect.Height <= 0)
		{
			return null;
		}

		var scale = (float)edge / Math.Max(rect.Width, rect.Height);
		var width = Math.Max(1, (int)MathF.Round(rect.Width * scale));
		var height = Math.Max(1, (int)MathF.Round(rect.Height * scale));

		var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
		using var surface = SKSurface.Create(info);
		if (surface is null)
		{
			return null;
		}

		var canvas = surface.Canvas;
		canvas.Clear(SKColors.Transparent);
		canvas.Scale(scale);
		canvas.Translate(-rect.Left, -rect.Top);
		canvas.DrawPicture(picture);
		canvas.Flush();

		using var snapshot = surface.Snapshot();
		using var data = snapshot.Encode(SKEncodedImageFormat.Png, 100);
		return data.ToArray();
	}
}
