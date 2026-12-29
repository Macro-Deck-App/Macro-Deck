using System.Security.Claims;
using MacroDeck.Ui.Model.Resources;
using MacroDeckHost.Api.Controllers;
using MacroDeckHost.Application.Auth;
using MacroDeckHost.Application.Plugins.IconPacks;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Application.Widgets.Icons;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Infrastructure.Rendering;
using MacroDeckHost.Tests.UnitTests.Auth;
using MacroDeckHost.Tests.UnitTests.Plugins.IconPacks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

namespace MacroDeckHost.Tests.UnitTests.Ui.Resources;

[TestFixture]
internal sealed class AnimatedIconTransparencyTests
{
	private const int Edge = 512;

	private static readonly byte[] _bandAlphas = [70, 128, 200];

	private PluginIconPackTestHost _host = null!;
	private WidgetIconSourceRegistry _sources = null!;
	private IconUiResourceRenditions _renditions = null!;
	private PluginIconUiResources _pluginIcons = null!;
	private UiResourceStore _store = null!;
	private UiResourceImageFallback _fallback = null!;
	private InMemoryDeviceRepository _devices = null!;

	[SetUp]
	public void SetUp()
	{
		_host = new PluginIconPackTestHost();
		var source = new IconPackWidgetIconSource(_host.Icons.Cache, _host.ScopeFactory);
		_sources = new WidgetIconSourceRegistry([source]);
		_renditions = new IconUiResourceRenditions([source], _host.Icons.Cache);
		_pluginIcons = new PluginIconUiResources(_host.Icons.Cache, _host.Resolver, _sources);
		_store = new UiResourceStore();
		_fallback = new UiResourceImageFallback(Serilog.Core.Logger.None);
		_devices = new InMemoryDeviceRepository();
	}

	[TearDown]
	public void TearDown()
	{
		_fallback.Dispose();
		_host.Dispose();
	}

	[TestCase(null)]
	[TestCase("128")]
	[TestCase("512")]
	public async Task An_animated_button_icon_keeps_its_partial_transparency(string? size)
	{
		var handle = await ButtonIcon("PNG");

		var served = await Get(handle, size);

		AssertKeepsTransparency(served);
	}

	[TestCase(null)]
	[TestCase("128")]
	public async Task An_animated_icon_of_a_plugin_keeps_its_partial_transparency(string? size)
	{
		var icon = await AnimatedIcon("WEBP");
		var handle = (await _pluginIcons.GetHandleAsync(icon.Id, CancellationToken.None)).Handle!;

		var served = await Get(handle, size);

		AssertKeepsTransparency(served);
	}

	[TestCase(null)]
	[TestCase("128")]
	public async Task A_reader_without_webp_gets_the_animated_icon_as_a_gif(string? size)
	{
		var handle = await ButtonIcon("PNG");

		var served = await Get(handle, size, "legacy");

		AssertMovingGif(served);
	}

	[TestCase(DeviceClientType.Native, "Android 14", true)]
	[TestCase(DeviceClientType.Native, "Android 9", true)]
	[TestCase(DeviceClientType.Native, "iOS 18.1", true)]
	[TestCase(DeviceClientType.Native, "iPadOS 17.5", true)]
	[TestCase(DeviceClientType.WebClient, "Windows", true)]
	[TestCase(DeviceClientType.WebClient, null, true)]
	[TestCase(DeviceClientType.Native, "Android 8.1.0", false)]
	[TestCase(DeviceClientType.Native, "Android 6.0.1", false)]
	[TestCase(DeviceClientType.Native, "Android", false)]
	[TestCase(DeviceClientType.Native, "Something new", false)]
	[TestCase(DeviceClientType.Native, null, false)]
	public async Task A_paired_device_gets_the_format_it_can_play(
		DeviceClientType clientType,
		string? platform,
		bool playsWebp)
	{
		var handle = await ButtonIcon("PNG");
		var device = Pair(clientType, platform);

		foreach (var size in new[] { null, "128" })
		{
			var served = await Get(handle, size, null, device);
			if (playsWebp)
			{
				AssertKeepsTransparency(served);
			}
			else
			{
				AssertMovingGif(served);
			}
		}
	}

