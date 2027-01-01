using MacroDeck.Sdk.Logging;
using MacroDeckHost.Application.Connect;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Connect;

public sealed class ConnectSessionService : IConnectSessionService, IAsyncDisposable
{
	// The margin has to stay well under half of the shortest access token lifetime, or every token would be
	// refreshed at its halfway point and double the rotation rate.
	internal static readonly TimeSpan RefreshMargin = TimeSpan.FromMinutes(1);

	// A restart must not burn a refresh-token rotation for nothing. A credential younger than this is
	// published from cache and left alone until something actually needs a token.
	internal static readonly TimeSpan ColdStartRefreshAge = TimeSpan.FromHours(12);

	internal static readonly TimeSpan SuspensionRetryFloor = TimeSpan.FromMinutes(5);

	internal static readonly TimeSpan[] BackoffSchedule =
	[
		TimeSpan.FromSeconds(2),
		TimeSpan.FromSeconds(15),
		TimeSpan.FromSeconds(45),
		TimeSpan.FromMinutes(2),
		TimeSpan.FromMinutes(5),
		TimeSpan.FromMinutes(15),
		TimeSpan.FromMinutes(30)
	];

	private static readonly TimeSpan _persistenceBudget = TimeSpan.FromSeconds(15);

	private static readonly RefreshOutcome _signedOutOutcome =
		new(RefreshResult.Rejected, null, "No Macro Deck Connect account is signed in.");

	private readonly IConnectIdentityClient _identityClient;
	private readonly ConnectEndpoints _endpoints;
	private readonly IConnectCredentialStore _store;
	private readonly ConnectTokenPersister _persister;
	private readonly ConnectSignInFlow _signInFlow;
	private readonly IConnectSuspensionFloor _suspensionFloor;
	private readonly TimeProvider _timeProvider;
	private readonly Func<TimeSpan, CancellationToken, Task> _delay;
	private readonly Func<TimeSpan, TimeSpan> _jitter;
	private readonly ILogger _logger;

	private readonly FailureEpisodeTracker _failures;
	private readonly Lock _sync = new();
	private readonly CancellationTokenSource _lifetime = new();
	private readonly SemaphoreSlim _starting = new(1, 1);
	private readonly List<ConnectCredential> _replaced = [];

	// Read once, while the source is certainly alive: the token keeps working after the source is
	// disposed, whereas CancellationTokenSource.Token throws.
	private readonly CancellationToken _lifetimeToken;

	private ConnectSessionSnapshot _snapshot = ConnectSessionSnapshot.SignedOut;
	private ConnectCredential? _credential;
	private string? _accessToken;
	private DateTimeOffset _accessTokenRefreshAt = DateTimeOffset.MinValue;
	private Task<RefreshOutcome>? _refresh;
	private Task? _retryLoop;
	private ConnectSignInAttempt? _lastAttempt;
	private PendingSignIn? _signIn;
	private Task _signInObserver = Task.CompletedTask;
	private TimeSpan? _retryAfter;
	private bool _frozen;
	private bool _disposed;

	public ConnectSessionService(
		IConnectIdentityClient identityClient,
		ConnectEndpoints endpoints,
		IConnectCredentialStore store,
		ConnectTokenPersister persister,
		ConnectSignInFlow signInFlow,
		IConnectSuspensionFloor suspensionFloor,
		TimeProvider timeProvider,
		ILogger logger,
		Func<TimeSpan, CancellationToken, Task>? delay = null,
		Func<TimeSpan, TimeSpan>? jitter = null)
	{
		_identityClient = identityClient;
		_endpoints = endpoints;
		_store = store;
		_persister = persister;
		_signInFlow = signInFlow;
		_suspensionFloor = suspensionFloor;
		_timeProvider = timeProvider;
		_logger = logger.ForContext<ConnectSessionService>();
		_delay = delay ?? ((span, ct) => Task.Delay(span, ct));
		_jitter = jitter ?? DefaultJitter;
		_failures = new FailureEpisodeTracker(time: timeProvider);
		_lifetimeToken = _lifetime.Token;
	}

	public event EventHandler<ConnectSessionSnapshot>? SessionChanged;

	public ConnectSessionSnapshot Current
	{
		get
		{
			lock (_sync)
			{
				return _snapshot;
			}
		}
	}

