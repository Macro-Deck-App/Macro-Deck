namespace MacroDeckHost.Application.Accounts;

public interface IAccountSessionService
{
	AccountSessionSnapshot Current { get; }

	/// <summary>Raised after a real state transition. Never raised for a cached-token access that did
	/// not change the snapshot.</summary>
	event EventHandler<AccountSessionSnapshot>? SessionChanged;

	/// <summary>
	/// Loads the stored credential, if any, and publishes <see cref="AccountStatus.SignedIn"/>
	/// immediately from the cached profile. Must not block on network access - the background refresh
	/// this kicks off is fire-and-forget from the caller's point of view.
	/// </summary>
	Task Initialize(CancellationToken cancellationToken = default);

	Task<AccountSignInStart> StartSignIn(CancellationToken cancellationToken = default);

	Task CancelSignIn(CancellationToken cancellationToken = default);

	Task SignOut(CancellationToken cancellationToken = default);

	/// <summary>
	/// Returns a currently valid access token, refreshing first if necessary. Throws
	/// <see cref="AccountAuthRejectedException"/> when the status is
	/// <see cref="AccountStatus.ReauthenticationRequired"/>, and
	/// <see cref="AccountSuspendedException"/> when it is
	/// <see cref="AccountStatus.Suspended"/>.
	/// </summary>
	Task<string> GetAccessToken(CancellationToken cancellationToken = default);
}
