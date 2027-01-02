using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Infrastructure.Accounts;
using MacroDeckHost.Tests.UnitTests.Auth;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

/// <summary>
/// The device code grant from the user's point of view (issue #673): what the UI is told to show, and
/// how each answer RFC 8628 §3.5 allows ends the attempt.
/// </summary>
public class AccountSignInFlowTests
{
	private static readonly AccountDeviceAuthorization _authorization = new("device-code-1",
		"3389-5291",
		new Uri("https://auth.macro-deck.app/device"),
		new Uri("https://auth.macro-deck.app/device?user_code=3389-5291"),
		TimeSpan.FromMinutes(15),
		TimeSpan.FromSeconds(7));

	[Test]
	public async Task The_prompt_repeats_the_issuer_s_own_code_page_and_expiry()
	{
		await using var fixture = new Fixture();
		var startedAt = fixture.Time.Now;

		var start = await fixture.Flow.Begin();

		Assert.Multiple(() =>
		{
			// The complete URI is what gets opened, so the user confirms instead of typing.
			Assert.That(start.VerificationUriComplete, Is.EqualTo(_authorization.VerificationUriComplete));
			Assert.That(start.VerificationUri, Is.EqualTo(_authorization.VerificationUri));
			Assert.That(start.UserCode, Is.EqualTo("3389-5291"));
			Assert.That(start.ExpiresAtUtc, Is.EqualTo(startedAt + TimeSpan.FromMinutes(15)));
		});
	}

	[Test]
	public async Task A_second_start_while_one_is_pending_returns_the_same_code()
	{
		await using var fixture = new Fixture();
		// Without this the poll loop runs the manual clock past the expiry before the second start.
		fixture.HoldPoll = true;

		var first = await fixture.Flow.Begin();
		var second = await fixture.Flow.Begin();

		Assert.Multiple(() =>
		{
			Assert.That(second.UserCode, Is.EqualTo(first.UserCode));
			Assert.That(fixture.Identity.DeviceAuthorizationCount,
				Is.EqualTo(1),
				"a second start must not strand the code the user is already looking at");
		});
	}

