using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Accounts;
using MacroDeckHost.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MacroDeckHost.Api.Controllers;

[ApiController]
[Route("api/connect")]
public class AccountController : ControllerBase
{
	private readonly IUiTransportMessageHandler<GetAccountSessionRequest, GetAccountSessionResponse> _getSession;

	private readonly IUiTransportMessageHandler<StartAccountSignInRequest, StartAccountSignInResponse>
		_startSignIn;

	private readonly IUiTransportMessageHandler<CancelAccountSignInRequest, CancelAccountSignInResponse>
		_cancelSignIn;

	private readonly IUiTransportMessageHandler<SignOutAccountRequest, SignOutAccountResponse> _signOut;
	private readonly IAccountAvatarCache _avatarCache;

	public AccountController(
		IUiTransportMessageHandler<GetAccountSessionRequest, GetAccountSessionResponse> getSession,
		IUiTransportMessageHandler<StartAccountSignInRequest, StartAccountSignInResponse> startSignIn,
		IUiTransportMessageHandler<CancelAccountSignInRequest, CancelAccountSignInResponse> cancelSignIn,
		IUiTransportMessageHandler<SignOutAccountRequest, SignOutAccountResponse> signOut,
		IAccountAvatarCache avatarCache)
	{
		_getSession = getSession;
		_startSignIn = startSignIn;
		_cancelSignIn = cancelSignIn;
		_signOut = signOut;
		_avatarCache = avatarCache;
	}

	// The whole account surface is admin-only, reads included: the web client is deliberately unaware
	// that Macro Deck accounts exist. Loopback authenticates as admin, so the desktop app in its own
	// window and the desktop UI opened over the public listener are both covered by this one policy.
	[HttpGet("session")]
	[Authorize(Policy = AuthPolicies.Admin)]
	public Task<GetAccountSessionResponse> GetSession(CancellationToken ct)
	{
		return _getSession.Handle(new GetAccountSessionRequest(), ct).AsTask();
	}

	[HttpGet("avatar")]
	[Authorize(Policy = AuthPolicies.Admin)]
	public async Task<IActionResult> GetAvatar(CancellationToken ct)
	{
		var avatar = await _avatarCache.GetAvatar(ct);

		if (avatar is not null)
		{
			Response.Headers.XContentTypeOptions = "nosniff";
			return File(avatar.Content, avatar.ContentType);
		}

		// No avatar means no image at all - never a placeholder, never a 200 with an empty body. The length
		// is set explicitly so the status-code-pages middleware leaves the response body empty.
		Response.StatusCode = StatusCodes.Status404NotFound;
		Response.ContentLength = 0;

		return new EmptyResult();
	}

	// No loopback gate any more: the device code grant has no redirect URI, so there is nothing left
	// that only resolves on the host machine (issue #673).
	[HttpPost("signin/start")]
	[Authorize(Policy = AuthPolicies.Admin)]
	public Task<StartAccountSignInResponse> StartSignIn(CancellationToken ct)
	{
		return _startSignIn.Handle(new StartAccountSignInRequest(), ct).AsTask();
	}

	[HttpPost("signin/cancel")]
	[Authorize(Policy = AuthPolicies.Admin)]
	public Task<CancelAccountSignInResponse> CancelSignIn(CancellationToken ct)
	{
		return _cancelSignIn.Handle(new CancelAccountSignInRequest(), ct).AsTask();
	}

	[HttpPost("signout")]
	[Authorize(Policy = AuthPolicies.Admin)]
	public Task<SignOutAccountResponse> SignOut(CancellationToken ct)
	{
		return _signOut.Handle(new SignOutAccountRequest(), ct).AsTask();
	}
}
