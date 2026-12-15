using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Infrastructure.Icons;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Rendering;

public sealed class UiResourceImageFallback : IUiResourceImageFallback, IDisposable
{
	internal const long MaxCachedBytes = 16L * 1024 * 1024;
	internal const int MaxCachedEntries = 512;

	private const long DefaultMaxDecodedPixels = 32L * 1024 * 1024;
	private const int DefaultMaxOutputBytes = 8 * 1024 * 1024;

	private const int JpegQuality = 90;

	// Part of the ETag of a response cached for good: raise it whenever the conversion changes.
	private const string HashSuffix = "-legacy1";

	private readonly ILogger _logger;
	private readonly long _maxDecodedPixels;
	private readonly int _maxOutputBytes;
	private readonly SemaphoreSlim _gate = new(1, 1);

	private readonly Dictionary<string, LinkedListNode<(string Key, UiResourceContent? Content)>> _entries =
		new(StringComparer.Ordinal);

	private readonly LinkedList<(string Key, UiResourceContent? Content)> _recency = new();
	private readonly Lock _sync = new();
	private long _cachedBytes;

	public UiResourceImageFallback(ILogger logger)
		: this(logger, DefaultMaxDecodedPixels, DefaultMaxOutputBytes)
	{
	}

	internal UiResourceImageFallback(ILogger logger, long maxDecodedPixels, int maxOutputBytes)
	{
		_logger = logger;
		_maxDecodedPixels = maxDecodedPixels;
		_maxOutputBytes = maxOutputBytes;
	}

	public async Task<UiResourceContent?> GetAsync(UiResourceContent webp, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(webp);

		if (TryGetCached(webp.ContentHash, out var cached))
		{
			return cached;
		}

		await _gate.WaitAsync(cancellationToken);
		try
		{
			if (TryGetCached(webp.ContentHash, out cached))
			{
				return cached;
			}

			var converted = await Convert(webp, cancellationToken);
			Store(webp.ContentHash, converted);

			return converted;
		}
		finally
		{
			_gate.Release();
		}
	}

	public void Dispose()
	{
		_gate.Dispose();
	}

	private async Task<UiResourceContent?> Convert(UiResourceContent webp, CancellationToken cancellationToken)
	{
		try
		{
			// Feeds, chat and plugins hand over bytes nobody vetted, so the decoded size is bounded first.
			var info = Image.Identify(ImageSharpDecoding.Options, webp.Content.Span);
			var framePixels = (long)info.Width * info.Height;
			if (framePixels <= 0 || framePixels > _maxDecodedPixels)
			{
				return null;
			}

			var frames = Math.Max(1, info.FrameMetadataCollection.Count);
			if (frames > 1 && framePixels * frames <= _maxDecodedPixels)
			{
				var gif = await EncodeAnimation(webp, cancellationToken);
				if (gif.Length <= _maxOutputBytes)
				{
					return Fallback(webp, gif, "image/gif");
				}
			}

			var (still, mediaType) = await EncodeFirstFrame(webp, cancellationToken);

			return still.Length <= _maxOutputBytes ? Fallback(webp, still, mediaType) : null;
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			_logger.Warning(ex,
				"Failed to convert WebP resource {ContentHash} for a browser without WebP",
				webp.ContentHash);

			return null;
		}
	}

	private static async Task<byte[]> EncodeAnimation(UiResourceContent webp, CancellationToken cancellationToken)
	{
		using var image = Image.Load<Rgba32>(ImageSharpDecoding.Options, webp.Content.Span);
		using var output = new MemoryStream();
		await AnimatedGifTranscode.SaveAsGifAsync(image, output, cancellationToken);

		return output.ToArray();
	}

	private static async Task<(byte[] Bytes, string MediaType)> EncodeFirstFrame(
		UiResourceContent webp,
		CancellationToken cancellationToken)
	{
		var options = new DecoderOptions { Configuration = ImageSharpDecoding.Configuration, MaxFrames = 1 };
		using var image = Image.Load<Rgba32>(options, webp.Content.Span);
		var opaque = IsOpaque(image);
		IImageEncoder encoder = opaque ? new JpegEncoder { Quality = JpegQuality } : new PngEncoder();
		using var output = new MemoryStream();
		await image.SaveAsync(output, encoder, cancellationToken);

		return (output.ToArray(), opaque ? "image/jpeg" : "image/png");
	}

	private static bool IsOpaque(Image<Rgba32> image)
	{
		var opaque = true;
		image.ProcessPixelRows(accessor =>
		{
			for (var y = 0; y < accessor.Height && opaque; y++)
			{
				foreach (var pixel in accessor.GetRowSpan(y))
				{
					if (pixel.A != byte.MaxValue)
					{
						opaque = false;
						break;
					}
				}
			}
		});

		return opaque;
	}

	private static UiResourceContent Fallback(UiResourceContent webp, byte[] bytes, string mediaType)
	{
		return new UiResourceContent
		{
			Content = bytes,
			MediaType = mediaType,
			ContentHash = webp.ContentHash + HashSuffix
		};
	}

	private bool TryGetCached(string key, out UiResourceContent? content)
	{
		lock (_sync)
		{
			if (!_entries.TryGetValue(key, out var node))
			{
				content = null;

				return false;
			}

			_recency.Remove(node);
			_recency.AddLast(node);
			content = node.Value.Content;

			return true;
		}
	}

	private void Store(string key, UiResourceContent? content)
	{
		lock (_sync)
		{
			_entries[key] = _recency.AddLast((key, content));
			_cachedBytes += content?.Content.Length ?? 0;

			while ((_cachedBytes > MaxCachedBytes || _entries.Count > MaxCachedEntries)
				&& _recency.First is { } oldest)
			{
				_cachedBytes -= oldest.Value.Content?.Content.Length ?? 0;
				_entries.Remove(oldest.Value.Key);
				_recency.RemoveFirst();
			}
		}
	}
}
