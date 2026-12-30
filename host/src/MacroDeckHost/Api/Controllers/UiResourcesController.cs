using System.Globalization;
using MacroDeckHost.Api.Support;
using MacroDeckHost.Application.Auth;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Application.Plugins.IconPacks;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MacroDeckHost.Api.Controllers;

[ApiController]
[Route("api/ui/resources")]
public class UiResourcesController : ControllerBase
{
	private const string LegacyFormat = "legacy";
	private const string WebpMediaType = "image/webp";

	private readonly IUiResourceStore _resources;
	private readonly IPluginIconUiResources? _pluginIcons;
	private readonly IIconUiResourceRenditions? _sizedIcons;
	private readonly IUiResourceImageFallback? _imageFallback;
	private readonly IDeviceRepository? _devices;

	public UiResourcesController(
		IUiResourceStore resources,
		IPluginIconUiResources? pluginIcons = null,
		IIconUiResourceRenditions? sizedIcons = null,
		IUiResourceImageFallback? imageFallback = null,
		IDeviceRepository? devices = null)
	{
		_resources = resources;
		_pluginIcons = pluginIcons;
		_sizedIcons = sizedIcons;
		_imageFallback = imageFallback;
		_devices = devices;
	}

	[HttpGet("{resourceId}")]
	[Authorize(Policy = AuthPolicies.ClientAccess)]
	public async Task<IActionResult> Get(
		string resourceId,
		[FromQuery(Name = "v")] string? version = null,
		[FromQuery(Name = "size")] string? size = null,
		[FromQuery(Name = "format")] string? format = null,
		CancellationToken cancellationToken = default)
	{
		if (await Find(resourceId, cancellationToken) is not { } resource)
		{
			Response.Headers.CacheControl = "no-store";

			return NotFound();
		}

		Response.Headers.Append("X-Content-Type-Options", "nosniff");
		Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; sandbox";

		if (await FindIconRendition(resourceId, resource, size, format, cancellationToken) is { } sized)
		{
			return ServeSized(sized, resource, version);
		}

		var served = await InRequestedFormat(resource, format, cancellationToken);

		// A resource registered again under its name keeps its id, so a URL naming an older version must not
		// cache the current bytes as that version.
		if (version is not null && !string.Equals(version, resource.ContentHash, StringComparison.Ordinal))
		{
			Response.Headers.CacheControl = "no-store";

			return File(served.Content.ToArray(), ContentTypeOf(served.MediaType));
		}

		var etag = $"\"{served.ContentHash}\"";

		if (Request.Headers.IfNoneMatch.Any(value =>
			value is not null && value.Contains(etag, StringComparison.Ordinal)))
		{
			Response.Headers.ETag = etag;

			return StatusCode(StatusCodes.Status304NotModified);
		}

		Response.Headers.CacheControl = "private, max-age=31536000, immutable";
		Response.Headers.ETag = etag;

		return File(served.Content.ToArray(), ContentTypeOf(served.MediaType));
	}

	private async Task<UiResourceContent> InRequestedFormat(
		UiResourceContent resource,
		string? format,
		CancellationToken cancellationToken)
	{
		if (_imageFallback is null || !IsLegacy(format) || !IsWebp(resource))
		{
			return resource;
		}

		return await _imageFallback.GetAsync(resource, cancellationToken) ?? resource;
	}

	// Text is only ever code input content; naming the charset keeps a browser from guessing one.
	private static string ContentTypeOf(string mediaType)
	{
		return string.Equals(mediaType, "text/plain", StringComparison.OrdinalIgnoreCase)
			? "text/plain; charset=utf-8"
			: mediaType;
	}

	private IActionResult ServeSized(SizedIconResource sized, UiResourceContent resource, string? version)
	{
		var content = sized.Content;
		var etag = $"\"{content.ContentHash}\"";
		Response.Headers.ETag = etag;

		// The v a tree carries names the default rendition, so it can vouch for a sized one only while that
		// rendition is current and was not a degraded stand-in for a variant that failed to derive.
		if (!sized.Stable
			|| version is not null && !string.Equals(version, resource.ContentHash, StringComparison.Ordinal))
		{
			Response.Headers.CacheControl = "no-store";

			return File(content.Content.ToArray(), content.MediaType);
		}

		Response.Headers.CacheControl = version is null ? "private, no-cache" : "private, max-age=31536000, immutable";

		if (Request.Headers.IfNoneMatch.Any(value =>
			value is not null && value.Contains(etag, StringComparison.Ordinal)))
		{
			return StatusCode(StatusCodes.Status304NotModified);
		}

		return File(content.Content.ToArray(), content.MediaType);
	}

	private async Task<SizedIconResource?> FindIconRendition(
		string resourceId,
		UiResourceContent resource,
		string? size,
		string? format,
		CancellationToken cancellationToken)
	{
		var sized = await FindSized(resourceId, size, false, cancellationToken);
		if (!IsWebp(sized?.Content ?? resource)
			|| !IsLegacy(format) && await RequesterPlaysAnimatedWebp())
		{
			return sized;
		}

		return await FindSized(resourceId, size, true, cancellationToken) ?? sized;
	}

	private async Task<bool> RequesterPlaysAnimatedWebp()
	{
		return _devices is null
			|| !Guid.TryParse(User.FindFirst(AuthDefaults.DeviceClaim)?.Value, out var deviceId)
			|| await _devices.GetById(deviceId) is not { } device
			|| AnimatedWebpSupport.IsPlayedBy(device.ClientType, device.Platform);
	}

	private static bool IsLegacy(string? format)
	{
		return string.Equals(format, LegacyFormat, StringComparison.Ordinal);
	}

	private static bool IsWebp(UiResourceContent resource)
	{
		return string.Equals(resource.MediaType, WebpMediaType, StringComparison.OrdinalIgnoreCase);
	}

	private async Task<SizedIconResource?> FindSized(
		string resourceId,
		string? size,
		bool gifAnimations,
		CancellationToken cancellationToken)
	{
		if (_sizedIcons is null)
		{
			return null;
		}

		var context = IconAppearanceContextQuery.FromRequest(HttpContext);
		var maxHostBytes = gifAnimations
			? HostUiResourceLimits.MaxHostIconResourceBytes
			: HostUiResourceLimits.MaxRequestedIconBytes;
		if (int.TryParse(size, NumberStyles.None, CultureInfo.InvariantCulture, out var requested) && requested > 0)
		{
			return await _sizedIcons.TryGetAsync(resourceId,
				requested,
				cancellationToken,
				context,
				gifAnimations,
				maxHostBytes);
		}

		return context.IsEmpty && !gifAnimations
			? null
			: await _sizedIcons.TryGetAsync(resourceId,
				WidgetIconRenditions.DefaultSize,
				cancellationToken,
				context,
				gifAnimations,
				maxHostBytes);
	}

	private async Task<UiResourceContent?> Find(string resourceId, CancellationToken cancellationToken)
	{
		if (_resources.TryGet(resourceId, out var resource))
		{
			return resource;
		}

		return _pluginIcons is null ? null : await _pluginIcons.TryGetAsync(resourceId, cancellationToken);
	}
}
