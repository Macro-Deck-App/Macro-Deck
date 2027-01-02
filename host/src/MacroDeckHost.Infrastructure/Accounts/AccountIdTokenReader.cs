using MacroDeckHost.Application.Accounts;
using Microsoft.IdentityModel.JsonWebTokens;

namespace MacroDeckHost.Infrastructure.Accounts;

public sealed record AccountIdTokenClaims(
	string Subject,
	string DisplayName,
	string? PictureUrl,
	string? CreatorUsername);

public static class AccountIdTokenReader
{
	private const string CreatorUsernameClaim = "preferred_username";

	private static readonly TimeSpan _clockSkew = TimeSpan.FromMinutes(2);

	// Display-only claims trusted through the direct TLS channel to the token endpoint, so no JWKS check.
	// Any decision taken off them (role gate, entitlement) makes JWKS validation required (ADR 0054).
	public static AccountIdTokenClaims Read(
		string idToken,
		AccountEndpoints endpoints,
		string? expectedNonce,
		TimeProvider timeProvider)
	{
		JsonWebToken token;
		try
		{
			token = new JsonWebToken(idToken);
		}
		catch (Exception ex)
		{
			throw new AccountAuthTransientException("The Macro Deck account service returned an unreadable id token.",
				ex);
		}

		if (!IssuerMatches(token.Issuer, endpoints.Issuer))
		{
			throw new AccountAuthTransientException(
				$"The id token was issued by {token.Issuer} instead of {endpoints.Issuer}.");
		}

		if (!token.Audiences.Contains(endpoints.ClientId, StringComparer.Ordinal))
		{
			throw new AccountAuthTransientException("The id token was not issued for this client.");
		}

		if (string.IsNullOrEmpty(token.Subject))
		{
			throw new AccountAuthTransientException("The id token carries no subject.");
		}

		if (token.ValidTo != DateTime.MinValue
			&& new DateTimeOffset(token.ValidTo, TimeSpan.Zero) + _clockSkew < timeProvider.GetUtcNow())
		{
			throw new AccountAuthTransientException("The id token has already expired.");
		}

		// A refresh returns an id token without a nonce, so a nonce is only required where one was sent -
		// the code exchange - and there it must match exactly.
		if (expectedNonce is not null
			&& !string.Equals(ReadClaim(token, "nonce"), expectedNonce, StringComparison.Ordinal))
		{
			throw new AccountAuthRejectedException("The id token does not answer this sign-in attempt.");
		}

		return new AccountIdTokenClaims(token.Subject,
			ReadClaim(token, "name") ?? token.Subject,
			ReadClaim(token, "picture"),
			ReadClaim(token, CreatorUsernameClaim));
	}

	private static bool IssuerMatches(string? issuer, string expected)
	{
		return issuer is not null
			&& string.Equals(issuer.TrimEnd('/'),
				expected.TrimEnd('/'),
				StringComparison.OrdinalIgnoreCase);
	}

	private static string? ReadClaim(JsonWebToken token, string type)
	{
		var claim = token.Claims.FirstOrDefault(c => string.Equals(c.Type, type, StringComparison.Ordinal));

		return string.IsNullOrEmpty(claim?.Value) ? null : claim.Value;
	}
}