	public async Task Initialize(CancellationToken cancellationToken = default)
	{
		var credential = await _store.Load(cancellationToken);
		if (credential is null)
		{
			Publish(ConnectSessionSnapshot.SignedOut);
			return;
		}

		lock (_sync)
		{
			_credential = credential;
		}

		Publish(new ConnectSessionSnapshot(ConnectAccountStatus.SignedIn,
			ConnectConnectivity.Ok,
			new ConnectAccount(credential.Subject,
				credential.CachedDisplayName ?? credential.Subject,
				credential.CachedPictureUrl,
				null,
				[]),
			null,
			null,
			null));

		if (_timeProvider.GetUtcNow() - credential.IssuedAtUtc >= ColdStartRefreshAge
			&& await SuspensionRetryDue(cancellationToken))
		{
			_ = Task.Run(() => KeepAlive(_lifetimeToken), CancellationToken.None);
		}
	}

	public async Task<ConnectSignInStart> StartSignIn(CancellationToken cancellationToken = default)
	{
		await _starting.WaitAsync(cancellationToken);
		try
		{
			var attempt = await _signInFlow.BeginAttempt(cancellationToken);
			Observe(attempt);

			return attempt.Start;
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			// Requesting the device authorization is a network call, so unlike the loopback flow this can
			// fail before there is anything to show. Published rather than only thrown: the caller's request
			// fails, but every client learns why instead of watching the button do nothing.
			_logger.Warning(ex, "Could not start a Macro Deck Connect sign-in");
			PublishStartFailure();

			throw;
		}
		finally
		{
			_starting.Release();
		}
	}

	private void PublishStartFailure()
	{
		bool changed;
		ConnectSessionSnapshot next;
		lock (_sync)
		{
			next = HeldSession with { SignInFailure = ConnectSignInFailure.Unreachable, Message = null };
			changed = SwapSession(next);
		}

		Notify(changed, next);
	}

	public Task CancelSignIn(CancellationToken cancellationToken = default)
	{
		return _signInFlow.Cancel(cancellationToken);
	}

	public async Task SignOut(CancellationToken cancellationToken = default)
	{
		List<ConnectCredential> ended;
		Task<bool> clearing;
		lock (_sync)
		{
			ended = [.. _replaced];
			_replaced.Clear();
			if (_credential is { } credential)
			{
				ended.Add(credential);
			}

			_credential = null;
			_signIn = null;
			_accessToken = null;
			_accessTokenRefreshAt = DateTimeOffset.MinValue;
			_refresh = null;
			_frozen = false;
			_retryAfter = null;
			// Queued where the session ends: every save enqueued for it lands first, and a refresh that
			// finishes later finds itself superseded and enqueues nothing.
			clearing = _persister.EnqueueClearAndWaitAsync();
		}

		// Nothing here runs on the caller's token: a caller that walks away must not leave anything valid.
		await _signInFlow.Cancel(CancellationToken.None);

		// There is no end-session endpoint for this client; revoking the refresh token is the whole
		// server-side sign-out.
		foreach (var credential in ended)
		{
			await Revoke(credential);
		}

		await AwaitRemoval(clearing);

		var changed = false;
		lock (_sync)
		{
			// A sign-in started while the revocation was running is what the clients see by now.
			if (_credential is null && _signIn is null)
			{
				changed = SwapSnapshot(ConnectSessionSnapshot.SignedOut);
			}
		}

		Notify(changed, ConnectSessionSnapshot.SignedOut);
	}

