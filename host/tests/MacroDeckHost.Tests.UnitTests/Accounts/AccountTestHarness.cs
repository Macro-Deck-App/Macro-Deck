using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Infrastructure.Accounts;
using MacroDeckHost.Tests.UnitTests.Auth;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

internal sealed class AccountTestHarness : IAsyncDisposable
{
	private readonly List<AccountSessionService> _services = [];
	private readonly CancellationTokenSource _parked = new();

	public AccountTestHarness()
	{
		Time = new ManualTimeProvider();
		Identity = new FakeAccountIdentityClient(Time);
		Store = new FakeAccountCredentialStore();
		Floor = new FakeAccountSuspensionFloor();
		Persister = new AccountTokenPersister(Store, Log.Logger);
		// Parked like DelayHandler below: a session-service test must not have a device authorization poll
		// spinning behind it.
		SignInDelayHandler = (_, ct) => Task.Delay(Timeout.Infinite,
			CancellationTokenSource.CreateLinkedTokenSource(ct, _parked.Token).Token);
		Flow = new AccountSignInFlow(Identity,
			CreateVerifier(Identity, Time),
			Time,
			Log.Logger,
			(span, ct) => SignInDelayHandler(span, ct));

		// Parked by default: a test that cares about the retry schedule replaces this, everything else must
		// not have a backoff loop spinning behind it.
		DelayHandler = (_, ct) => Task.Delay(Timeout.Infinite,
			CancellationTokenSource
				.CreateLinkedTokenSource(ct, _parked.Token)
				.Token);

		Service = CreateService();
	}

	public ManualTimeProvider Time { get; }

	public FakeAccountIdentityClient Identity { get; }

	public FakeAccountCredentialStore Store { get; }

	public FakeAccountSuspensionFloor Floor { get; }

	public AccountTokenPersister Persister { get; }

	public AccountSignInFlow Flow { get; }

	public AccountSessionService Service { get; }

	public List<TimeSpan> Delays { get; } = [];

	public Func<TimeSpan, CancellationToken, Task> DelayHandler { get; set; }

	public Func<TimeSpan, CancellationToken, Task> SignInDelayHandler { get; set; }

	public static AccountIdTokenVerifier CreateVerifier(FakeAccountIdentityClient identity, TimeProvider time)
	{
		return new AccountIdTokenVerifier(new AccountSigningKeys(identity, time, Log.Logger),
			AccountEndpoints.Production,
			time);
	}

	public AccountSessionService CreateService()
	{
		var service = new AccountSessionService(Identity,
			CreateVerifier(Identity, Time),
			Store,
			Persister,
			Flow,
			Floor,
			Time,
			Log.Logger,
			(span, ct) => DelayHandler(span, ct),
			span => span);

		_services.Add(service);
		return service;
	}

	public async ValueTask DisposeAsync()
	{
		await _parked.CancelAsync();
		Identity.StallGate.TrySetResult();

		foreach (var service in _services)
		{
			await service.DisposeAsync();
		}

		await Flow.DisposeAsync();
		_parked.Dispose();
	}

	public static Task WaitUntil(Func<Task<bool>> condition, string because)
	{
		return WaitUntilCore(condition, because);
	}

	public static Task WaitUntil(Func<bool> condition, string because)
	{
		return WaitUntilCore(() => Task.FromResult(condition()), because);
	}

	private static async Task WaitUntilCore(Func<Task<bool>> condition, string because)
	{
		var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
		while (DateTime.UtcNow < deadline)
		{
			if (await condition())
			{
				return;
			}

			await Task.Delay(10);
		}

		Assert.Fail(because);
	}
}