	[Test]
	public async Task The_poll_waits_the_interval_the_issuer_asked_for()
	{
		await using var fixture = new Fixture();
		fixture.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Pending));
		fixture.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Success));

		var attempt = await fixture.Flow.BeginAttempt();
		await attempt.Outcome;

		Assert.That(fixture.Delays, Is.EqualTo(new[] { TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(7) }));
	}

	[Test]
	public async Task Slow_down_lengthens_the_interval_without_ending_the_attempt()
	{
		await using var fixture = new Fixture();
		fixture.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.SlowDown));
		fixture.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Success));

		var attempt = await fixture.Flow.BeginAttempt();
		var outcome = await attempt.Outcome;

		Assert.Multiple(() =>
		{
			Assert.That(outcome.Result, Is.EqualTo(AccountSignInResult.Completed));
			Assert.That(fixture.Delays,
				Is.EqualTo(new[] { TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(12) }),
				"slow_down must push the next poll out, not be ignored");
		});
	}

	[Test]
	public async Task A_declined_authorization_ends_the_attempt_instead_of_polling_on()
	{
		await using var fixture = new Fixture();
		fixture.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Denied));

		var attempt = await fixture.Flow.BeginAttempt();
		var outcome = await attempt.Outcome;

		Assert.Multiple(() =>
		{
			Assert.That(outcome.Result, Is.EqualTo(AccountSignInResult.Denied));
			Assert.That(fixture.Identity.PollCount, Is.EqualTo(1), "a declined attempt must not be retried");
		});
	}

	[Test]
	public async Task An_expired_device_code_stops_the_poll()
	{
		await using var fixture = new Fixture();
		fixture.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Expired));

		var attempt = await fixture.Flow.BeginAttempt();
		var outcome = await attempt.Outcome;

		Assert.Multiple(() =>
		{
			Assert.That(outcome.Result, Is.EqualTo(AccountSignInResult.Expired));
			Assert.That(fixture.Identity.PollCount, Is.EqualTo(1));
		});
	}

	[Test]
	public async Task An_attempt_nobody_confirms_expires_at_the_advertised_time()
	{
		await using var fixture = new Fixture();

		var attempt = await fixture.Flow.BeginAttempt();
		var outcome = await attempt.Outcome;

		Assert.Multiple(() =>
		{
			Assert.That(outcome.Result, Is.EqualTo(AccountSignInResult.Expired));
			Assert.That(fixture.Time.Now, Is.GreaterThanOrEqualTo(attempt.Start.ExpiresAtUtc));
		});
	}

	[Test]
	public async Task A_confirmed_authorization_publishes_the_id_token_identity()
	{
		await using var fixture = new Fixture();
		fixture.Identity.DisplayName = "Ada Lovelace";
		fixture.Identity.Picture = "https://auth.macro-deck.app/assets/v1/org-1/users/user-1/avatar";
		fixture.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Success));

		var attempt = await fixture.Flow.BeginAttempt();
		var outcome = await attempt.Outcome;

		Assert.Multiple(() =>
		{
			Assert.That(outcome.Result, Is.EqualTo(AccountSignInResult.Completed));
			Assert.That(outcome.Claims!.DisplayName, Is.EqualTo("Ada Lovelace"));
			Assert.That(outcome.Claims.PictureUrl,
				Is.EqualTo("https://auth.macro-deck.app/assets/v1/org-1/users/user-1/avatar"));
			Assert.That(outcome.Tokens!.RefreshToken, Is.Not.Empty);
		});
	}

	[Test]
	public async Task An_unreachable_issuer_ends_the_attempt_rather_than_polling_forever()
	{
		await using var fixture = new Fixture();
		fixture.Identity.PollFailure =
			new AccountAuthTransientException("The Macro Deck account service could not be reached.");

		var attempt = await fixture.Flow.BeginAttempt();
		var outcome = await attempt.Outcome;

		Assert.Multiple(() =>
		{
			Assert.That(outcome.Result, Is.EqualTo(AccountSignInResult.Unreachable));
			Assert.That(fixture.Identity.PollCount, Is.LessThan(20));
		});
	}

	[Test]
	public async Task Cancelling_stops_the_poll()
	{
		await using var fixture = new Fixture();
		var polling = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var answered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		fixture.Identity.BeforePollAnswer = () =>
		{
			polling.TrySetResult();
			return answered.Task;
		};

		var attempt = await fixture.Flow.BeginAttempt();
		await polling.Task;
		var cancelling = fixture.Flow.Cancel();
		answered.SetResult();
		await cancelling;
		var polledWhenCancelled = fixture.Identity.PollCount;

		var outcome = await attempt.Outcome;
		await Task.Delay(50);

		Assert.Multiple(() =>
		{
			Assert.That(outcome.Result, Is.EqualTo(AccountSignInResult.Cancelled));
			Assert.That(fixture.Identity.PollCount, Is.EqualTo(polledWhenCancelled));
		});
	}

	[Test]
	public async Task Tokens_that_arrive_after_the_attempt_was_cancelled_are_revoked()
	{
		await using var fixture = new Fixture();
		var polling = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var answered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		fixture.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Success));
		fixture.Identity.BeforePollAnswer = () =>
		{
			polling.TrySetResult();
			return answered.Task;
		};

		var attempt = await fixture.Flow.BeginAttempt();
		await polling.Task;
		var cancelling = fixture.Flow.Cancel();
		answered.SetResult();
		await cancelling;
		await AccountTestHarness.WaitUntil(() => fixture.Identity.RevokeCount > 0,
			"the credential nobody waited for stayed valid");
		var outcome = await attempt.Outcome;

		Assert.Multiple(() =>
		{
			Assert.That(outcome.Result, Is.EqualTo(AccountSignInResult.Cancelled));
			Assert.That(fixture.Identity.RevokedTokens, Is.EqualTo(new[] { fixture.Identity.CurrentRefreshToken }));
		});
	}

	[Test]
	public async Task Tokens_whose_id_token_cannot_be_read_are_revoked()
	{
		await using var fixture = new Fixture();
		fixture.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Success,
			new AccountTokenResponse("access", "unreadable-session", "not a token", TimeSpan.FromMinutes(10))));

		var attempt = await fixture.Flow.BeginAttempt();
		var outcome = await attempt.Outcome;
		await AccountTestHarness.WaitUntil(() => fixture.Identity.RevokeCount > 0,
			"the unusable credential stayed valid");

		Assert.Multiple(() =>
		{
			Assert.That(outcome.Result, Is.EqualTo(AccountSignInResult.Failed));
			Assert.That(fixture.Identity.RevokedTokens, Is.EqualTo(new[] { "unreadable-session" }));
		});
	}

	[Test]
	public async Task A_sign_in_with_a_manipulated_id_token_is_refused_and_its_tokens_are_revoked()
	{
		await using var fixture = new Fixture();
		fixture.Identity.AlterIdToken = token => AccountJwt.WithSubject(token, "someone-else");
		fixture.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Success));

		var attempt = await fixture.Flow.BeginAttempt();
		var outcome = await attempt.Outcome;
		await AccountTestHarness.WaitUntil(() => fixture.Identity.RevokeCount > 0,
			"the refused credential stayed valid");

		Assert.Multiple(() =>
		{
			Assert.That(outcome.Result, Is.EqualTo(AccountSignInResult.Failed));
			Assert.That(outcome.Claims, Is.Null);
			Assert.That(outcome.Tokens, Is.Null);
			Assert.That(fixture.Identity.RevokedTokens, Is.EqualTo(new[] { fixture.Identity.CurrentRefreshToken }));
		});
	}

	[Test]
	public async Task A_sign_in_does_not_start_while_its_result_could_not_be_verified()
	{
		await using var fixture = new Fixture();
		fixture.Identity.KeysFailure = new AccountAuthTransientException("unreachable");

		await Assert.ThrowsAsync<AccountAuthTransientException>(() => fixture.Flow.Begin());

		Assert.That(fixture.Identity.DeviceAuthorizationCount, Is.Zero);
	}

	[Test]
	public async Task Keys_that_become_unreachable_during_a_rollover_end_the_sign_in_as_unreachable()
	{
		await using var fixture = new Fixture();
		fixture.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Success));
		fixture.Identity.BeforePollAnswer = () =>
		{
			fixture.Time.Advance(TimeSpan.FromMinutes(6));
			fixture.Identity.SigningKey = AccountTestKey.NextIssuer;
			fixture.Identity.KeysFailure = new AccountAuthTransientException("unreachable");
			return Task.CompletedTask;
		};

		var attempt = await fixture.Flow.BeginAttempt();
		var outcome = await attempt.Outcome;
		await AccountTestHarness.WaitUntil(() => fixture.Identity.RevokeCount > 0,
			"the unverified credential stayed valid");

		Assert.That(outcome.Result, Is.EqualTo(AccountSignInResult.Unreachable));
	}

	[Test]
	public async Task Cancelling_while_the_keys_are_read_ends_at_once_and_revokes_the_tokens()
	{
		await using var fixture = new Fixture();
		var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		fixture.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Success));
		fixture.Identity.BeforePollAnswer = () =>
		{
			fixture.Time.Advance(TimeSpan.FromMinutes(6));
			fixture.Identity.SigningKey = AccountTestKey.NextIssuer;
			fixture.Identity.BeforeKeys = cancellationToken =>
			{
				reading.TrySetResult();
				return Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
			};
			return Task.CompletedTask;
		};

		var attempt = await fixture.Flow.BeginAttempt();
		await reading.Task;
		await fixture.Flow.Cancel().WaitAsync(TimeSpan.FromSeconds(10));
		var outcome = await attempt.Outcome;
		await AccountTestHarness.WaitUntil(() => fixture.Identity.RevokeCount > 0,
			"the credential nobody waited for stayed valid");

		Assert.That(outcome.Result, Is.EqualTo(AccountSignInResult.Cancelled));
	}

	private sealed class Fixture : IAsyncDisposable
	{
		public Fixture()
		{
			Time = new ManualTimeProvider();
			Identity = new FakeAccountIdentityClient(Time) { DeviceAuthorization = _authorization };
			Flow = new AccountSignInFlow(Identity,
				AccountTestHarness.CreateVerifier(Identity, Time),
				Time,
				Log.Logger,
				Delay);
		}

		public ManualTimeProvider Time { get; }

		public FakeAccountIdentityClient Identity { get; }

		public AccountSignInFlow Flow { get; }

		public List<TimeSpan> Delays { get; } = [];

		public bool HoldPoll { get; set; }

		public ValueTask DisposeAsync()
		{
			return Flow.DisposeAsync();
		}

		/// <summary>Records what was waited for and advances the clock by it, so an attempt nobody confirms
		/// reaches its expiry without the test waiting a quarter of an hour.</summary>
		private Task Delay(TimeSpan span, CancellationToken cancellationToken)
		{
			if (cancellationToken.IsCancellationRequested)
			{
				return Task.FromCanceled(cancellationToken);
			}

			if (HoldPoll)
			{
				return Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
			}

			Delays.Add(span);
			Time.Advance(span);

			return Task.CompletedTask;
		}
	}
}