	public async Task<string> GetAccessToken(CancellationToken cancellationToken = default)
	{
		var snapshot = Current;

		switch (snapshot.Status)
		{
			case ConnectAccountStatus.ReauthenticationRequired:
				throw new ConnectAuthRejectedException(snapshot.Message
					?? "Macro Deck Connect requires a new sign-in.");
			case ConnectAccountStatus.Suspended when !await SuspensionRetryDue(cancellationToken):
				throw new ConnectAccountSuspendedException(snapshot.Message ?? "This account has been suspended.");
			case ConnectAccountStatus.SignedOut or ConnectAccountStatus.SigningIn:
				throw new ConnectAuthRejectedException("No Macro Deck Connect account is signed in.");
		}

		lock (_sync)
		{
			if (_accessToken is { Length: > 0 } cached && _timeProvider.GetUtcNow() < _accessTokenRefreshAt)
			{
				return cached;
			}
		}

		var outcome = await EnsureRefreshed(cancellationToken);

		return outcome.Result switch
		{
			RefreshResult.Success => outcome.AccessToken!,
			RefreshResult.Rejected => throw new ConnectAuthRejectedException(outcome.Message),
			RefreshResult.Suspended => throw new ConnectAccountSuspendedException(outcome.Message),
			_ => throw new ConnectAuthTransientException(outcome.Message)
		};
	}

	public async ValueTask DisposeAsync()
	{
		lock (_sync)
		{
			if (_disposed)
			{
				return;
			}

			_disposed = true;
		}

		await CompleteAsync();
		_lifetime.Dispose();
	}

	/// <summary>
	/// Cancels the service's own lifetime and waits for its background work and any queued credential
	/// write to finish. Safe to call repeatedly and after disposal.
	/// </summary>
	public async Task CompleteAsync()
	{
		if (!_lifetimeToken.IsCancellationRequested)
		{
			try
			{
				await _lifetime.CancelAsync();
			}
			catch (ObjectDisposedException)
			{
				// The container tracks this service once per registration and so disposes it more than once;
				// a lifetime that is already gone has already cancelled everything this call would cancel.
			}
		}

		Task? loop;
		Task observer;
		lock (_sync)
		{
			loop = _retryLoop;
			observer = _signInObserver;
		}

		// A sign-in that was just approved has to reach the persister before it stops accepting.
		await observer.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

		if (loop is not null)
		{
			try
			{
				await loop;
			}
			catch (OperationCanceledException)
			{
			}
		}

		await _persister.CompleteAsync();
	}

	/// <summary>
	/// Forces one refresh attempt, sliding the refresh token's idle window even when nothing else would have asked for
	/// a token. Never throws: a keep-alive failure is already reflected in the published snapshot.
	/// </summary>
	internal async Task KeepAlive(CancellationToken cancellationToken)
	{
		var snapshot = Current;
		if (snapshot.Status is ConnectAccountStatus.SignedOut
			or ConnectAccountStatus.SigningIn
			or ConnectAccountStatus.ReauthenticationRequired)
		{
			return;
		}

		if (snapshot.Status is ConnectAccountStatus.Suspended && !await SuspensionRetryDue(cancellationToken))
		{
			return;
		}

		await EnsureRefreshed(cancellationToken);
	}

	private void Observe(ConnectSignInAttempt attempt)
	{
		bool changed;
		ConnectSessionSnapshot next;
		lock (_sync)
		{
			if (ReferenceEquals(_lastAttempt, attempt))
			{
				return;
			}

			_lastAttempt = attempt;
			var pending = new PendingSignIn(attempt, HeldSession);
			next = pending.Session with
			{
				Status = ConnectAccountStatus.SigningIn,
				Connectivity = ConnectConnectivity.Ok,
				Message = null,
				SignInFailure = null
			};
			_signIn = pending;
			changed = SwapSnapshot(next);
			_signInObserver = Task.WhenAll(_signInObserver,
				Task.Run(() => ObserveSignIn(pending), CancellationToken.None));
		}

		Notify(changed, next);
	}

	private async Task ObserveSignIn(PendingSignIn pending)
	{
		ConnectSignInOutcome outcome;
		try
		{
			outcome = await pending.Attempt.Outcome.WaitAsync(_lifetimeToken);
		}
		catch (OperationCanceledException)
		{
			// Ending the attempt settles its outcome. Tokens that arrived just before are stored, not lost.
			await _signInFlow.Cancel(CancellationToken.None);
			outcome = await pending.Attempt.Outcome;
			if (outcome.Result is not ConnectSignInResult.Completed)
			{
				return;
			}
		}

		if (outcome.Result is ConnectSignInResult.Completed)
		{
			await CompleteSignIn(pending, outcome.Tokens!, outcome.Claims!);
		}
		else
		{
			EndFailedSignIn(pending, outcome);
		}

		await _signInFlow.Release(pending.Attempt, _lifetimeToken);
	}

