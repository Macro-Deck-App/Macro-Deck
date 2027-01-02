using MacroDeckHost.Application.Accounts;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

internal sealed class FakeAccountIdentityClient : IAccountIdentityClient
{
	private static readonly TimeSpan _refreshTokenLifetime = TimeSpan.FromDays(180);
	private static readonly TimeSpan _accessTokenLifetime = TimeSpan.FromMinutes(10);

	private readonly Lock _sync = new();
	private readonly TimeProvider _time;
	private readonly Dictionary<string, Issued> _issued = new(StringComparer.Ordinal);

	private int _refreshes;
	private int _deviceAuthorizations;
	private int _polls;
	private int _revokes;
	private int _minted;
	private int _keyFetches;

	public FakeAccountIdentityClient(TimeProvider time)
	{
		_time = time;
	}

	public string Subject { get; set; } = "connect-subject";

	public string DisplayName { get; set; } = "Ada Lovelace";

	public string? Picture { get; set; }

	public string? CreatorUsername { get; set; }

	public AccountTestKey SigningKey { get; set; } = AccountTestKey.Issuer;

	public string PublishedKeys { get; set; } = AccountTestKey.Jwks(AccountTestKey.Issuer);

	public Exception? KeysFailure { get; set; }

	public Func<CancellationToken, Task>? BeforeKeys { get; set; }

	public int KeyFetchCount => Volatile.Read(ref _keyFetches);

	public Func<string, string>? AlterIdToken { get; set; }

	public Queue<Func<AccountTokenResponse>> Results { get; } = new();

	public Func<Task>? BeforeRefresh { get; set; }

	public Func<Task>? AfterRefresh { get; set; }

	public Func<Task>? BeforePollAnswer { get; set; }

	public Func<Task>? BeforeRevoke { get; set; }

	public bool Stall { get; set; }

	public TaskCompletionSource StallGate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	public List<string> IssuedRefreshTokens { get; } = [];

	public List<string> PresentedRefreshTokens { get; } = [];

	public List<string> RevokedTokens { get; } = [];

	public List<string> PolledDeviceCodes { get; } = [];

	/// <summary>Answers for successive polls. An empty queue keeps answering <c>Pending</c>, which is what
	/// a user who has not confirmed yet looks like.</summary>
	public Queue<AccountDevicePollResult> PollResults { get; } = new();

	public AccountDeviceAuthorization DeviceAuthorization { get; set; } = new("device-code-1",
		"1234-5678",
		new Uri("https://auth.macro-deck.app/device"),
		new Uri("https://auth.macro-deck.app/device?user_code=1234-5678"),
		TimeSpan.FromMinutes(15),
		TimeSpan.FromSeconds(5));

	public Exception? DeviceAuthorizationFailure { get; set; }

	/// <summary>When set, every poll throws it - a network failure rather than a protocol answer.</summary>
	public Exception? PollFailure { get; set; }

	public int RefreshCount => Volatile.Read(ref _refreshes);

	public int DeviceAuthorizationCount => Volatile.Read(ref _deviceAuthorizations);

	public int PollCount => Volatile.Read(ref _polls);

	public int RevokeCount => Volatile.Read(ref _revokes);

	public string? CurrentRefreshToken
	{
		get
		{
			lock (_sync)
			{
				return IssuedRefreshTokens.Count == 0 ? null : IssuedRefreshTokens[^1];
			}
		}
	}

	public bool ChainIsAlive
	{
		get
		{
			lock (_sync)
			{
				return IssuedRefreshTokens.Count > 0 && !_issued[IssuedRefreshTokens[^1]].Authorization.Revoked;
			}
		}
	}

	public Task<AccountDeviceAuthorization> RequestDeviceAuthorization(CancellationToken cancellationToken)
	{
		Interlocked.Increment(ref _deviceAuthorizations);

		return DeviceAuthorizationFailure is { } failure
			? Task.FromException<AccountDeviceAuthorization>(failure)
			: Task.FromResult(DeviceAuthorization);
	}

	public async Task<AccountDevicePollResult> PollDeviceToken(
		string deviceCode,
		CancellationToken cancellationToken)
	{
		Interlocked.Increment(ref _polls);
		lock (_sync)
		{
			PolledDeviceCodes.Add(deviceCode);
		}

		await Gate(cancellationToken);

		if (BeforePollAnswer is { } hook)
		{
			await hook();
		}

		if (PollFailure is { } failure)
		{
			throw failure;
		}

		AccountDevicePollResult? scripted;
		lock (_sync)
		{
			scripted = PollResults.Count > 0 ? PollResults.Dequeue() : null;
		}

		if (scripted is null)
		{
			return new AccountDevicePollResult(AccountDevicePollStatus.Pending);
		}

		if (scripted.Status is not AccountDevicePollStatus.Success)
		{
			return scripted;
		}

		lock (_sync)
		{
			return scripted with { Tokens = scripted.Tokens ?? Mint(new Authorization()) };
		}
	}

