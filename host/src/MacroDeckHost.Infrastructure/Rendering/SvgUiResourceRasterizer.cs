using MacroDeck.Plugin.Protocol.Limits;
using MacroDeckHost.Application.Ui.Resources;
using SkiaSharp;
using Svg.Skia;

namespace MacroDeckHost.Infrastructure.Rendering;

public sealed class SvgUiResourceRasterizer : ISvgUiResourceRasterizer
{
	internal const int LongerEdge = 512;

	private static readonly TimeSpan _defaultBudget = TimeSpan.FromSeconds(2);
	private static readonly TimeSpan _defaultGateWait = TimeSpan.FromSeconds(5);

	private readonly TimeProvider _timeProvider;
	private readonly TimeSpan _budget;
	private readonly TimeSpan _gateWait;
	private readonly Func<ReadOnlyMemory<byte>, SvgRasterization> _render;
	private readonly Lock _lock = new();
	private Task _running = Task.CompletedTask;

	public SvgUiResourceRasterizer()
		: this(TimeProvider.System, _defaultBudget, _defaultGateWait, Render)
	{
	}

	internal SvgUiResourceRasterizer(
		TimeProvider timeProvider,
		TimeSpan budget,
		TimeSpan gateWait,
		Func<ReadOnlyMemory<byte>, SvgRasterization> render)
	{
		_timeProvider = timeProvider;
		_budget = budget;
		_gateWait = gateWait;
		_render = render;
	}

	// One drawing at a time host-wide, and the gate opens only when a drawing really ends: a document
	// that overruns its budget is refused, but cannot leave more than one runaway drawing behind.
	public SvgRasterization Rasterize(ReadOnlyMemory<byte> svg)
	{
		if (svg.IsEmpty || svg.Length > ProtocolLimits.MaxUiResourceBytes)
		{
			return SvgRasterization.Refused($"An SVG is 1 to {ProtocolLimits.MaxUiResourceBytes} bytes.");
		}

		var deadline = _timeProvider.GetUtcNow() + _gateWait;

		while (true)
		{
			Task running;
			Task<SvgRasterization>? work = null;

			lock (_lock)
			{
				if (_running.IsCompleted)
				{
					work = Task.Factory.StartNew(() => _render(svg),
						CancellationToken.None,
						TaskCreationOptions.LongRunning,
						TaskScheduler.Default);
					_running = work;
				}

				running = _running;
			}

			if (work is not null)
			{
				try
				{
					return work.WaitAsync(_budget, _timeProvider).GetAwaiter().GetResult();
				}
				catch (TimeoutException)
				{
					return SvgRasterization.Refused("The SVG takes too long to draw.");
				}
				catch (Exception)
				{
					return SvgRasterization.Refused("The SVG cannot be drawn.");
				}
			}

			var remaining = deadline - _timeProvider.GetUtcNow();
			if (remaining <= TimeSpan.Zero)
			{
				return SvgRasterization.Busy;
			}

			try
			{
				running.WaitAsync(remaining, _timeProvider).GetAwaiter().GetResult();
			}
			catch (TimeoutException)
			{
				return SvgRasterization.Busy;
			}
			catch (Exception)
			{
				// A failed drawing still frees the gate; the next turn of the loop takes it.
			}
		}
	}

	internal static SvgRasterization Render(ReadOnlyMemory<byte> svg)
	{
		var sanitized = SvgUiResourceSanitizer.Sanitize(svg);
		if (sanitized.Document is not { } document)
		{
			return SvgRasterization.Refused(sanitized.Refusal ?? "The SVG was refused.");
		}

		using var skSvg = new SKSvg();
		skSvg.Settings.EnableJavaScript = false;
		skSvg.Settings.EnableExternalJavaScript = false;
		skSvg.Settings.EnableTextReferences = false;
		skSvg.Settings.EnableSvgFonts = false;
		skSvg.Settings.EnableBrokenImagePlaceholders = false;

		SKPicture? picture;
		using (var reader = document.CreateReader())
		{
			picture = skSvg.Load(reader);
		}

		if (picture is null)
		{
			return SvgRasterization.Refused("The SVG cannot be drawn.");
		}

		var bounds = picture.CullRect;
		if (!float.IsFinite(bounds.Width) || !float.IsFinite(bounds.Height) || bounds.Width <= 0 || bounds.Height <= 0)
		{
			return SvgRasterization.Refused("The SVG has no size to draw.");
		}

		var scale = LongerEdge / Math.Max(bounds.Width, bounds.Height);
		var width = Math.Clamp((int)MathF.Round(bounds.Width * scale), 1, LongerEdge);
		var height = Math.Clamp((int)MathF.Round(bounds.Height * scale), 1, LongerEdge);

		using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
		if (surface is null)
		{
			return SvgRasterization.Refused("The SVG cannot be drawn.");
		}

		var canvas = surface.Canvas;
		canvas.Clear(SKColors.Transparent);
		canvas.Scale(scale);
		canvas.Translate(-bounds.Left, -bounds.Top);
		canvas.DrawPicture(picture);
		canvas.Flush();

		using var image = surface.Snapshot();
		using var png = image.Encode(SKEncodedImageFormat.Png, 100);

		return png is null
			? SvgRasterization.Refused("The SVG cannot be drawn.")
			: new SvgRasterization(SvgRasterizationOutcome.Rasterized, png.ToArray());
	}
}