	private void EndFailedSignIn(PendingSignIn pending, ConnectSignInOutcome outcome)
	{
		if (outcome.Result is not ConnectSignInResult.Cancelled)
		{
			// The outcome's own message is diagnostic English; clients are told which kind of failure it
			// was and render that themselves.
			_logger.Information("A Macro Deck Connect sign-in ended as {Result}: {Reason}",
				outcome.Result,
				outcome.Message);
		}

		bool changed;
		ConnectSessionSnapshot next;
		lock (_sync)
		{
			if (!ReferenceEquals(_signIn, pending))
			{
				return;
			}

			_signIn = null;
			next = (_credential is null ? ConnectSessionSnapshot.SignedOut : pending.Session) with
			{
				SignInFailure = outcome.Result switch
				{
					ConnectSignInResult.Cancelled => null,
					ConnectSignInResult.Denied => ConnectSignInFailure.Denied,
					ConnectSignInResult.Expired => ConnectSignInFailure.Expired,
					ConnectSignInResult.Unreachable => ConnectSignInFailure.Unreachable,
					_ => ConnectSignInFailure.Failed
				}
			};
			changed = SwapSnapshot(next);
		}

		Notify(changed, next);
	}

	private async Task CompleteSignIn(PendingSignIn pending, ConnectTokenResponse tokens, ConnectIdTokenClaims claims)
	{
		var now = _timeProvider.GetUtcNow();
		var credential = new ConnectCredential(tokens.RefreshToken,
			claims.Subject,
			claims.DisplayName,
			claims.PictureUrl,
			now);

		Task<bool>? persisting = null;
		List<ConnectCredential> replaced = [];
		lock (_sync)
		{
			if (ReferenceEquals(_signIn, pending))
			{
				if (_credential is not null)
				{
					_replaced.Add(_credential);
				}

				_credential = credential;
				_accessToken = tokens.AccessToken;
				_accessTokenRefreshAt = now + tokens.ExpiresIn - RefreshMargin;
				_refresh = null;
				_frozen = false;
				_retryAfter = null;
				pending.Session = new ConnectSessionSnapshot(ConnectAccountStatus.SignedIn,
					ConnectConnectivity.Ok,
					ToAccount(claims),
					null,
					now,
					null);
				persisting = _persister.EnqueueAndWaitAsync(credential);
				replaced = [.. _replaced];
			}
		}

		if (persisting is null)
		{
			await Revoke(credential);
			return;
		}

		await AwaitDurability(persisting);

		var changed = false;
		ConnectSessionSnapshot next;
		lock (_sync)
		{
			next = pending.Session;
			if (ReferenceEquals(_signIn, pending))
			{
				_signIn = null;
				changed = SwapSnapshot(next);
			}
		}

		Notify(changed, next);
		await RevokeReplaced(replaced, persisting);
	}

	// Only once the store no longer holds them: after a failed write a restart still needs the old credential,
	// and a credential stays listed until a later write finds it revocable.
	private async Task RevokeReplaced(List<ConnectCredential> replaced, Task<bool> written)
	{
		if (!await written)
		{
			return;
		}

		foreach (var credential in replaced)
		{
			bool listed;
			lock (_sync)
			{
				listed = _replaced.Remove(credential);
			}

			if (listed && !await Revoke(credential))
			{
				lock (_sync)
				{
					_replaced.Add(credential);
				}
			}
		}
	}

	private async Task<bool> Revoke(ConnectCredential credential)
	{
		try
		{
			await _identityClient.Revoke(credential.RefreshToken, _lifetimeToken);
			return true;
		}
		catch (Exception ex)
		{
			_logger.Warning(ex, "Revoking a Macro Deck Connect credential that is no longer used failed");
			return false;
		}
	}

	private Task<RefreshOutcome> EnsureRefreshed(CancellationToken cancellationToken)
	{
		Task<RefreshOutcome> shared;
		lock (_sync)
		{
			if (_refresh is { IsCompleted: true })
			{
				_refresh = null;
			}

			if (_refresh is null)
			{
				if (_credential is not { } credential)
				{
					return Task.FromResult(new RefreshOutcome(RefreshResult.Rejected,
						null,
						"No Macro Deck Connect account is signed in."));
				}

				// The shared refresh runs on the service's own lifetime, never on a caller's token: one
				// caller walking away must not cancel a rotation every other caller is waiting on.
				_refresh = RefreshCore(credential, _lifetimeToken);
			}

			shared = _refresh;
		}

		return shared.WaitAsync(cancellationToken);
	}