	public async Task<AccountTokenResponse> Refresh(string refreshToken, CancellationToken cancellationToken)
	{
		Interlocked.Increment(ref _refreshes);
		lock (_sync)
		{
			PresentedRefreshTokens.Add(refreshToken);
		}

		if (BeforeRefresh is { } hook)
		{
			await hook();
		}

		await Gate(cancellationToken);

		// A scripted outcome is applied before the token is validated: a transport failure must never
		// redeem or invalidate the token the attempt presented.
		if (Dequeue() is { } scripted)
		{
			return scripted();
		}

		AccountTokenResponse issued;
		lock (_sync)
		{
			if (!_issued.TryGetValue(refreshToken, out var state))
			{
				throw new AccountAuthRejectedException("invalid_grant: unknown refresh token.");
			}

			if (state.Authorization.Revoked)
			{
				throw new AccountAuthRejectedException("invalid_grant: the authorization was revoked.");
			}

			if (state.Redeemed)
			{
				// Replaying a redeemed refresh token revokes the whole authorization on the real server.
				state.Authorization.Revoked = true;
				throw new AccountAuthRejectedException("invalid_grant: the refresh token was already redeemed.");
			}

			if (_time.GetUtcNow() > state.ExpiresAt)
			{
				throw new AccountAuthRejectedException("invalid_grant: the refresh token expired.");
			}

			state.Redeemed = true;
			issued = Mint(state.Authorization);
		}

		if (AfterRefresh is { } after)
		{
			await after();
		}

		return issued;
	}

	public async Task Revoke(string refreshToken, CancellationToken cancellationToken)
	{
		if (BeforeRevoke is { } hook)
		{
			await hook().WaitAsync(cancellationToken);
		}

		Interlocked.Increment(ref _revokes);
		lock (_sync)
		{
			RevokedTokens.Add(refreshToken);
			if (_issued.TryGetValue(refreshToken, out var state))
			{
				state.Authorization.Revoked = true;
			}
		}

		if (Dequeue() is { } scripted)
		{
			scripted();
		}
	}

	public async Task<string> FetchSigningKeys(CancellationToken cancellationToken)
	{
		Interlocked.Increment(ref _keyFetches);
		if (BeforeKeys is { } hook)
		{
			await hook(cancellationToken);
		}

		return KeysFailure is { } failure ? throw failure : PublishedKeys;
	}

	public static Func<AccountTokenResponse> Unreachable()
	{
		return () => throw new AccountAuthTransientException("The Macro Deck account service could not be reached.",
			new HttpRequestException("connection refused"));
	}

	public static Func<AccountTokenResponse> ServerError(int status)
	{
		return () => throw new AccountAuthTransientException($"The Macro Deck account service answered {status}.");
	}

	public static Func<AccountTokenResponse> MalformedBody()
	{
		return () => throw new AccountAuthTransientException(
			"The Macro Deck account service returned an unreadable token response.");
	}

	public static Func<AccountTokenResponse> InvalidGrant()
	{
		return () => throw new AccountAuthRejectedException(
			"Macro Deck Account rejected the credential: invalid_grant.");
	}

	public static Func<AccountTokenResponse> Suspended()
	{
		return () => throw new AccountSuspendedException("This account has been suspended.");
	}

	public static Func<AccountTokenResponse> RateLimited(TimeSpan retryAfter)
	{
		return () => throw new AccountAuthTransientException(
			"The Macro Deck account service is rate-limiting the token endpoint.")
		{
			IsRateLimit = true, RetryAfter = retryAfter
		};
	}

	public AccountCredential SeedCredential(DateTimeOffset issuedAt)
	{
		lock (_sync)
		{
			var token = $"refresh-{++_minted}";
			_issued[token] = new Issued(new Authorization(), issuedAt + _refreshTokenLifetime);
			IssuedRefreshTokens.Add(token);

			return new AccountCredential(token, Subject, DisplayName, Picture, issuedAt);
		}
	}

	private async Task Gate(CancellationToken cancellationToken)
	{
		if (Stall)
		{
			await StallGate.Task.WaitAsync(cancellationToken);
		}
	}

	private Func<AccountTokenResponse>? Dequeue()
	{
		lock (_sync)
		{
			return Results.Count > 0 ? Results.Dequeue() : null;
		}
	}

	private AccountTokenResponse Mint(Authorization authorization)
	{
		var now = _time.GetUtcNow();
		var token = $"refresh-{++_minted}";
		_issued[token] = new Issued(authorization, now + _refreshTokenLifetime);
		IssuedRefreshTokens.Add(token);

		var idToken = AccountJwt.Create(Subject,
			DisplayName,
			Picture,
			CreatorUsername,
			now + TimeSpan.FromHours(1),
			key: SigningKey);

		return new AccountTokenResponse($"access-{_minted}",
			token,
			AlterIdToken?.Invoke(idToken) ?? idToken,
			_accessTokenLifetime);
	}

	// One per sign-in, like the issuer's own sessions: ending one leaves the others alone.
	private sealed class Authorization
	{
		public bool Revoked { get; set; }
	}

	private sealed class Issued
	{
		public Issued(Authorization authorization, DateTimeOffset expiresAt)
		{
			Authorization = authorization;
			ExpiresAt = expiresAt;
		}

		public Authorization Authorization { get; }

		public DateTimeOffset ExpiresAt { get; }

		public bool Redeemed { get; set; }
	}
}
