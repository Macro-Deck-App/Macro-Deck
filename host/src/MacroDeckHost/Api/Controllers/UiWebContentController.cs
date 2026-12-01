using MacroDeckHost.Application.Auth;
using MacroDeckHost.Application.Ui.Sessions;
using MacroDeckHost.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MacroDeckHost.Api.Controllers;

[ApiController]
[Route("api/ui/sessions")]
public sealed class UiWebContentController : ControllerBase
{
	private readonly UiWebContentResolver _resolver;

	public UiWebContentController(UiWebContentResolver resolver)
	{
		_resolver = resolver;
	}

	[HttpGet("{sessionId}/web-content")]
	[Authorize(Policy = AuthPolicies.Admin)]
	public IActionResult Resolve(string sessionId)
	{
		Response.Headers.CacheControl = "no-store";
		if (!LoopbackConnection.IsLocalRequest(HttpContext))
		{
			return Ok(new UiWebContentResponse { Local = false });
		}

		var principal = User.FindFirst(AuthDefaults.DeviceClaim)?.Value ?? string.Empty;
		if (!_resolver.TryResolveListenerPort(sessionId, principal, out var listenerPort))
		{
			return NotFound();
		}

		return Ok(new UiWebContentResponse
			{ Local = true, ListenerPort = IsHostPort(listenerPort) ? null : listenerPort });
	}

	private static bool IsHostPort(int? port)
	{
		return port is { } value
			&& (HostEndpoints.IsPublicPort(value)
				|| HostEndpoints.TryGetLoopbackPort(out var loopback) && loopback == value);
	}
}

public sealed class UiWebContentResponse
{
	public required bool Local { get; init; }

	public int? ListenerPort { get; init; }
}
