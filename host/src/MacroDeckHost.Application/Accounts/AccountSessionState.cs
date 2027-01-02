namespace MacroDeckHost.Application.Accounts;

public enum AccountStatus
{
	SignedOut,
	SigningIn,
	SignedIn,
	ReauthenticationRequired,
	Suspended
}

public enum AccountConnectivity
{
	Ok,
	Offline
}

/// <summary>
/// Why the last sign-in attempt ended without a session. Carried as a closed set rather than as text so
/// each client renders it in its own language; <see cref="AccountSessionSnapshot.Message"/> stays
/// reserved for text only the issuer can produce, such as a suspension reason.
/// </summary>
public enum AccountSignInFailure
{
	Denied,
	Expired,
	Unreachable,
	Failed
}

public sealed record AccountSessionSnapshot(
	AccountStatus Status,
	AccountConnectivity Connectivity,
	AccountProfile? Account,
	DateTimeOffset? OfflineSince,
	DateTimeOffset? LastSuccessfulRefreshUtc,
	string? Message,
	AccountSignInFailure? SignInFailure = null)
{
	public static readonly AccountSessionSnapshot SignedOut =
		new(AccountStatus.SignedOut, AccountConnectivity.Ok, null, null, null, null);
}
