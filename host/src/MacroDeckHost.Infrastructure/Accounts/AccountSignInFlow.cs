using MacroDeckHost.Application.Accounts;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Accounts;

public enum AccountSignInResult
{
	Completed,
	Cancelled,
	Expired,
	Denied,
	Unreachable,
	Failed
}

public sealed record AccountSignInOutcome(
	AccountSignInResult Result,
	AccountTokenResponse? Tokens,
	AccountIdTokenClaims? Claims,
	string? Message)
{
	public static readonly AccountSignInOutcome Cancelled = new(AccountSignInResult.Cancelled, null, null, null);
}

public sealed record AccountSignInAttempt(AccountSignInStart Start, Task<AccountSignInOutcome> Outcome);

/// <summary>
/// Signs in with the device code grant (RFC 8628). It carries no redirect URI, which is what lets the
/// user approve on whichever machine is showing the UI - the loopback callback it replaced could only
/// ever resolve to the host itself.
/// </summary>
public sealed class AccountSignInFlow : IAccountSignInFlow, IAsyncDisposable
{
	internal static readonly TimeSpan SlowDownStep = TimeSpan.FromSeconds(5);

	// The poll survives a blip, but not an outage: past this the attempt ends instead of holding the UI
	// in "signing in" for the full quarter hour the code is valid.
	private const int TransientFailureBudget = 5;

	private readonly IAccountIdentityClient _identityClient;
	private readonly AccountIdTokenVerifier _idTokenVerifier;
	private readonly TimeProvider _timeProvider;
	private readonly Func<TimeSpan, CancellationToken, Task> _delay;
	private readonly ILogger _logger;
	private readonly SemaphoreSlim _gate = new(1, 1);

	private Attempt? _attempt;

	public AccountSignInFlow(
		IAccountIdentityClient identityClient,
		AccountIdTokenVerifier idTokenVerifier,
		TimeProvider timeProvider,
		ILogger logger,
		Func<TimeSpan, CancellationToken, Task>? delay = null)
	{
		_identityClient = identityClient;
		_idTokenVerifier = idTokenVerifier;
		_timeProvider = timeProvider;
		_logger = logger.ForContext<AccountSignInFlow>();
		_delay = delay ?? ((span, ct) => Task.Delay(span, ct));
	}

	public async Task<AccountSignInStart> Begin(CancellationToken cancellationToken = default)
	{
		return (await BeginAttempt(cancellationToken)).Start;
	}

