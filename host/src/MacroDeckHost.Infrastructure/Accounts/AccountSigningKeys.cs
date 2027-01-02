using MacroDeckHost.Application.Accounts;
using Microsoft.IdentityModel.Tokens;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Accounts;

public sealed class AccountSigningKeys : IDisposable
{
	// A key the issuer withdrew stops being trusted after this long.
	internal static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);

	internal static readonly TimeSpan MinRefetchInterval = TimeSpan.FromMinutes(5);

	private readonly IAccountIdentityClient _identityClient;
	private readonly TimeProvider _timeProvider;
	private readonly ILogger _logger;
	private readonly SemaphoreSlim _gate = new(1, 1);

	private List<JsonWebKey> _keys = [];
	private DateTimeOffset _fetchedAt;

	public AccountSigningKeys(IAccountIdentityClient identityClient, TimeProvider timeProvider, ILogger logger)
	{
		_identityClient = identityClient;
		_timeProvider = timeProvider;
		_logger = logger.ForContext<AccountSigningKeys>();
	}

	public async Task Ensure(CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken);
		try
		{
			await EnsureLoaded(cancellationToken);
		}
		finally
		{
			_gate.Release();
		}
	}

	public async Task<SecurityKey?> Find(string keyId, CancellationToken cancellationToken)
	{
		await _gate.WaitAsync(cancellationToken);
		try
		{
			await EnsureLoaded(cancellationToken);

			if (Cached(keyId) is { } cached)
			{
				return cached;
			}

			// Only a completed fetch starts the interval, so a rollover during an outage is picked up on the next try.
			if (Age < MinRefetchInterval)
			{
				return null;
			}

			await Fetch(cancellationToken);
			return Cached(keyId);
		}
		finally
		{
			_gate.Release();
		}
	}

	public void Dispose()
	{
		_gate.Dispose();
	}

	// Absolute, so a clock that was set back cannot keep old keys alive.
	private TimeSpan Age => (_timeProvider.GetUtcNow() - _fetchedAt).Duration();

	private JsonWebKey? Cached(string keyId)
	{
		return _keys.FirstOrDefault(key => string.Equals(key.Kid, keyId, StringComparison.Ordinal));
	}

	private async Task EnsureLoaded(CancellationToken cancellationToken)
	{
		if (_keys.Count > 0 && Age < MaxAge)
		{
			return;
		}

		try
		{
			await Fetch(cancellationToken);
		}
		catch (AccountAuthTransientException ex) when (_keys.Count > 0)
		{
			_logger.Debug(ex, "Keeping the known Macro Deck account signing keys; they could not be read again");
		}
	}

	private async Task Fetch(CancellationToken cancellationToken)
	{
		var keys = Parse(await _identityClient.FetchSigningKeys(cancellationToken));
		if (keys.Count == 0)
		{
			throw new AccountAuthTransientException("The Macro Deck account service published no usable signing key.");
		}

		_keys = keys;
		_fetchedAt = _timeProvider.GetUtcNow();
	}

	private static List<JsonWebKey> Parse(string body)
	{
		try
		{
			return new JsonWebKeySet(body).Keys.Where(IsPublicSignatureKey).ToList();
		}
		catch (Exception ex)
		{
			throw new AccountAuthTransientException("The Macro Deck account service returned unreadable signing keys.",
				ex);
		}
	}

	private static bool IsPublicSignatureKey(JsonWebKey key)
	{
		return key.Kty is JsonWebAlgorithmsKeyTypes.RSA or JsonWebAlgorithmsKeyTypes.EllipticCurve
			&& key.Use is null or "" or JsonWebKeyUseNames.Sig
			&& !string.IsNullOrEmpty(key.Kid);
	}
}