	[Test]
	public async Task A_device_without_animated_webp_never_revalidates_a_webp_it_cannot_play()
	{
		var handle = await ButtonIcon("PNG");
		var device = Pair(DeviceClientType.Native, "Android 8.1.0");
		var controller = Controller(device);
		controller.Request.Headers.IfNoneMatch = $"\"{handle.ContentHash}\"";

		var served = await controller.Get(handle.ResourceId, handle.ContentHash) as FileContentResult;

		AssertMovingGif(served);
	}

	[TestCase(DeviceClientType.Native, "Android 14", null, "image/webp")]
	[TestCase(DeviceClientType.WebClient, "Windows", null, "image/webp")]
	[TestCase(DeviceClientType.WebClient, "Windows", "legacy", "image/gif")]
	[TestCase(DeviceClientType.Native, "Android 8.1.0", null, "image/gif")]
	public async Task An_icon_imported_as_a_gif_is_a_gif_only_for_a_reader_without_animated_webp(
		DeviceClientType clientType,
		string platform,
		string? format,
		string expectedMediaType)
	{
		var handle = await ButtonIcon("GIF");
		var device = Pair(clientType, platform);

		var byDefault = await Get(handle, null, format, device);
		var sized = await Get(handle, "128", format, device);

		Assert.Multiple(() =>
		{
			Assert.That(byDefault?.ContentType, Is.EqualTo(expectedMediaType));
			Assert.That(sized?.ContentType, Is.EqualTo(expectedMediaType));
		});
	}

	[TestCase(null)]
	[TestCase("512")]
	public async Task Frames_too_short_for_a_browser_are_sent_with_the_time_a_browser_shows_them_for(string? size)
	{
		var handle = await Resolve(await AnimatedIcon("GIF", await Moving(0, 10, 11, 40)), WidgetIconLimit.Host);

		var served = await Get(handle, size);

		using var image = Image.Load<Rgba32>(served!.FileContents);
		Assert.That(image.Frames.Select(frame => frame.Metadata.GetWebpMetadata().FrameDelay),
			Is.EqualTo(new uint[] { 100, 100, 11, 40 }));
	}

	[Test]
	public async Task A_picture_that_is_no_icon_reaches_an_old_device_as_stored()
	{
		using var image = new Image<Rgba32>(8, 8, new Rgba32(255, 0, 0, 128));
		using var buffer = new MemoryStream();
		await image.SaveAsWebpAsync(buffer);
		var handle = _store.Register(new UiResourceRegistration
		{
			OwnerId = "app.macro-deck.feeds",
			Name = "picture",
			MediaType = "image/webp",
			Content = buffer.ToArray()
		});

		var served = await Get(handle, null, null, Pair(DeviceClientType.Native, "Android 8.1.0"));

		Assert.That(served?.FileContents, Is.EqualTo(buffer.ToArray()));
	}

	[Test]
	public async Task A_still_icon_is_served_as_png()
	{
		var pack = await _host.Icons.CreatePack();
		using var image = new Image<Rgba32>(64, 64, new Rgba32(255, 0, 0, 128));
		using var buffer = new MemoryStream();
		await image.SaveAsWebpAsync(buffer);
		var icon = await _host.Icons.AddReadyIcon(pack.Id, "still", buffer.ToArray());
		icon.OriginalFormat = "WEBP";

		var served = await Get(await Resolve(icon, WidgetIconLimit.Host), "128");

		Assert.That(served?.ContentType, Is.EqualTo("image/png"));
	}

	[TestCase("PNG")]
	[TestCase("GIF")]
	public async Task An_animated_icon_handed_to_a_plugin_as_bytes_stays_a_gif(string originalFormat)
	{
		var handle = await Resolve(await AnimatedIcon(originalFormat), WidgetIconLimit.Protocol);

		Assert.That(handle.MediaType, Is.EqualTo("image/gif"));
	}

	private static void AssertKeepsTransparency(FileContentResult? served)
	{
		Assert.That(served?.ContentType, Is.EqualTo("image/webp"));
		using var image = Image.Load<Rgba32>(served!.FileContents);
		Assert.That(image.Frames.Count, Is.EqualTo(2));
		Assert.Multiple(() =>
		{
			foreach (var frame in image.Frames)
			{
				for (var band = 0; band < _bandAlphas.Length; band++)
				{
					var x = frame.Width * (band * 2 + 1) / (_bandAlphas.Length * 2);
					Assert.That(frame[x, frame.Height / 2].A, Is.EqualTo(_bandAlphas[band]).Within(3));
				}
			}
		});
	}