	public async Task<AccountSignInAttempt> BeginAttempt(CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken);
		try
		{
			if (_attempt is { Completion.Task.IsCompleted: false } pending)
			{
				return pending.Handle;
			}

			await ReleaseCurrent();

			// First, so that nobody confirms a sign-in whose id token could not be verified afterwards.
			await _idTokenVerifier.EnsureKeys(cancellationToken);

			var authorization = await _identityClient.RequestDeviceAuthorization(cancellationToken);
			var attempt = new Attempt(authorization,
				new AccountSignInStart(authorization.VerificationUri,
					authorization.VerificationUriComplete,
					authorization.UserCode,
					_timeProvider.GetUtcNow() + authorization.ExpiresIn));

			attempt.Poll = Task.Run(() => Poll(attempt), CancellationToken.None);

			_attempt = attempt;
			return attempt.Handle;
		}
		finally
		{
			_gate.Release();
		}
	}

	public async Task Cancel(CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken);
		try
		{
			_attempt?.Completion.TrySetResult(AccountSignInOutcome.Cancelled);
			await ReleaseCurrent();
		}
		finally
		{
			_gate.Release();
		}
	}

	public async Task Release(AccountSignInAttempt finished, CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken);
		try
		{
			if (ReferenceEquals(_attempt?.Handle, finished))
			{
				await ReleaseCurrent();
			}
		}
		finally
		{
			_gate.Release();
		}
	}

	public async ValueTask DisposeAsync()
	{
		await Cancel(CancellationToken.None);
		_gate.Dispose();
	}

	private async Task Poll(Attempt attempt)
	{
		var cancellationToken = attempt.Cancellation.Token;
		var interval = attempt.Authorization.Interval > TimeSpan.Zero
			? attempt.Authorization.Interval
			: SlowDownStep;
		var transientFailures = 0;

		while (!cancellationToken.IsCancellationRequested)
		{
			try
			{
				await _delay(interval, cancellationToken);
			}
			catch (OperationCanceledException)
			{
				return;
			}

			if (_timeProvider.GetUtcNow() >= attempt.Start.ExpiresAtUtc)
			{
				Finish(attempt,
					AccountSignInResult.Expired,
					"The device authorization expired before it was confirmed.");
				return;
			}

			AccountDevicePollResult poll;
			try
			{
				poll = await _identityClient.PollDeviceToken(attempt.Authorization.DeviceCode, cancellationToken);
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				return;
			}
			catch (Exception ex)
			{
				if (++transientFailures > TransientFailureBudget)
				{
					_logger.Warning(ex, "Giving up on a Macro Deck account device authorization poll");
					Finish(attempt,
						AccountSignInResult.Unreachable,
						"The Macro Deck account service could not be reached while polling the device authorization.");
					return;
				}

				_logger.Debug(ex, "A Macro Deck account device authorization poll failed");
				continue;
			}

			transientFailures = 0;

			switch (poll.Status)
			{
				case AccountDevicePollStatus.Success when poll.Tokens is not null:
					await Complete(attempt, poll.Tokens, cancellationToken);
					return;

				case AccountDevicePollStatus.Denied:
					Finish(attempt, AccountSignInResult.Denied, "The user declined the device authorization.");
					return;

				case AccountDevicePollStatus.Expired:
					Finish(attempt,
						AccountSignInResult.Expired,
						"The device authorization expired before it was confirmed.");
					return;

				case AccountDevicePollStatus.SlowDown:
					interval += SlowDownStep;
					break;

				case AccountDevicePollStatus.Success:
				case AccountDevicePollStatus.Pending:
				default:
					break;
			}
		}
	}

	private async Task Complete(
		Attempt attempt,
		AccountTokenResponse tokens,
		CancellationToken cancellationToken)
	{
		try
		{
			var claims = await _idTokenVerifier.Verify(tokens.IdToken, null, cancellationToken);
			if (!attempt.Completion.TrySetResult(new AccountSignInOutcome(AccountSignInResult.Completed,
				tokens,
				claims,
				null)))
			{
				_ = RevokeUndelivered(tokens);
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			_ = RevokeUndelivered(tokens);
		}
		catch (AccountAuthTransientException ex)
		{
			_logger.Warning(ex, "A freshly issued Macro Deck account id token could not be verified");
			Finish(attempt,
				AccountSignInResult.Unreachable,
				"The signing keys for the id token of the device authorization could not be read.");
			_ = RevokeUndelivered(tokens);
		}
		catch (Exception ex)
		{
			_logger.Warning(ex, "A freshly issued Macro Deck account id token was refused");
			Finish(attempt,
				AccountSignInResult.Failed,
				"The id token issued for the device authorization was refused.");
			_ = RevokeUndelivered(tokens);
		}
	}

	private async Task RevokeUndelivered(AccountTokenResponse tokens)
	{
		try
		{
			await _identityClient.Revoke(tokens.RefreshToken, CancellationToken.None);
		}
		catch (Exception ex)
		{
			_logger.Warning(ex, "Revoking a Macro Deck account credential nobody waited for failed");
		}
	}

	private static void Finish(Attempt attempt, AccountSignInResult result, string message)
	{
		attempt.Completion.TrySetResult(new AccountSignInOutcome(result, null, null, message));
	}

	private async Task ReleaseCurrent()
	{
		var attempt = _attempt;
		_attempt = null;

		if (attempt is null)
		{
			return;
		}

		attempt.Completion.TrySetResult(AccountSignInOutcome.Cancelled);
		await attempt.Cancellation.CancelAsync();

		// Awaited before the source is disposed, and safe to await under the gate because the poll loop
		// never takes it.
		if (attempt.Poll is { } poll)
		{
			try
			{
				await poll;
			}
			catch (OperationCanceledException)
			{
			}
		}

		attempt.Cancellation.Dispose();
	}

	private sealed class Attempt
	{
		public Attempt(AccountDeviceAuthorization authorization, AccountSignInStart start)
		{
			Authorization = authorization;
			Start = start;
			Handle = new AccountSignInAttempt(start, Completion.Task);
		}

		public AccountDeviceAuthorization Authorization { get; }

		public AccountSignInStart Start { get; }

		public AccountSignInAttempt Handle { get; }

		public CancellationTokenSource Cancellation { get; } = new();

		public Task? Poll { get; set; }

		public TaskCompletionSource<AccountSignInOutcome> Completion { get; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);
	}
}