	private async Task<RefreshOutcome> RefreshCore(ConnectCredential observed, CancellationToken cancellationToken)
	{
		await Task.Yield();
		var owner = observed;

		try
		{
			var response = await _identityClient.Refresh(observed.RefreshToken, cancellationToken);
			var claims = ConnectIdTokenReader.Read(response.IdToken, _endpoints, null, _timeProvider);
			var now = _timeProvider.GetUtcNow();
			var rotated = new ConnectCredential(response.RefreshToken,
				claims.Subject,
				claims.DisplayName,
				claims.PictureUrl,
				now);

			Task<bool>? persisting = null;
			List<ConnectCredential> replaced = [];
			lock (_sync)
			{
				if (ReferenceEquals(_credential, observed))
				{
					_credential = rotated;
					_accessToken = response.AccessToken;
					_accessTokenRefreshAt = now + response.ExpiresIn - RefreshMargin;
					_retryAfter = null;
					persisting = _persister.EnqueueAndWaitAsync(rotated);
					replaced = [.. _replaced];
					owner = rotated;
				}
			}

			if (persisting is null)
			{
				// The session it belongs to ended meanwhile, and whoever ended it only knew the token this
				// refresh presented.
				await Revoke(rotated);
				return _signedOutOutcome;
			}

			_ = RevokeReplaced(replaced, persisting);

			// The rotated token has to be durable before the access token it came with is handed out: a
			// crash in between would leave the host holding a token whose predecessor is already redeemed.
			await AwaitDurability(persisting);

			var signedIn = new ConnectSessionSnapshot(ConnectAccountStatus.SignedIn,
				ConnectConnectivity.Ok,
				ToAccount(claims),
				null,
				now,
				null);

			bool changed;
			lock (_sync)
			{
				if (!ReferenceEquals(_credential, rotated))
				{
					return _signedOutOutcome;
				}

				changed = SwapSession(signedIn);
			}

			if (_failures.RecordSuccess() is { } episode)
			{
				_logger.Information(
					"Macro Deck Connect recovered after {Duration} ({Failures} failed refresh attempts)",
					episode.Duration,
					episode.Failures);
			}

			Notify(changed, signedIn);

			return new RefreshOutcome(RefreshResult.Success, response.AccessToken, string.Empty);
		}
		catch (ConnectAuthRejectedException ex)
		{
			return await OnRejected(owner, ex)
				? new RefreshOutcome(RefreshResult.Rejected, null, ex.Message)
				: _signedOutOutcome;
		}
		catch (ConnectAccountSuspendedException ex)
		{
			return await OnSuspended(owner, ex)
				? new RefreshOutcome(RefreshResult.Suspended, null, ex.Message)
				: _signedOutOutcome;
		}
		catch (Exception ex)
		{
			return OnTransient(owner, ex)
				? new RefreshOutcome(RefreshResult.Transient, null, ex.Message)
				: _signedOutOutcome;
		}
	}

	private async Task<bool> OnRejected(ConnectCredential owner, ConnectAuthRejectedException ex)
	{
		ConnectSessionSnapshot next;
		bool changed;
		Task<bool> clearing;
		List<ConnectCredential> replaced;
		lock (_sync)
		{
			if (!ReferenceEquals(_credential, owner))
			{
				return false;
			}

			_credential = null;
			_accessToken = null;
			_accessTokenRefreshAt = DateTimeOffset.MinValue;
			_frozen = true;
			clearing = _persister.EnqueueClearAndWaitAsync();
			replaced = [.. _replaced];

			next = HeldSession with
			{
				Status = ConnectAccountStatus.ReauthenticationRequired,
				Connectivity = ConnectConnectivity.Ok,
				OfflineSince = null,
				Message = ex.Message
			};
			changed = SwapSession(next);
		}

		Notify(changed, next);
		_failures.RecordSuccess();
		_logger.Warning(ex, "Macro Deck Connect rejected the stored credential; a new sign-in is required");

		_ = RevokeReplaced(replaced, clearing);
		await AwaitRemoval(clearing);
		return true;
	}

