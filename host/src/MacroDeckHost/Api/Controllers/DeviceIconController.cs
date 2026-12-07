using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MacroDeckHost.Api.Controllers;

[ApiController]
[Route("api/devices")]
public class DeviceIconController : ControllerBase
{
	private readonly IDeviceIconRepository _icons;

	public DeviceIconController(IDeviceIconRepository icons)
	{
		_icons = icons;
	}

	[HttpGet("{id:guid}/icon")]
	[Authorize(Policy = AuthPolicies.ClientAccess)]
	public async Task<IActionResult> GetIcon(Guid id)
	{
		var icon = await _icons.GetById(id);
		if (icon is null)
		{
			return NotFound();
		}

		var etag = $"\"{IntegrationIconVersion.Of(icon.Data)}\"";
		Response.Headers.ETag = etag;
		Response.Headers.XContentTypeOptions = "nosniff";
		if (Request.Headers.IfNoneMatch.Any(v => v is not null && v.Contains(etag)))
		{
			return StatusCode(StatusCodes.Status304NotModified);
		}

		Response.Headers.CacheControl = "no-cache";
		return File(icon.Data, icon.ContentType);
	}
}
