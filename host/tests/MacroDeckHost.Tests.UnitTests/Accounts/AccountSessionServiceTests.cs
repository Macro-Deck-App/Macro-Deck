using System.Text.Json;
using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Application.Ui.Transport.Messages.Accounts;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

[TestFixture]
public class AccountSessionServiceTests
{
	[Test]
	public async Task A_rotated_refresh_token_is_durable_before_the_access_token_is_handed_out()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		harness.Store.Gate = gate;

		var pending = harness.Service.GetAccessToken();
		await Task.Delay(200);

		Assert.That(pending.IsCompleted, Is.False, "the access token was handed out before the rotation landed");

		gate.SetResult();
		await pending;

		Assert.That(harness.Store.Saved[^1].RefreshToken, Is.EqualTo(harness.Identity.CurrentRefreshToken));

		var restarted = harness.CreateService();
		await restarted.Initialize();
		harness.Time.Advance(TimeSpan.FromMinutes(11));
		await restarted.GetAccessToken();

		Assert.Multiple(() =>
		{
			Assert.That(harness.Identity.PresentedRefreshTokens,
				Is.Unique,
				"a redeemed refresh token was replayed after the restart");
			Assert.That(harness.Identity.ChainIsAlive, Is.True);
		});
	}

	[Test]
	public async Task A_failed_credential_write_never_leads_to_replaying_a_redeemed_token()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		harness.Store.FailNextSave = true;
		await harness.Service.GetAccessToken();

		harness.Time.Advance(TimeSpan.FromMinutes(11));
		await harness.Service.GetAccessToken();

		Assert.Multiple(() =>
		{
			Assert.That(harness.Identity.PresentedRefreshTokens, Is.Unique);
			Assert.That(harness.Identity.ChainIsAlive, Is.True);
		});
	}

	[Test]
	public async Task Three_weeks_of_inactivity_costs_one_silent_refresh_and_no_interactive_login()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		harness.Time.Advance(TimeSpan.FromDays(21));
		var token = await harness.Service.GetAccessToken();

		Assert.Multiple(() =>
		{
			Assert.That(harness.Identity.RefreshCount, Is.EqualTo(1));
			Assert.That(token, Is.Not.Null.And.Not.Empty);
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
			Assert.That(harness.Service.Current.Connectivity, Is.EqualTo(AccountConnectivity.Ok));
			Assert.That(harness.Store.ClearCount, Is.Zero);
			Assert.That(harness.Identity.DeviceAuthorizationCount, Is.Zero);
		});
	}

	[Test]
	public async Task The_refresh_credential_slides_past_its_own_180_day_lifetime()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		harness.Time.Advance(TimeSpan.FromDays(179));
		var first = await harness.Service.GetAccessToken();

		harness.Time.Advance(TimeSpan.FromDays(179));
		var second = await harness.Service.GetAccessToken();

		Assert.Multiple(() =>
		{
			Assert.That(first, Is.Not.Empty);
			Assert.That(second, Is.Not.Empty);
			Assert.That(harness.Identity.RefreshCount, Is.EqualTo(2));
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
		});
	}

	[Test]
	public async Task A_valid_access_token_is_reused_instead_of_refreshed_on_every_call()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		var first = await harness.Service.GetAccessToken();
		var afterFirst = harness.Identity.RefreshCount;

		harness.Time.Advance(TimeSpan.FromMinutes(5));
		var second = await harness.Service.GetAccessToken();
		var afterSecond = harness.Identity.RefreshCount;

		harness.Time.Advance(TimeSpan.FromMinutes(5));
		await harness.Service.GetAccessToken();

		Assert.Multiple(() =>
		{
			Assert.That(afterFirst, Is.EqualTo(1));
			Assert.That(afterSecond, Is.EqualTo(1));
			Assert.That(harness.Identity.RefreshCount, Is.EqualTo(2));
			Assert.That(second, Is.EqualTo(first));
		});
	}

	[Test]
	public async Task Concurrent_callers_share_a_single_refresh()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		harness.Identity.Stall = true;
		var callers = Enumerable.Range(0, 5).Select(_ => harness.Service.GetAccessToken()).ToArray();

		await AccountTestHarness.WaitUntil(() => harness.Identity.RefreshCount == 1, "no refresh started");
		await Task.Delay(100);
		harness.Identity.StallGate.SetResult();

		var tokens = await Task.WhenAll(callers);

		Assert.Multiple(() =>
		{
			Assert.That(harness.Identity.RefreshCount, Is.EqualTo(1));
			Assert.That(tokens.Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(1));
			Assert.That(harness.Identity.PresentedRefreshTokens, Is.Unique);
		});
	}

	[Test]
	public async Task A_network_failure_marks_the_session_offline_and_keeps_it_signed_in()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		harness.Time.Advance(TimeSpan.FromMinutes(11));
		harness.Identity.Results.Enqueue(FakeAccountIdentityClient.Unreachable());

		await Assert.ThrowsAsync<AccountAuthTransientException>(() => harness.Service.GetAccessToken());

		var snapshot = harness.Service.Current;

		Assert.Multiple(() =>
		{
			Assert.That(snapshot.Status, Is.EqualTo(AccountStatus.SignedIn));
			Assert.That(snapshot.Connectivity, Is.EqualTo(AccountConnectivity.Offline));
			Assert.That(snapshot.OfflineSince, Is.Not.Null);
			Assert.That(harness.Store.ClearCount, Is.Zero);
		});

		Assert.That(await harness.Store.Load(), Is.Not.Null);
	}

	[TestCase(500)]
	[TestCase(502)]
	[TestCase(503)]
	[TestCase(504)]
	[TestCase(0)]
	public async Task A_five_hundred_from_the_token_endpoint_is_offline_not_invalid(int status)
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		harness.Time.Advance(TimeSpan.FromMinutes(11));
		harness.Identity.Results.Enqueue(status == 0
			? FakeAccountIdentityClient.MalformedBody()
			: FakeAccountIdentityClient.ServerError(status));

		await Assert.ThrowsAsync<AccountAuthTransientException>(() => harness.Service.GetAccessToken());

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
			Assert.That(harness.Service.Current.Connectivity, Is.EqualTo(AccountConnectivity.Offline));
			Assert.That(harness.Store.ClearCount, Is.Zero);
		});
	}

	[Test]
	public async Task A_three_day_outage_backs_off_and_recovers_without_ever_signing_out()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		var outageEnds = harness.Time.Now + TimeSpan.FromHours(72);
		var breaches = new List<string>();

		harness.Identity.BeforeRefresh = () =>
		{
			if (harness.Time.Now < outageEnds)
			{
				harness.Identity.Results.Enqueue(FakeAccountIdentityClient.Unreachable());
			}

			return Task.CompletedTask;
		};

		harness.DelayHandler = (span, _) =>
		{
			var snapshot = harness.Service.Current;
			if (snapshot.Status is not AccountStatus.SignedIn
				|| snapshot.Connectivity is not AccountConnectivity.Offline
				|| harness.Store.ClearCount != 0)
			{
				breaches.Add($"{snapshot.Status}/{snapshot.Connectivity}/clears={harness.Store.ClearCount}");
			}

			harness.Delays.Add(span);
			harness.Time.Advance(span);
			return Task.CompletedTask;
		};

		harness.Time.Advance(TimeSpan.FromMinutes(11));
		await Assert.ThrowsAsync<AccountAuthTransientException>(() => harness.Service.GetAccessToken());

		await AccountTestHarness.WaitUntil(() => harness.Service.Current.Connectivity is AccountConnectivity.Ok,
			"the session never came back online");

		var gaps = harness.Delays;

		Assert.Multiple(() =>
		{
			Assert.That(breaches, Is.Empty);
			Assert.That(harness.Store.ClearCount, Is.Zero);
			Assert.That(harness.Identity.RefreshCount,
				Is.LessThanOrEqualTo(200),
				"the backoff did not bound the attempt rate over the outage");
			Assert.That(gaps, Is.Ordered, "the backoff gaps must never shrink inside an episode");
			Assert.That(gaps[^1], Is.EqualTo(TimeSpan.FromMinutes(30)), "the backoff never reached its cap");
			Assert.That(gaps[^2], Is.EqualTo(gaps[^1]), "the cap is not constant");
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
			Assert.That(harness.Service.Current.OfflineSince, Is.Null);
			Assert.That(harness.Identity.DeviceAuthorizationCount, Is.Zero);
		});
	}

	[TestCase("invalid_grant: the refresh token was revoked or reused.")]
	[TestCase("invalid_grant: the security stamp was rotated.")]
	[TestCase("invalid_grant: the account was deleted or locked out.")]
	public async Task An_invalid_grant_requires_interactive_sign_in_and_stops_refreshing(string framing)
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		harness.Time.Advance(TimeSpan.FromMinutes(11));
		harness.Identity.Results.Enqueue(() => throw new AccountAuthRejectedException(framing));

		await Assert.ThrowsAsync<AccountAuthRejectedException>(() => harness.Service.GetAccessToken());

		var afterRejection = harness.Identity.RefreshCount;

		for (var day = 0; day < 30; day++)
		{
			harness.Time.Advance(TimeSpan.FromDays(1));
			await Assert.ThrowsAsync<AccountAuthRejectedException>(() => harness.Service.GetAccessToken());
		}

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.Status,
				Is.EqualTo(AccountStatus.ReauthenticationRequired));
			Assert.That(harness.Service.Current.Message, Is.Not.Null.And.Not.Empty);
			Assert.That(afterRejection, Is.EqualTo(1));
			Assert.That(harness.Identity.RefreshCount, Is.EqualTo(1));
		});

		Assert.That(await harness.Store.Load(), Is.Null);
	}

	[Test]
	public async Task A_suspended_account_stops_dead_and_keeps_the_credential()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		harness.Time.Advance(TimeSpan.FromMinutes(11));
		harness.Identity.Results.Enqueue(FakeAccountIdentityClient.Suspended());

		await Assert.ThrowsAsync<AccountSuspendedException>(() => harness.Service.GetAccessToken());

		for (var day = 0; day < 7; day++)
		{
			harness.Time.Advance(TimeSpan.FromDays(1));
		}

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.Suspended));
			Assert.That(harness.Service.Current.Message, Is.EqualTo("This account has been suspended."));
			Assert.That(harness.Identity.RefreshCount, Is.EqualTo(1));
			Assert.That(harness.Store.ClearCount, Is.Zero);
		});

		Assert.That(await harness.Store.Load(), Is.Not.Null);
	}

	[Test]
	public async Task The_host_starts_signed_in_without_waiting_for_identity()
	{
		await using var harness = new AccountTestHarness();
		harness.Identity.Stall = true;
		harness.Store.Seed(harness.Identity.SeedCredential(harness.Time.Now - TimeSpan.FromDays(30)));

		await harness.Service.Initialize().WaitAsync(TimeSpan.FromSeconds(2));

		Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
	}

	[Test]
	public async Task Signing_out_revokes_at_the_server_and_clears_the_local_credential()
	{
		await using var harness = new AccountTestHarness();
		var credential = await SignedIn(harness);

		await harness.Service.SignOut();

		Assert.Multiple(() =>
		{
			Assert.That(harness.Identity.RevokeCount, Is.EqualTo(1));
			Assert.That(harness.Identity.RevokedTokens.Single(), Is.EqualTo(credential.RefreshToken));
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedOut));
			Assert.That(harness.Service.Current.Account, Is.Null);
			// There is no end-session endpoint for this client: revoking is the entire server-side sign-out.
			Assert.That(harness.Identity.RefreshCount, Is.Zero);
			Assert.That(harness.Identity.DeviceAuthorizationCount, Is.Zero);
		});

		Assert.That(await harness.Store.Load(), Is.Null);
	}

	[Test]
	public async Task Signing_out_while_offline_still_ends_the_local_session()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		harness.Identity.Results.Enqueue(FakeAccountIdentityClient.Unreachable());

		await Assert.DoesNotThrowAsync(() => harness.Service.SignOut());

		Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedOut));
		Assert.That(await harness.Store.Load(), Is.Null);
	}

	[Test]
	public async Task Only_real_transitions_notify_and_the_notification_carries_nothing()
	{
		await using var harness = new AccountTestHarness();
		var notifications = 0;
		harness.Service.SessionChanged += (_, _) => Interlocked.Increment(ref notifications);

		await harness.Service.Initialize();
		Assert.That(notifications, Is.Zero, "publishing the state the session was already in is not a transition");

		await SignedIn(harness);
		await harness.Service.GetAccessToken();
		var afterSignIn = Volatile.Read(ref notifications);

		await harness.Service.GetAccessToken();
		await harness.Service.GetAccessToken();
		await harness.Service.GetAccessToken();

		Assert.That(Volatile.Read(ref notifications),
			Is.EqualTo(afterSignIn),
			"a cached-token access must not notify anybody");

		await harness.Service.SignOut();

		Assert.Multiple(() =>
		{
			Assert.That(Volatile.Read(ref notifications), Is.EqualTo(afterSignIn + 1));
			Assert.That(JsonSerializer.Serialize(new AccountSessionChangedNotification()), Is.EqualTo("{}"));
		});
	}

	[Test]
	public async Task A_sign_in_that_cannot_even_be_started_says_so_instead_of_failing_silently()
	{
		await using var harness = new AccountTestHarness();
		harness.Identity.DeviceAuthorizationFailure =
			new AccountAuthTransientException("The Macro Deck account service could not be reached.");

		await Assert.ThrowsAsync<AccountAuthTransientException>(() => harness.Service.StartSignIn());

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.SignInFailure, Is.EqualTo(AccountSignInFailure.Unreachable));
			Assert.That(harness.Service.Current.Status,
				Is.EqualTo(AccountStatus.SignedOut),
				"a failed start must not leave the session claiming an attempt is running");
		});
	}

	[Test]
	public async Task Shutting_the_session_down_twice_is_not_a_crash()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		await harness.Service.GetAccessToken();

		// The container tracks the service once per registration, so a clean shutdown completes it and then
		// disposes it more than once. None of that may surface as a fatal error.
		await harness.Service.CompleteAsync();
		await harness.Service.DisposeAsync();

		await Assert.MultipleAsync(async () =>
		{
			await Assert.DoesNotThrowAsync(async () => await harness.Service.DisposeAsync());
			await Assert.DoesNotThrowAsync(async () => await harness.Service.CompleteAsync());
		});
	}

	[Test]
	public async Task A_completed_sign_in_is_stored_and_survives_a_restart()
	{
		await using var harness = new AccountTestHarness();

		await SignIn(harness);

		var restarted = harness.CreateService();
		await restarted.Initialize();

		Assert.Multiple(() =>
		{
			Assert.That(harness.Store.Saved[^1].RefreshToken, Is.EqualTo(harness.Identity.CurrentRefreshToken));
			Assert.That(restarted.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
			Assert.That(restarted.Current.Account!.Subject, Is.EqualTo(harness.Service.Current.Account!.Subject));
		});
	}

	[Test]
	public async Task A_declined_sign_in_is_reported()
	{
		await using var harness = new AccountTestHarness();
		harness.SignInDelayHandler = (_, _) => Task.CompletedTask;
		harness.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Denied));

		await harness.Service.StartSignIn();

		await AccountTestHarness.WaitUntil(() => harness.Service.Current.SignInFailure == AccountSignInFailure.Denied,
			"the declined sign-in was never reported");
	}

	[Test]
	public async Task Signing_out_while_a_rotation_is_answered_does_not_bring_the_session_back()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		string? rotated = null;

		harness.Identity.AfterRefresh = async () =>
		{
			harness.Identity.AfterRefresh = null;
			rotated = harness.Identity.CurrentRefreshToken;
			await harness.Service.SignOut();
		};

		await Assert.ThrowsAsync<AccountAuthRejectedException>(() => harness.Service.GetAccessToken());
		await harness.Persister.FlushAsync();
		var stored = await harness.Store.Load();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedOut));
			Assert.That(harness.Service.Current.Account, Is.Null);
			Assert.That(stored, Is.Null);
			Assert.That(harness.Store.Saved, Is.Empty);
			Assert.That(harness.Identity.RevokedTokens, Does.Contain(rotated));
			await Assert.ThrowsAsync<AccountAuthRejectedException>(() => harness.Service.GetAccessToken());
		});
	}

	[Test]
	public async Task Signing_out_while_a_refresh_is_rejected_stays_signed_out()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		harness.Identity.BeforeRefresh = async () =>
		{
			harness.Identity.BeforeRefresh = null;
			await harness.Service.SignOut();
		};

		await Assert.ThrowsAsync<AccountAuthRejectedException>(() => harness.Service.GetAccessToken());

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedOut));
			Assert.That(harness.Service.Current.Message, Is.Null);
			Assert.That(harness.Store.ClearCount, Is.EqualTo(1));
		});
	}

	[Test]
	public async Task Signing_out_while_a_refresh_reports_a_suspension_stays_signed_out()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		harness.Identity.BeforeRefresh = async () =>
		{
			harness.Identity.BeforeRefresh = null;
			await harness.Service.SignOut();
			harness.Identity.Results.Enqueue(FakeAccountIdentityClient.Suspended());
		};

		await Assert.ThrowsAsync<AccountAuthRejectedException>(() => harness.Service.GetAccessToken());

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedOut));
			Assert.That(harness.Service.Current.Message, Is.Null);
			Assert.That(harness.Floor.NotBefore, Is.Null);
		});
	}

	[Test]
	public async Task Signing_out_while_the_rotated_credential_is_being_stored_leaves_nothing_stored()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		harness.Store.Gate = gate;

		var pending = harness.Service.GetAccessToken();
		await harness.Store.SaveEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
		var signingOut = harness.Service.SignOut();
		gate.SetResult();

		await signingOut;
		await Assert.ThrowsAsync<AccountAuthRejectedException>(() => pending);
		var stored = await harness.Store.Load();

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedOut));
			Assert.That(harness.Service.Current.Account, Is.Null);
			Assert.That(stored, Is.Null);
		});
	}

	[Test]
	public async Task Signing_out_finishes_even_when_the_credential_store_never_completes_a_write()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		harness.Store.Gate = gate;

		var pending = harness.Service.GetAccessToken();
		await harness.Store.SaveEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));
		var signingOut = harness.Service.SignOut();

		await AccountTestHarness.WaitUntil(() =>
			{
				harness.Time.Advance(TimeSpan.FromSeconds(16));
				return signingOut.IsCompleted;
			},
			"the sign-out waited for the stuck write without a bound");

		await signingOut;
		Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedOut));

		gate.SetResult();
		await Assert.ThrowsAsync<AccountAuthRejectedException>(() => pending);
		await harness.Persister.FlushAsync();

		Assert.That(await harness.Store.Load(), Is.Null, "the queued removal did not run after the stuck write");
	}

	[Test]
	public async Task Signing_out_while_a_refresh_is_unreachable_stays_signed_out()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		harness.Identity.BeforeRefresh = async () =>
		{
			harness.Identity.BeforeRefresh = null;
			await harness.Service.SignOut();
			harness.Identity.Results.Enqueue(FakeAccountIdentityClient.Unreachable());
		};

		await Assert.ThrowsAsync<AccountAuthRejectedException>(() => harness.Service.GetAccessToken());

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedOut));
			Assert.That(harness.Service.Current.Connectivity, Is.EqualTo(AccountConnectivity.Ok));
			Assert.That(harness.Service.Current.OfflineSince, Is.Null);
		});
	}

	[TestCase(AccountDevicePollStatus.Denied, AccountSignInFailure.Denied)]
	[TestCase(AccountDevicePollStatus.Expired, AccountSignInFailure.Expired)]
	public async Task A_new_sign_in_that_fails_keeps_the_account_that_was_signed_in(
		AccountDevicePollStatus answer,
		AccountSignInFailure failure)
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		harness.SignInDelayHandler = (_, _) => Task.CompletedTask;
		harness.Identity.PollResults.Enqueue(new AccountDevicePollResult(answer));

		await harness.Service.StartSignIn();

		await AccountTestHarness.WaitUntil(() => harness.Service.Current.SignInFailure == failure,
			"the failed sign-in was never reported");
		await StillSignedIn(harness);
	}

	[Test]
	public async Task A_new_sign_in_that_is_cancelled_keeps_the_account_that_was_signed_in()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);

		await harness.Service.StartSignIn();
		await harness.Service.CancelSignIn();

		await SignInEnded(harness);
		await StillSignedIn(harness);
	}

	[Test]
	public async Task A_cancelled_sign_in_shows_a_suspended_account_as_suspended_again()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		harness.Identity.Results.Enqueue(FakeAccountIdentityClient.Suspended());
		await Assert.ThrowsAsync<AccountSuspendedException>(() => harness.Service.GetAccessToken());
		var suspended = harness.Service.Current;

		await harness.Service.StartSignIn();
		await harness.Service.CancelSignIn();

		await SignInEnded(harness);
		Assert.That(harness.Service.Current, Is.EqualTo(suspended));
	}

	[Test]
	public async Task A_cancelled_first_sign_in_ends_signed_out()
	{
		await using var harness = new AccountTestHarness();
		await harness.Service.Initialize();

		await harness.Service.StartSignIn();
		await harness.Service.CancelSignIn();

		await AccountTestHarness.WaitUntil(() => harness.Service.Current.Status is AccountStatus.SignedOut,
			"the cancelled sign-in never ended");
		Assert.That(harness.Service.Current.Account, Is.Null);
	}

	[Test]
	public async Task A_sign_in_started_right_after_a_cancelled_one_can_be_completed()
	{
		await using var harness = new AccountTestHarness();
		await harness.Service.Initialize();

		for (var i = 0; i < 25; i++)
		{
			var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			harness.SignInDelayHandler = (_, ct) => pending.Task.WaitAsync(ct);
			await harness.Service.StartSignIn();
			await harness.Service.CancelSignIn();
			await SignIn(harness);
			await harness.Service.SignOut();
		}
	}

	[Test]
	public async Task A_completed_sign_in_ends_the_session_it_replaces_once_the_new_one_is_stored()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		var replaced = harness.Identity.CurrentRefreshToken!;
		string? storedAtRevocation = null;
		harness.Identity.BeforeRevoke = async ()
			=> storedAtRevocation = (await harness.Store.Load())?.RefreshToken;

		await SignIn(harness);
		var current = harness.Identity.CurrentRefreshToken;
		await AccountTestHarness.WaitUntil(() => harness.Identity.RevokeCount > 0,
			"the replaced credential was never revoked");

		harness.Time.Advance(TimeSpan.FromHours(1));
		await harness.Service.GetAccessToken();

		Assert.Multiple(() =>
		{
			Assert.That(storedAtRevocation, Is.EqualTo(current), "the old session ended before the new one was safe");
			Assert.That(harness.Identity.RevokedTokens, Is.EqualTo(new[] { replaced }));
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
		});
	}

	[Test]
	public async Task A_replaced_credential_that_cannot_be_revoked_does_not_disturb_the_new_session()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		harness.Identity.Results.Enqueue(FakeAccountIdentityClient.Unreachable());

		await SignIn(harness);
		await AccountTestHarness.WaitUntil(() => harness.Identity.RevokeCount > 0,
			"the replaced credential was never revoked");
		var stored = await harness.Store.Load();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
			Assert.That(stored!.RefreshToken, Is.EqualTo(harness.Identity.CurrentRefreshToken));
			await Assert.DoesNotThrowAsync(() => harness.Service.GetAccessToken());
		});
	}

	[Test]
	public async Task A_sign_in_that_cannot_be_stored_leaves_the_stored_credential_valid()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		harness.Store.FailNextSave = true;

		await SignIn(harness);
		await harness.Service.CompleteAsync();

		var restarted = harness.CreateService();
		await restarted.Initialize();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(harness.Identity.RevokedTokens, Is.Empty);
			Assert.That(restarted.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
			await Assert.DoesNotThrowAsync(() => restarted.GetAccessToken());
		});
	}

	[Test]
	public async Task A_refresh_of_the_replaced_credential_does_not_touch_the_new_session()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		string? rotated = null;
		string? current = null;
		harness.Identity.AfterRefresh = async () =>
		{
			harness.Identity.AfterRefresh = null;
			rotated = harness.Identity.CurrentRefreshToken;
			await SignIn(harness);
			current = harness.Identity.CurrentRefreshToken;
		};

		await Assert.ThrowsAsync<AccountAuthRejectedException>(() => harness.Service.GetAccessToken());
		await harness.Service.CompleteAsync();
		var stored = await harness.Store.Load();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(harness.Identity.RevokedTokens, Does.Contain(rotated).And.Not.Contain(current));
			Assert.That(stored!.RefreshToken, Is.EqualTo(current));
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
			await Assert.DoesNotThrowAsync(() => harness.Service.GetAccessToken());
		});
	}

	[Test]
	public async Task Signing_out_while_a_completed_sign_in_is_being_stored_leaves_nothing_behind()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		var replaced = harness.Identity.CurrentRefreshToken;
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		harness.Store.Gate = gate;
		harness.SignInDelayHandler = (_, _) => Task.CompletedTask;
		harness.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Success));

		await harness.Service.StartSignIn();
		await harness.Store.SaveEntered.Task;
		var signingOut = harness.Service.SignOut();
		gate.SetResult();
		await signingOut;
		await harness.Service.CompleteAsync();
		var stored = await harness.Store.Load();

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current, Is.EqualTo(AccountSessionSnapshot.SignedOut));
			Assert.That(stored, Is.Null);
			Assert.That(harness.Identity.RevokedTokens,
				Is.EquivalentTo(new[] { replaced, harness.Identity.CurrentRefreshToken }));
		});
	}

	[Test]
	public async Task A_sign_in_completed_while_a_sign_out_is_still_revoking_is_shown_as_signed_in()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		harness.Identity.BeforeRevoke = async () =>
		{
			harness.Identity.BeforeRevoke = null;
			await SignIn(harness);
		};

		await harness.Service.SignOut();
		await harness.Persister.FlushAsync();
		var stored = await harness.Store.Load();

		Assert.Multiple(() =>
		{
			Assert.That(stored?.RefreshToken, Is.EqualTo(harness.Identity.CurrentRefreshToken));
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
		});
	}

	[Test]
	public async Task A_connection_that_recovers_during_a_sign_in_is_shown_when_the_sign_in_is_cancelled()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		var retry = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		harness.DelayHandler = (_, ct) => retry.Task.WaitAsync(ct);
		harness.Identity.Results.Enqueue(FakeAccountIdentityClient.Unreachable());
		await Assert.ThrowsAsync<AccountAuthTransientException>(() => harness.Service.GetAccessToken());

		await harness.Service.StartSignIn();
		retry.SetResult();
		await AccountTestHarness.WaitUntil(() => harness.Store.Saved.Count == 1, "the retry never succeeded");
		await harness.Persister.FlushAsync();
		Assert.That(harness.Service.Current.Status,
			Is.EqualTo(AccountStatus.SigningIn),
			"the refresh hid the code the user is confirming");
		await harness.Service.CancelSignIn();
		await SignInEnded(harness);

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
			Assert.That(harness.Service.Current.Connectivity, Is.EqualTo(AccountConnectivity.Ok));
			Assert.That(harness.Service.Current.OfflineSince, Is.Null);
		});
	}

	[TestCase(true, AccountStatus.Suspended)]
	[TestCase(false, AccountStatus.SignedOut)]
	public async Task A_session_that_changes_during_a_sign_in_is_shown_as_it_is_when_the_sign_in_is_cancelled(
		bool suspended,
		AccountStatus expected)
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		harness.Identity.BeforeRefresh = async () =>
		{
			await harness.Service.StartSignIn();
			harness.Identity.Results.Enqueue(suspended
				? FakeAccountIdentityClient.Suspended()
				: FakeAccountIdentityClient.InvalidGrant());
		};

		await Assert.CatchAsync(() => harness.Service.GetAccessToken());
		await harness.Service.CancelSignIn();
		await SignInEnded(harness);
		await harness.Persister.FlushAsync();
		var stored = await harness.Store.Load();

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.Status, Is.EqualTo(expected));
			Assert.That(stored, suspended ? Is.Not.Null : Is.Null);
		});
	}

	[Test]
	public async Task A_second_sign_in_cancelled_while_the_first_is_being_stored_shows_the_new_account()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		harness.Identity.Subject = "another-account";
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		harness.Store.Gate = gate;
		harness.SignInDelayHandler = (_, _) => Task.CompletedTask;
		harness.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Success));
		await harness.Service.StartSignIn();
		await harness.Store.SaveEntered.Task;

		harness.SignInDelayHandler = (_, ct) => Task.Delay(Timeout.Infinite, ct);
		await harness.Service.StartSignIn();
		await harness.Service.CancelSignIn();
		await SignInEnded(harness);
		gate.SetResult();
		await harness.Service.CompleteAsync();
		var stored = await harness.Store.Load();

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
			Assert.That(harness.Service.Current.Account?.Subject, Is.EqualTo("another-account"));
			Assert.That(stored?.Subject, Is.EqualTo("another-account"));
		});
	}

	[Test]
	public async Task A_replaced_credential_is_revoked_even_when_storing_the_new_one_takes_longer_than_the_wait()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		var replaced = harness.Identity.CurrentRefreshToken;
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		harness.Store.Gate = gate;
		harness.SignInDelayHandler = (_, _) => Task.CompletedTask;
		harness.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Success));

		await harness.Service.StartSignIn();
		await AccountTestHarness.WaitUntil(() =>
			{
				harness.Time.Advance(TimeSpan.FromSeconds(16));
				return harness.Service.Current.Status == AccountStatus.SignedIn;
			},
			"the sign-in waited for the slow write without a bound");
		Assert.That(harness.Identity.RevokedTokens, Is.Empty, "the store still holds the old credential");
		gate.SetResult();
		await AccountTestHarness.WaitUntil(() => harness.Identity.RevokeCount > 0,
			"the replaced credential was never revoked");

		Assert.That(harness.Identity.RevokedTokens, Is.EqualTo(new[] { replaced }));
	}

	[Test]
	public async Task A_replaced_credential_is_revoked_once_a_later_write_succeeds()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		var replaced = harness.Identity.CurrentRefreshToken;
		harness.Store.FailNextSave = true;
		await SignIn(harness);

		harness.Time.Advance(TimeSpan.FromHours(1));
		await harness.Service.GetAccessToken();
		await AccountTestHarness.WaitUntil(() => harness.Identity.RevokeCount > 0,
			"the replaced credential was never revoked");

		Assert.That(harness.Identity.RevokedTokens, Is.EqualTo(new[] { replaced }));
	}

	[Test]
	public async Task Shutting_down_does_not_wait_for_a_revocation_that_gets_no_answer()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		var revoking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		harness.Identity.BeforeRevoke = () =>
		{
			revoking.TrySetResult();
			return Task.Delay(Timeout.Infinite);
		};
		await SignIn(harness);
		await revoking.Task;

		await harness.Service.CompleteAsync().WaitAsync(TimeSpan.FromSeconds(10));

		Assert.That((await harness.Store.Load())?.RefreshToken, Is.EqualTo(harness.Identity.CurrentRefreshToken));
	}

	[Test]
	public async Task A_revocation_that_failed_is_repeated_with_the_next_stored_credential()
	{
		await using var harness = new AccountTestHarness();
		var replaced = await SignedIn(harness);
		harness.Identity.Results.Enqueue(FakeAccountIdentityClient.Unreachable());
		await SignIn(harness);
		await AccountTestHarness.WaitUntil(() => harness.Identity.RevokeCount > 0,
			"the replaced credential was never revoked");

		await AccountTestHarness.WaitUntil(async () =>
			{
				harness.Time.Advance(TimeSpan.FromHours(1));
				await harness.Service.GetAccessToken();
				return harness.Identity.RevokeCount > 1;
			},
			"the failed revocation was forgotten");

		Assert.That(harness.Identity.RevokedTokens,
			Is.EqualTo(new[] { replaced.RefreshToken, replaced.RefreshToken }));
	}

	[Test]
	public async Task A_caller_that_gives_up_on_a_sign_out_does_not_leave_the_credential_valid()
	{
		await using var harness = new AccountTestHarness();
		var credential = await SignedIn(harness);
		using var caller = new CancellationTokenSource();
		var revoking = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var answered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		harness.Identity.BeforeRevoke = () =>
		{
			revoking.TrySetResult();
			return answered.Task;
		};

		var signingOut = harness.Service.SignOut(caller.Token);
		await revoking.Task;
		await caller.CancelAsync();
		answered.SetResult();
		await signingOut;

		Assert.That(harness.Identity.RevokedTokens, Is.EqualTo(new[] { credential.RefreshToken }));
	}

	[Test]
	public async Task A_sign_in_approved_while_shutting_down_is_stored_or_revoked()
	{
		await using var harness = new AccountTestHarness();
		await harness.Service.Initialize();
		var polling = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var answered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		harness.Identity.BeforePollAnswer = () =>
		{
			polling.TrySetResult();
			return answered.Task;
		};
		harness.SignInDelayHandler = (_, _) => Task.CompletedTask;
		harness.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Success));
		await harness.Service.StartSignIn();
		await polling.Task;

		var stopping = harness.Service.CompleteAsync();
		answered.SetResult();
		await stopping;

		await AccountTestHarness.WaitUntil(async () =>
				harness.Identity.CurrentRefreshToken is { } issued
				&& (harness.Identity.RevokedTokens.Contains(issued)
					|| (await harness.Store.Load())?.RefreshToken == issued),
			"the approved credential stayed valid without anybody holding it");
	}

	private static Task SignInEnded(AccountTestHarness harness)
	{
		return AccountTestHarness.WaitUntil(() => harness.Service.Current.Status is not AccountStatus.SigningIn,
			"the sign-in never ended");
	}

	[Test]
	public async Task Unreachable_signing_keys_keep_the_session_and_spend_no_refresh_token()
	{
		await using var harness = new AccountTestHarness();
		var credential = await SignedIn(harness);
		harness.Identity.KeysFailure = new AccountAuthTransientException("unreachable");

		await Assert.ThrowsAsync<AccountAuthTransientException>(() => harness.Service.GetAccessToken());

		var offline = harness.Service.Current;
		var stored = await harness.Store.Load();
		harness.Identity.KeysFailure = null;
		var token = await harness.Service.GetAccessToken();

		Assert.Multiple(() =>
		{
			Assert.That(offline.Status, Is.EqualTo(AccountStatus.SignedIn));
			Assert.That(offline.Connectivity, Is.EqualTo(AccountConnectivity.Offline));
			Assert.That(offline.Account!.Subject, Is.EqualTo(credential.Subject));
			Assert.That(stored, Is.EqualTo(credential));
			Assert.That(harness.Identity.PresentedRefreshTokens, Is.EqualTo(new[] { credential.RefreshToken }));
			Assert.That(token, Is.Not.Empty);
			Assert.That(harness.Service.Current.Connectivity, Is.EqualTo(AccountConnectivity.Ok));
		});
	}

	[Test]
	public async Task A_host_that_starts_offline_is_signed_in_without_asking_for_signing_keys()
	{
		await using var harness = new AccountTestHarness();
		harness.Identity.KeysFailure = new AccountAuthTransientException("unreachable");

		await SignedIn(harness);

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
			Assert.That(harness.Service.Current.Account!.DisplayName, Is.EqualTo("Ada Lovelace"));
			Assert.That(harness.Identity.KeyFetchCount, Is.Zero);
		});
	}

	[TestCase(true)]
	[TestCase(false)]
	public async Task A_refused_id_token_gives_out_nothing_and_costs_no_credential(bool tampered)
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		harness.Identity.DisplayName = "Mallory";
		if (tampered)
		{
			harness.Identity.AlterIdToken = AccountJwt.WithTamperedSignature;
		}
		else
		{
			harness.Identity.Subject = "another-account";
		}

		await Assert.ThrowsAsync<AccountAuthTransientException>(() => harness.Service.GetAccessToken());

		var refused = harness.Service.Current;
		await harness.Persister.FlushAsync();
		var stored = await harness.Store.Load();
		harness.Identity.AlterIdToken = null;
		harness.Identity.Subject = "connect-subject";
		harness.Identity.DisplayName = "Ada Lovelace";
		var restarted = harness.CreateService();
		await restarted.Initialize();
		var token = await restarted.GetAccessToken();

		Assert.Multiple(() =>
		{
			Assert.That(refused.Status, Is.EqualTo(AccountStatus.SignedIn));
			Assert.That(refused.Connectivity, Is.EqualTo(AccountConnectivity.Offline));
			Assert.That(refused.Account!.Subject, Is.EqualTo("connect-subject"));
			Assert.That(refused.Account.DisplayName, Is.EqualTo("Ada Lovelace"));
			Assert.That(stored!.Subject, Is.EqualTo("connect-subject"));
			Assert.That(stored.CachedDisplayName, Is.EqualTo("Ada Lovelace"));
			Assert.That(token, Is.Not.Empty);
			Assert.That(harness.Identity.PresentedRefreshTokens, Is.Unique);
			Assert.That(harness.Identity.ChainIsAlive, Is.True);
			Assert.That(harness.Store.ClearCount, Is.Zero);
		});
	}

	[Test]
	public async Task A_rollover_of_the_signing_key_goes_unnoticed()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		await harness.Service.GetAccessToken();

		harness.Time.Advance(TimeSpan.FromMinutes(11));
		harness.Identity.SigningKey = AccountTestKey.NextIssuer;
		harness.Identity.PublishedKeys = AccountTestKey.Jwks(AccountTestKey.Issuer, AccountTestKey.NextIssuer);
		await harness.Service.GetAccessToken();

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.Connectivity, Is.EqualTo(AccountConnectivity.Ok));
			Assert.That(harness.Identity.KeyFetchCount, Is.EqualTo(2));
		});
	}

	[Test]
	public async Task A_verified_profile_change_is_shown_and_stored()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		harness.Identity.DisplayName = "Ada King";

		await harness.Service.GetAccessToken();

		Assert.Multiple(() =>
		{
			Assert.That(harness.Service.Current.Account!.DisplayName, Is.EqualTo("Ada King"));
			Assert.That(harness.Store.Saved[^1].CachedDisplayName, Is.EqualTo("Ada King"));
			Assert.That(harness.Store.Saved[^1].RefreshToken, Is.EqualTo(harness.Identity.CurrentRefreshToken));
		});
	}

	[Test]
	public async Task Signing_out_while_an_id_token_is_verified_leaves_nothing_behind()
	{
		await using var harness = new AccountTestHarness();
		await SignedIn(harness);
		await harness.Service.GetAccessToken();

		harness.Time.Advance(TimeSpan.FromMinutes(11));
		var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var answered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		harness.Identity.SigningKey = AccountTestKey.NextIssuer;
		harness.Identity.PublishedKeys = AccountTestKey.Jwks(AccountTestKey.NextIssuer);
		harness.Identity.DisplayName = "Ada King";
		harness.Identity.BeforeKeys = _ =>
		{
			reading.TrySetResult();
			return answered.Task;
		};

		var refreshing = harness.Service.GetAccessToken();
		await reading.Task;
		await harness.Service.SignOut();
		answered.SetResult();
		await Assert.ThrowsAsync<AccountAuthRejectedException>(() => refreshing);
		await harness.Persister.FlushAsync();
		var stored = await harness.Store.Load();

		Assert.Multiple(() =>
		{
			Assert.That(stored, Is.Null);
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedOut));
			Assert.That(harness.Identity.RevokedTokens, Does.Contain(harness.Identity.CurrentRefreshToken));
		});
	}

	private static async Task StillSignedIn(AccountTestHarness harness)
	{
		var stored = await harness.Store.Load();
		var restarted = harness.CreateService();
		await restarted.Initialize();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(harness.Service.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
			Assert.That(harness.Service.Current.Account?.Subject, Is.EqualTo(harness.Identity.Subject));
			Assert.That(stored, Is.Not.Null);
			Assert.That(harness.Identity.RevokedTokens, Is.Empty);
			Assert.That(restarted.Current.Status, Is.EqualTo(AccountStatus.SignedIn));
			await Assert.DoesNotThrowAsync(() => harness.Service.GetAccessToken());
		});
	}

	private static async Task<AccountCredential> SignedIn(AccountTestHarness harness)
	{
		var credential = harness.Identity.SeedCredential(harness.Time.Now);
		harness.Store.Seed(credential);
		await harness.Service.Initialize();

		return credential;
	}

	private static async Task SignIn(AccountTestHarness harness)
	{
		harness.SignInDelayHandler = (_, _) => Task.CompletedTask;
		harness.Identity.PollResults.Enqueue(new AccountDevicePollResult(AccountDevicePollStatus.Success));

		await harness.Service.StartSignIn();
		await AccountTestHarness.WaitUntil(() => harness.Service.Current.Status == AccountStatus.SignedIn,
			"the sign-in never completed");
	}
}