	private async Task<bool> OnSuspended(ConnectCredential owner, ConnectAccountSuspendedException ex)
	{
		// A suspension does not revoke the authorization, so the credential is kept and nothing retries
		// automatically: the account recovers by itself once the suspension is lifted, and the persisted
		// floor is what stops a crash loop from hammering the token endpoint until then.
		ConnectSessionSnapshot next;
		bool changed;
		lock (_sync)
		{
			if (!ReferenceEquals(_credential, owner))
			{
				return false;
			}

			_accessToken = null;
			_accessTokenRefreshAt = DateTimeOffset.MinValue;
			_frozen = true;

			next = HeldSession with
			{
				Status = ConnectAccountStatus.Suspended,
				Connectivity = ConnectConnectivity.Ok,
				OfflineSince = null,
				Message = ex.Message
			};
			changed = SwapSession(next);
		}

		Notify(changed, next);
		_failures.RecordSuccess();
		await _suspensionFloor.Write(_timeProvider.GetUtcNow() + SuspensionRetryFloor, CancellationToken.None);

		return true;
	}

	private bool OnTransient(ConnectCredential owner, Exception ex)
	{
		var now = _timeProvider.GetUtcNow();

		ConnectSessionSnapshot next;
		bool changed;
		lock (_sync)
		{
			if (!ReferenceEquals(_credential, owner))
			{
				return false;
			}

			_retryAfter = ex is ConnectAuthTransientException { RetryAfter: { } retryAfter } ? retryAfter : null;

			next = HeldSession with
			{
				Connectivity = ConnectConnectivity.Offline, OfflineSince = HeldSession.OfflineSince ?? now,
				Message = null
			};
			changed = SwapSession(next);
		}

		var signal = _failures.RecordFailure(ex.Message);
		switch (signal.Kind)
		{
			case FailureEpisodeSignalKind.Onset:
				_logger.Warning(ex, "Macro Deck Connect is unreachable; keeping the session and retrying");
				break;
			case FailureEpisodeSignalKind.SummaryDue:
				_logger.Information(
					"Macro Deck Connect still unreachable after {Duration} ({Failures} attempts; last: {LastError})",
					signal.Duration,
					signal.ConsecutiveFailures,
					signal.LastError);
				break;
			default:
				_logger.Debug(ex, "A Macro Deck Connect refresh attempt failed");
				break;
		}

		Notify(changed, next);
		StartRetryLoop();
		return true;
	}

	private void StartRetryLoop()
	{
		lock (_sync)
		{
			if (_frozen || _lifetimeToken.IsCancellationRequested || _retryLoop is { IsCompleted: false })
			{
				return;
			}

			_retryLoop = Task.Run(() => RetryLoop(_lifetimeToken), CancellationToken.None);
		}
	}

	private async Task RetryLoop(CancellationToken cancellationToken)
	{
		var attempt = 0;

		while (!cancellationToken.IsCancellationRequested)
		{
			var scheduled = _jitter(BackoffSchedule[Math.Min(attempt, BackoffSchedule.Length - 1)]);

			TimeSpan? requested;
			lock (_sync)
			{
				requested = _retryAfter;
			}

			// A rate limit's Retry-After is a floor, never a ceiling: the schedule may back off further but
			// must never come back sooner than the server asked for.
			if (requested is { } after && after > scheduled)
			{
				scheduled = after;
			}

			try
			{
				await _delay(scheduled, cancellationToken);
			}
			catch (OperationCanceledException)
			{
				return;
			}

			attempt++;

			var outcome = await EnsureRefreshedForRetry(cancellationToken);
			if (outcome.Result is not RefreshResult.Transient)
			{
				return;
			}
		}
	}

	private async Task<RefreshOutcome> EnsureRefreshedForRetry(CancellationToken cancellationToken)
	{
		try
		{
			return await EnsureRefreshed(cancellationToken);
		}
		catch (OperationCanceledException)
		{
			return new RefreshOutcome(RefreshResult.Rejected, null, "shutting down");
		}
	}

