using MacroDeck.Plugin.Protocol.Limits;
using MacroDeckHost.Application.Icons;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Application.Widgets.Icons;

namespace MacroDeckHost.Application.Widgets;

public enum WidgetIconRenditionStatus
{
	Rendered,
	NotFound,
	TooLarge
}

public sealed record WidgetIconRendition(
	WidgetIconRenditionStatus Status,
	byte[]? Content = null,
	string? MediaType = null,
	bool Stable = true);

public static class WidgetIconRenditions
{
	public const int DefaultSize = 256;

	// The last size is above every stored variant, so the icon service answers it with the master itself.
	private static readonly int[] _renditionSizes = [..IconVariants.TargetSizes, IconVariants.MaxMasterEdge];

	public static int Bucket(int requestedSize)
	{
		return _renditionSizes.Where(size => size >= requestedSize)
			.DefaultIfEmpty(_renditionSizes.Max())
			.Min();
	}

	public static Task<WidgetIconRendition> ProduceAsync(
		IWidgetIconSource source,
		string reference,
		bool webpAnimations,
		CancellationToken cancellationToken)
	{
		return ProduceAsync(source,
			reference,
			DefaultSize,
			ProtocolLimits.MaxUiResourceBytes,
			webpAnimations,
			cancellationToken);
	}

	public static async Task<WidgetIconRendition> ProduceAsync(
		IWidgetIconSource source,
		string reference,
		int size,
		int maxBytes,
		bool webpAnimations,
		CancellationToken cancellationToken)
	{
		// Stills are never WebP, which Safari before 14 draws blank. An animation over maxBytes steps down
		// in size and finally to its first frame.
		var acceptWebp = webpAnimations && source.IsAnimated(reference);
		foreach (var (candidate, staticFrame) in Candidates(Bucket(size)))
		{
			var image = await source
				.GetImageAsync(reference, candidate, acceptWebp, staticFrame, cancellationToken)
				.ConfigureAwait(false);

			if (image is null)
			{
				return new WidgetIconRendition(WidgetIconRenditionStatus.NotFound);
			}

			byte[] content;
			try
			{
				using var memory = new MemoryStream();
				await image.Content.CopyToAsync(memory, cancellationToken).ConfigureAwait(false);
				content = memory.ToArray();
			}
			finally
			{
				await image.Content.DisposeAsync().ConfigureAwait(false);
			}

			if (content.Length <= maxBytes)
			{
				if (acceptWebp)
				{
					AnimatedWebpTiming.StretchShortFrames(content);
				}

				return new WidgetIconRendition(WidgetIconRenditionStatus.Rendered,
					content,
					image.MediaType,
					image.Stable);
			}
		}

		return new WidgetIconRendition(WidgetIconRenditionStatus.TooLarge);
	}

	private static IEnumerable<(int Size, bool StaticFrame)> Candidates(int size)
	{
		foreach (var candidate in _renditionSizes.Where(target => target <= size).OrderDescending())
		{
			yield return (candidate, false);
		}

		yield return (IconVariants.TargetSizes.Min(), true);
	}
}
