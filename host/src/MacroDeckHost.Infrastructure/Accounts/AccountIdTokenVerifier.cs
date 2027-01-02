using MacroDeckHost.Application.Accounts;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace MacroDeckHost.Infrastructure.Accounts;

public sealed record AccountIdTokenClaims(
	string Subject,
	string DisplayName,
	string? PictureUrl,
	string? CreatorUsername);

public sealed class AccountIdTokenRefusedException : Exception
{
	public AccountIdTokenRefusedException(string message, Exception? innerException = null)
		: base(message, innerException)
	{
	}
}

// No nonce is checked: a device authorization request cannot carry one (RFC 8628), see ADR 0054.
public sealed class AccountIdTokenVerifier
{
	private const string CreatorUsernameClaim = "preferred_username";

	private static readonly TimeSpan _clockSkew = TimeSpan.FromMinutes(2);

	private static readonly string[] _signatureAlgorithms =
	[
		SecurityAlgorithms.RsaSha256,
		SecurityAlgorithms.RsaSha384,
		SecurityAlgorithms.RsaSha512,
		SecurityAlgorithms.EcdsaSha256,
		SecurityAlgorithms.EcdsaSha384,
		SecurityAlgorithms.EcdsaSha512
	];

	private readonly AccountSigningKeys _signingKeys;
	private readonly AccountEndpoints _endpoints;
	private readonly TimeProvider _timeProvider;
	private readonly JsonWebTokenHandler _handler = new();

	public AccountIdTokenVerifier(AccountSigningKeys signingKeys, AccountEndpoints endpoints, TimeProvider timeProvider)
	{
		_signingKeys = signingKeys;
		_endpoints = endpoints;
		_timeProvider = timeProvider;
	}

	public Task EnsureKeys(CancellationToken cancellationToken)
	{
		return _signingKeys.Ensure(cancellationToken);
	}

	public async Task<AccountIdTokenClaims> Verify(
		string idToken,
		string? expectedSubject,
		CancellationToken cancellationToken)
	{
		var token = await VerifySignedToken(idToken, cancellationToken);

		// The audience also lists other clients, so the authorized party is what names this one.
		if (ReadClaim(token, JwtRegisteredClaimNames.Azp) is { } authorizedParty
			&& !string.Equals(authorizedParty, _endpoints.ClientId, StringComparison.Ordinal))
		{
			throw new AccountIdTokenRefusedException("The id token was not issued to this client.");
		}

		if (string.IsNullOrEmpty(token.Subject))
		{
			throw new AccountIdTokenRefusedException("The id token carries no subject.");
		}

		if (expectedSubject is not null
			&& !string.Equals(token.Subject, expectedSubject, StringComparison.Ordinal))
		{
			throw new AccountIdTokenRefusedException("The id token belongs to another account.");
		}

		return new AccountIdTokenClaims(token.Subject,
			ReadClaim(token, "name") ?? token.Subject,
			ReadClaim(token, "picture"),
			ReadClaim(token, CreatorUsernameClaim));
	}

	private async Task<JsonWebToken> VerifySignedToken(string idToken, CancellationToken cancellationToken)
	{
		string keyId;
		try
		{
			keyId = new JsonWebToken(idToken).Kid;
		}
		catch (Exception ex)
		{
			throw new AccountIdTokenRefusedException("The id token is unreadable.", ex);
		}

		if (string.IsNullOrEmpty(keyId))
		{
			throw new AccountIdTokenRefusedException("The id token does not name its signing key.");
		}

		var key = await _signingKeys.Find(keyId, cancellationToken)
			?? throw new AccountIdTokenRefusedException(
				"The id token is signed with a key the issuer does not publish.");

		var result = await _handler.ValidateTokenAsync(idToken,
			new TokenValidationParameters
			{
				IssuerSigningKey = key,
				TryAllIssuerSigningKeys = false,
				ValidAlgorithms = _signatureAlgorithms,
				IssuerValidator = ValidateIssuer,
				ValidAudience = _endpoints.ClientId,
				LifetimeValidator = IsWithinLifetime
			});

		return result is { IsValid: true, SecurityToken: JsonWebToken token }
			? token
			: throw new AccountIdTokenRefusedException("The id token failed validation.", result.Exception);
	}

	private string ValidateIssuer(string? issuer, SecurityToken token, TokenValidationParameters parameters)
	{
		return issuer is not null
			&& string.Equals(issuer.TrimEnd('/'), _endpoints.Issuer.TrimEnd('/'), StringComparison.Ordinal)
				? issuer
				: throw new SecurityTokenInvalidIssuerException("The id token was issued by another issuer.");
	}

	private bool IsWithinLifetime(
		DateTime? notBefore,
		DateTime? expires,
		SecurityToken token,
		TokenValidationParameters parameters)
	{
		var now = _timeProvider.GetUtcNow().UtcDateTime;

		return expires is { } end
			&& now < end + _clockSkew
			&& (notBefore is not { } start || now >= start - _clockSkew);
	}

	private static string? ReadClaim(JsonWebToken token, string type)
	{
		var claim = token.Claims.FirstOrDefault(c => string.Equals(c.Type, type, StringComparison.Ordinal));

		return string.IsNullOrEmpty(claim?.Value) ? null : claim.Value;
	}
}
