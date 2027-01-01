using MacroDeckHost.Application.Themes;
using MacroDeckHost.Infrastructure.Icons;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Memory;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace MacroDeckHost.Infrastructure.Themes;

public sealed class ImageSharpThemeImageProcessor : IThemeImageProcessor
{
	private const string PngExtension = ".png";
	private const string JpegExtension = ".jpg";
	private const int MaxSourcePixels = 50_000_000;
	private const int MaxVectorEdge = 2048;
	private const int JpegQuality = 90;

	private static readonly DecoderOptions _options = new()
	{
		Configuration = ImageSharpDecoding.Configuration,
		MaxFrames = 1
	};

	public string? ReadExtension(ReadOnlyMemory<byte> content, ThemeAssetKind kind)
	{
		try
		{
			var info = Image.Identify(_options, content.Span);
			var extension = info.Metadata.DecodedImageFormat switch
			{
				PngFormat => PngExtension,
				JpegFormat when kind == ThemeAssetKind.Image => JpegExtension,
				_ => null
			};
			if (extension is null || Math.Max(info.Width, info.Height) > MaxEdge(kind))
			{
				return null;
			}

			using var image = Image.Load(_options, content.Span);
			return extension;
		}
		catch (Exception exception) when (IsUnreadable(exception))
		{
			return null;
		}
	}

	public async Task<ReadOnlyMemory<byte>?> Normalize(
		ReadOnlyMemory<byte> content,
		string fileName,
		ThemeAssetKind kind,
		CancellationToken cancellationToken)
	{
		var bytes = content.ToArray();
		if (SvgRasterizer.LooksLikeSvg(fileName, bytes))
		{
			if (SvgRasterizer.TryRasterize(bytes, Math.Min(MaxEdge(kind), MaxVectorEdge)) is not { } rasterized)
			{
				return null;
			}

			bytes = rasterized;
		}

		try
		{
			var info = Image.Identify(_options, bytes);
			if ((long)info.Width * info.Height > MaxSourcePixels)
			{
				return null;
			}

			using var image = Image.Load<Rgba32>(_options, bytes);
			image.Mutate(context => context.AutoOrient());
			// A theme is made to be passed on, and photos carry the place they were taken at.
			image.Metadata.ExifProfile = null;
			image.Metadata.IptcProfile = null;
			image.Metadata.XmpProfile = null;
			var edge = MaxEdge(kind);
			if (Math.Max(image.Width, image.Height) > edge)
			{
				image.Mutate(context => context.Resize(new ResizeOptions
				{
					Mode = ResizeMode.Max,
					Size = new Size(edge, edge)
				}));
			}

			if (kind == ThemeAssetKind.Image && info.Metadata.DecodedImageFormat is JpegFormat)
			{
				return await EncodeJpeg(image, cancellationToken);
			}

			var png = await Encode(image, new PngEncoder { SkipMetadata = true }, cancellationToken);
			return png.Length > ThemePackageLimits.MaxAssetBytes && kind == ThemeAssetKind.Image && IsOpaque(image)
				? await EncodeJpeg(image, cancellationToken)
				: png;
		}
		catch (Exception exception) when (IsUnreadable(exception))
		{
			return null;
		}
	}

	public byte[]? Preview(ReadOnlyMemory<byte> content, string fileName, int edge)
	{
		var bytes = content.ToArray();
		if (SvgRasterizer.LooksLikeSvg(fileName, bytes))
		{
			return SvgRasterizer.TryRasterize(bytes, edge);
		}

		try
		{
			using var image = Image.Load<Rgba32>(_options, bytes);
			image.Mutate(context => context.AutoOrient());
			if (Math.Max(image.Width, image.Height) > edge)
			{
				image.Mutate(context => context.Resize(new ResizeOptions
				{
					Mode = ResizeMode.Max,
					Size = new Size(edge, edge)
				}));
			}

			using var buffer = new MemoryStream();
			image.SaveAsPng(buffer, new PngEncoder { SkipMetadata = true });
			return buffer.ToArray();
		}
		catch (Exception exception) when (IsUnreadable(exception))
		{
			return null;
		}
	}

	private static int MaxEdge(ThemeAssetKind kind)
	{
		return kind == ThemeAssetKind.Icon ? ThemePackageLimits.MaxIconEdge : ThemePackageLimits.MaxImageEdge;
	}

	private static Task<byte[]> EncodeJpeg(Image image, CancellationToken cancellationToken)
	{
		return Encode(image, new JpegEncoder { Quality = JpegQuality }, cancellationToken);
	}

	private static async Task<byte[]> Encode(Image image, IImageEncoder encoder, CancellationToken cancellationToken)
	{
		using var buffer = new MemoryStream();
		await image.SaveAsync(buffer, encoder, cancellationToken);
		return buffer.ToArray();
	}

	private static bool IsOpaque(Image<Rgba32> image)
	{
		var opaque = true;
		image.ProcessPixelRows(rows =>
		{
			for (var y = 0; y < rows.Height && opaque; y++)
			{
				foreach (var pixel in rows.GetRowSpan(y))
				{
					opaque &= pixel.A == byte.MaxValue;
				}
			}
		});
		return opaque;
	}

	private static bool IsUnreadable(Exception exception)
	{
		return exception is ImageFormatException
			or ImageProcessingException
			or NotSupportedException
			or InvalidMemoryOperationException
			or ArgumentException
			or IndexOutOfRangeException;
	}
}