	private static void AssertMovingGif(FileContentResult? served)
	{
		Assert.That(served?.ContentType, Is.EqualTo("image/gif"));
		using var image = Image.Load<Rgba32>(served!.FileContents);
		Assert.That(image.Frames.Count, Is.EqualTo(2));
	}

	private async Task<UiResource> ButtonIcon(string originalFormat)
	{
		return await Resolve(await AnimatedIcon(originalFormat), WidgetIconLimit.Host);
	}

	private async Task<UiResource> Resolve(IconEntity icon, WidgetIconLimit limit)
	{
		var widgetIcons = new WidgetIconResources(_sources, _store, Serilog.Core.Logger.None, _host.Icons.Cache);
		var handle = await widgetIcons.ResolveAsync(WidgetIconReference.IconPack(icon.Id.ToString()),
			limit,
			CancellationToken.None);
		return handle!;
	}

	private async Task<IconEntity> AnimatedIcon(string originalFormat, byte[]? master = null)
	{
		var pack = await _host.Icons.CreatePack();
		var icon = await _host.Icons.AddReadyIcon(pack.Id, "moving", master ?? await TranslucentBands());
		icon.IsAnimated = true;
		icon.OriginalFormat = originalFormat;
		return icon;
	}

	private DeviceEntity Pair(DeviceClientType clientType, string? platform)
	{
		var device = new DeviceEntity
		{
			Id = Guid.NewGuid(),
			SecretHash = "hash",
			Name = "Device",
			ClientType = clientType,
			Platform = platform
		};
		_devices.Devices.Add(device);
		return device;
	}

	private async Task<FileContentResult?> Get(
		UiResource handle,
		string? size,
		string? format = null,
		DeviceEntity? device = null)
	{
		return await Controller(device).Get(handle.ResourceId, handle.ContentHash, size, format) as FileContentResult;
	}

	private UiResourcesController Controller(DeviceEntity? device)
	{
		var httpContext = new DefaultHttpContext();
		if (device is not null)
		{
			httpContext.User = new ClaimsPrincipal(
				new ClaimsIdentity([new Claim(AuthDefaults.DeviceClaim, device.Id.ToString())], "test"));
		}

		return new UiResourcesController(_store, _pluginIcons, _renditions, _fallback, _devices)
		{
			ControllerContext = new ControllerContext { HttpContext = httpContext }
		};
	}

	private static async Task<byte[]> Moving(params uint[] frameDelays)
	{
		using var image = new Image<Rgba32>(Edge, Edge);
		for (var index = 1; index < frameDelays.Length; index++)
		{
			using var next = new Image<Rgba32>(Edge, Edge, new Rgba32((byte)(index * 60), 0, 0, 255));
			image.Frames.AddFrame(next.Frames.RootFrame);
		}

		for (var index = 0; index < frameDelays.Length; index++)
		{
			image.Frames[index].Metadata.GetWebpMetadata().FrameDelay = frameDelays[index];
		}

		using var buffer = new MemoryStream();
		await image.SaveAsync(buffer, new WebpEncoder { FileFormat = WebpFileFormatType.Lossless });
		return buffer.ToArray();
	}

	private static async Task<byte[]> TranslucentBands()
	{
		using var image = Bands(new Rgba32(220, 30, 30));
		using var second = Bands(new Rgba32(30, 30, 220));
		image.Frames.AddFrame(second.Frames.RootFrame);
		foreach (var frame in image.Frames)
		{
			var metadata = frame.Metadata.GetWebpMetadata();
			metadata.FrameDelay = 200;
			metadata.BlendMethod = WebpBlendMethod.Source;
			metadata.DisposalMethod = WebpDisposalMethod.DoNotDispose;
		}

		using var buffer = new MemoryStream();
		await image.SaveAsync(buffer, new WebpEncoder { FileFormat = WebpFileFormatType.Lossless });
		return buffer.ToArray();
	}

	private static Image<Rgba32> Bands(Rgba32 color)
	{
		var image = new Image<Rgba32>(Edge, Edge);
		for (var y = 0; y < Edge; y++)
		{
			for (var x = 0; x < Edge; x++)
			{
				color.A = _bandAlphas[x * _bandAlphas.Length / Edge];
				image[x, y] = color;
			}
		}

		return image;
	}
}
