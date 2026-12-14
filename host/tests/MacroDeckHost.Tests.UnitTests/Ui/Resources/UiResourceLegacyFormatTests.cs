using MacroDeckHost.Api.Controllers;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Infrastructure.Rendering;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Serilog;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

namespace MacroDeckHost.Tests.UnitTests.Ui.Resources;

[TestFixture]
public class UiResourceLegacyFormatTests
{
	private static readonly Rgba32 _translucentRed = new(255, 0, 0, 128);
	private static readonly Rgba32 _blue = new(0, 0, 255, 255);

	private UiResourceStore _store = null!;
	private UiResourceImageFallback _fallback = null!;

	[SetUp]
	public void SetUp()
	{
		_store = new UiResourceStore();
		_fallback = new UiResourceImageFallback(new LoggerConfiguration().CreateLogger());
	}

	[TearDown]
	public void TearDown()
	{
		_fallback.Dispose();
	}

	[Test]
	public async Task A_reader_without_webp_gets_a_still_with_transparency_as_png_with_the_same_pixels()
	{
		var resource = Register(await StillWebp(_translucentRed), "image/webp");

		var result = await Get(resource, "legacy");

		using var image = Image.Load<Rgba32>(result.FileContents);
		Assert.Multiple(() =>
		{
			Assert.That(result.ContentType, Is.EqualTo("image/png"));
			Assert.That(image[2, 2], Is.EqualTo(_translucentRed));
			Assert.That(image.Width, Is.EqualTo(8));
		});
	}

	[Test]
	public async Task A_reader_without_webp_gets_an_opaque_still_as_jpeg()
	{
		var resource = Register(await StillWebp(_blue), "image/webp");

		var result = await Get(resource, "legacy");

		using var image = Image.Load<Rgba32>(result.FileContents);
		Assert.Multiple(() =>
		{
			Assert.That(result.ContentType, Is.EqualTo("image/jpeg"));
			Assert.That(image[2, 2].B, Is.GreaterThan(200));
			Assert.That(image[2, 2].R, Is.LessThan(50));
		});
	}

	[Test]
	public async Task A_reader_without_webp_gets_an_animation_as_a_gif_that_plays_the_same_timeline()
	{
		var resource = Register(await AnimatedWebp(3, 200), "image/webp");

		var result = await Get(resource, "legacy");

		using var image = Image.Load<Rgba32>(result.FileContents);
		var shownForHundredths = 0;
		foreach (var frame in image.Frames)
		{
			shownForHundredths += frame.Metadata.GetGifMetadata().FrameDelay;
		}

		Assert.Multiple(() =>
		{
			Assert.That(result.ContentType, Is.EqualTo("image/gif"));
			Assert.That(image.Frames.Count, Is.GreaterThan(1));
			Assert.That(shownForHundredths, Is.EqualTo(60));
			Assert.That(image.Metadata.GetGifMetadata().RepeatCount, Is.Zero);
		});
	}

	[TestCase(null)]
	[TestCase("png")]
	[TestCase("LEGACY")]
	public async Task A_request_that_does_not_ask_for_the_legacy_format_gets_the_stored_webp(string? format)
	{
		var webp = await StillWebp(_translucentRed);
		var resource = Register(webp, "image/webp");
		var controller = Controller();

		var result = (FileContentResult)await controller.Get(resource.ResourceId, null, null, format);

		Assert.Multiple(() =>
		{
			Assert.That(result.ContentType, Is.EqualTo("image/webp"));
			Assert.That(result.FileContents, Is.EqualTo(webp));
			Assert.That(controller.Response.Headers.ETag.ToString(), Is.EqualTo($"\"{resource.ContentHash}\""));
		});
	}

	[Test]
	public async Task A_picture_every_reader_can_draw_is_served_as_stored_in_the_legacy_format_too()
	{
		using var image = new Image<Rgba32>(8, 8, _translucentRed);
		using var buffer = new MemoryStream();
		await image.SaveAsPngAsync(buffer);
		var resource = Register(buffer.ToArray(), "image/png");

		var result = await Get(resource, "legacy");

		Assert.Multiple(() =>
		{
			Assert.That(result.ContentType, Is.EqualTo("image/png"));
			Assert.That(result.FileContents, Is.EqualTo(buffer.ToArray()));
		});
	}

	[Test]
	public async Task The_legacy_picture_is_revalidated_under_its_own_etag_and_never_under_the_webp_one()
	{
		var resource = Register(await StillWebp(_translucentRed), "image/webp");
		var first = Controller();
		var served = (FileContentResult)await first.Get(resource.ResourceId, null, null, "legacy");
		var legacyTag = first.Response.Headers.ETag.ToString();

		var revalidated = await Controller(legacyTag).Get(resource.ResourceId, null, null, "legacy");
		var cachedAsWebp
			= await Controller($"\"{resource.ContentHash}\"").Get(resource.ResourceId, null, null, "legacy");

		Assert.Multiple(() =>
		{
			Assert.That(legacyTag, Is.Not.EqualTo($"\"{resource.ContentHash}\""));
			Assert.That(((StatusCodeResult)revalidated).StatusCode, Is.EqualTo(StatusCodes.Status304NotModified));
			Assert.That(((FileContentResult)cachedAsWebp).FileContents, Is.EqualTo(served.FileContents));
		});
	}

