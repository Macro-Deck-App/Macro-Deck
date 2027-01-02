using MacroDeckHost.Application.Accounts;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

internal sealed class FakeAccountSessionService : IAccountSessionService
{
	public AccountSessionSnapshot Current { get; set; } = AccountSessionSnapshot.SignedOut;

	public event EventHandler<AccountSessionSnapshot>? SessionChanged;

	public int StartSignInCount { get; private set; }

	public int CancelSignInCount { get; private set; }

	public int SignOutCount { get; private set; }

	public Task Initialize(CancellationToken cancellationToken = default)
	{
		return Task.CompletedTask;
	}

	public Task<AccountSignInStart> StartSignIn(CancellationToken cancellationToken = default)
	{
		StartSignInCount++;
		SessionChanged?.Invoke(this, Current);

		return Task.FromResult(new AccountSignInStart(new Uri("https://auth.macro-deck.app/device"),
			new Uri("https://auth.macro-deck.app/device?user_code=1234-5678"),
			"1234-5678",
			DateTimeOffset.UnixEpoch));
	}

	public Task CancelSignIn(CancellationToken cancellationToken = default)
	{
		CancelSignInCount++;
		return Task.CompletedTask;
	}

	public Task SignOut(CancellationToken cancellationToken = default)
	{
		SignOutCount++;
		return Task.CompletedTask;
	}

	public Task<string> GetAccessToken(CancellationToken cancellationToken = default)
	{
		return Task.FromResult("access-token");
	}

	public void Publish(AccountSessionSnapshot snapshot)
	{
		Current = snapshot;
		SessionChanged?.Invoke(this, snapshot);
	}

	public static AccountSessionSnapshot SignedIn(string? pictureUrl, string subject = "sub-1")
	{
		return new AccountSessionSnapshot(AccountStatus.SignedIn,
			AccountConnectivity.Ok,
			new AccountProfile(subject, "Ada Lovelace", pictureUrl, null, []),
			null,
			null,
			null);
	}
}