	private async Task AwaitDurability(Task<bool> persisting)
	{
		switch (await WithinBudget(persisting))
		{
			case false:
				_logger.Error("The rotated Macro Deck Connect credential could not be stored durably");
				break;
			case null:
				// The write is never abandoned or cancelled - only this caller stops waiting for it. Dropping a
				// rotation mid-write is what loses a refresh token permanently.
				_logger.Error("The rotated Macro Deck Connect credential is still being written; it stays queued");
				break;
		}
	}

	private async Task AwaitRemoval(Task<bool> clearing)
	{
		if (await WithinBudget(clearing) is null)
		{
			_logger.Error("The stored Macro Deck Connect credential is still being removed; the removal stays queued");
		}
	}

	private async Task<bool?> WithinBudget(Task<bool> write)
	{
		try
		{
			return await write.WaitAsync(_persistenceBudget, _timeProvider, CancellationToken.None);
		}
		catch (TimeoutException)
		{
			return null;
		}
	}

	private async Task<bool> SuspensionRetryDue(CancellationToken cancellationToken)
	{
		var floor = await _suspensionFloor.Read(cancellationToken);

		return floor is null || _timeProvider.GetUtcNow() >= floor.Value;
	}

	private void Publish(ConnectSessionSnapshot next)
	{
		bool changed;
		lock (_sync)
		{
			changed = SwapSession(next);
		}

		Notify(changed, next);
	}

	private ConnectSessionSnapshot HeldSession
	{
		get
		{
			lock (_sync)
			{
				return _signIn?.Session ?? _snapshot;
			}
		}
	}

	// While a sign-in is pending the clients keep showing it; the session behind it is kept current for the
	// case that the sign-in fails.
	private bool SwapSession(ConnectSessionSnapshot next)
	{
		if (_signIn is { } pending)
		{
			pending.Session = next;
			return false;
		}

		return SwapSnapshot(next);
	}

	private bool SwapSnapshot(ConnectSessionSnapshot next)
	{
		var previous = _snapshot;
		_snapshot = next;

		// LastSuccessfulRefreshUtc moving on its own is not a transition any client reacts to; broadcasting
		// it would wake every connected UI once an hour for nothing.
		return previous.Status != next.Status
			|| previous.Connectivity != next.Connectivity
			|| previous.OfflineSince != next.OfflineSince
			|| previous.SignInFailure != next.SignInFailure
			|| !string.Equals(previous.Message, next.Message, StringComparison.Ordinal)
			|| !SameAccount(previous.Account, next.Account);
	}

	private void Notify(bool changed, ConnectSessionSnapshot next)
	{
		if (changed)
		{
			SessionChanged?.Invoke(this, next);
		}
	}

	private static bool SameAccount(ConnectAccount? left, ConnectAccount? right)
	{
		if (left is null || right is null)
		{
			return ReferenceEquals(left, right);
		}

		return string.Equals(left.Subject, right.Subject, StringComparison.Ordinal)
			&& string.Equals(left.DisplayName, right.DisplayName, StringComparison.Ordinal)
			&& string.Equals(left.PictureUrl, right.PictureUrl, StringComparison.Ordinal)
			&& string.Equals(left.CreatorUsername, right.CreatorUsername, StringComparison.Ordinal)
			&& left.Roles.SequenceEqual(right.Roles, StringComparer.Ordinal);
	}

	private static ConnectAccount ToAccount(ConnectIdTokenClaims claims)
	{
		return new ConnectAccount(claims.Subject, claims.DisplayName, claims.PictureUrl, claims.CreatorUsername, []);
	}

	private static TimeSpan DefaultJitter(TimeSpan span)
	{
		return span * (0.8 + Random.Shared.NextDouble() * 0.4);
	}

	private sealed class PendingSignIn
	{
		public PendingSignIn(ConnectSignInAttempt attempt, ConnectSessionSnapshot session)
		{
			Attempt = attempt;
			Session = session;
		}

		public ConnectSignInAttempt Attempt { get; }

		public ConnectSessionSnapshot Session { get; set; }
	}

	private enum RefreshResult
	{
		Success,
		Transient,
		Rejected,
		Suspended
	}

	private sealed record RefreshOutcome(RefreshResult Result, string? AccessToken, string Message);
}