	[Test]
	public async Task A_stale_version_in_the_legacy_format_is_answered_uncached_with_a_picture_the_reader_can_draw()
	{
		var resource = Register(await StillWebp(_translucentRed), "image/webp");
		var controller = Controller();

		var result = (FileContentResult)await controller.Get(resource.ResourceId, "an-older-hash", null, "legacy");

		Assert.Multiple(() =>
		{
			Assert.That(result.ContentType, Is.EqualTo("image/png"));
			Assert.That(controller.Response.Headers.CacheControl.ToString(), Is.EqualTo("no-store"));
		});
	}

	[Test]
	public async Task A_second_legacy_request_gets_the_same_picture_under_the_same_etag()
	{
		var resource = Register(await AnimatedWebp(3, 200), "image/webp");
		var first = Controller();
		var second = Controller();

		var firstResult = (FileContentResult)await first.Get(resource.ResourceId, null, null, "legacy");
		var secondResult = (FileContentResult)await second.Get(resource.ResourceId, null, null, "legacy");

		Assert.Multiple(() =>
		{
			Assert.That(secondResult.FileContents, Is.EqualTo(firstResult.FileContents));
			Assert.That(second.Response.Headers.ETag.ToString(), Is.EqualTo(first.Response.Headers.ETag.ToString()));
		});
	}

	[Test]
	public async Task Bytes_that_are_not_a_webp_after_all_are_served_as_stored()
	{
		byte[] broken = [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, 1, 2, 3];
		var resource = Register(broken, "image/webp");

		var result = await Get(resource, "legacy");

		Assert.Multiple(() =>
		{
			Assert.That(result.ContentType, Is.EqualTo("image/webp"));
			Assert.That(result.FileContents, Is.EqualTo(broken));
		});
	}

	[Test]
	public async Task A_picture_too_large_to_decode_safely_is_served_as_stored()
	{
		_fallback.Dispose();
		_fallback = new UiResourceImageFallback(new LoggerConfiguration().CreateLogger(), 32, int.MaxValue);
		var webp = await StillWebp(_translucentRed);
		var resource = Register(webp, "image/webp");

		var result = await Get(resource, "legacy");

		Assert.That(result.FileContents, Is.EqualTo(webp));
	}

	[Test]
	public async Task An_animation_too_large_to_decode_in_full_is_served_as_its_first_frame()
	{
		_fallback.Dispose();
		_fallback = new UiResourceImageFallback(new LoggerConfiguration().CreateLogger(), 100, int.MaxValue);
		var resource = Register(await AnimatedWebp(3, 200), "image/webp");

		var result = await Get(resource, "legacy");

		using var image = Image.Load<Rgba32>(result.FileContents);
		Assert.Multiple(() =>
		{
			Assert.That(result.ContentType, Is.EqualTo("image/jpeg"));
			Assert.That(image.Frames.Count, Is.EqualTo(1));
			Assert.That(image[2, 2].R, Is.GreaterThan(200));
		});
	}

	private MacroDeck.Ui.Model.Resources.UiResource Register(byte[] content, string mediaType)
	{
		return _store.Register(new UiResourceRegistration
		{
			OwnerId = "app.macro-deck.feeds",
			Name = "picture",
			MediaType = mediaType,
			Content = content
		});
	}

	private async Task<FileContentResult> Get(MacroDeck.Ui.Model.Resources.UiResource resource, string? format)
	{
		return (FileContentResult)await Controller().Get(resource.ResourceId, null, null, format);
	}

	private UiResourcesController Controller(string? ifNoneMatch = null)
	{
		var httpContext = new DefaultHttpContext();
		if (ifNoneMatch is not null)
		{
			httpContext.Request.Headers.IfNoneMatch = ifNoneMatch;
		}

		return new UiResourcesController(_store, null, null, _fallback)
		{
			ControllerContext = new ControllerContext { HttpContext = httpContext }
		};
	}

	private static async Task<byte[]> StillWebp(Rgba32 color)
	{
		using var image = new Image<Rgba32>(8, 8, color);
		using var buffer = new MemoryStream();
		await image.SaveAsWebpAsync(buffer, new WebpEncoder { FileFormat = WebpFileFormatType.Lossless });

		return buffer.ToArray();
	}

	private static async Task<byte[]> AnimatedWebp(int frames, uint frameDelayMs)
	{
		using var image = new Image<Rgba32>(8, 8, new Rgba32(255, 0, 0, 255));
		for (var index = 1; index < frames; index++)
		{
			using var frame = new Image<Rgba32>(8, 8, new Rgba32(0, (byte)(index * 80), 255, 255));
			image.Frames.AddFrame(frame.Frames.RootFrame);
		}

		foreach (var frame in image.Frames)
		{
			var metadata = frame.Metadata.GetWebpMetadata();
			metadata.FrameDelay = frameDelayMs;
			metadata.BlendMethod = WebpBlendMethod.Source;
			metadata.DisposalMethod = WebpDisposalMethod.DoNotDispose;
		}

		image.Metadata.GetWebpMetadata().RepeatCount = 0;

		using var buffer = new MemoryStream();
		await image.SaveAsync(buffer, new WebpEncoder { FileFormat = WebpFileFormatType.Lossless });

		return buffer.ToArray();
	}
}
