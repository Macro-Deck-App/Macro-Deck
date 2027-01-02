using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MacroDeckHost.Application.Accounts;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

internal static class AccountJwt
{
	public static string Create(
		string subject,
		string? name = "Ada Lovelace",
		string? picture = null,
		string? preferredUsername = null,
		DateTimeOffset? expires = null,
		string? issuer = null,
		string[]? audiences = null,
		string? authorizedParty = null,
		AccountTestKey? key = null,
		string? keyId = null,
		bool neverExpires = false,
		DateTimeOffset? notBefore = null)
	{
		key ??= AccountTestKey.Issuer;
		var payload = new Dictionary<string, object?>(StringComparer.Ordinal)
		{
			["iss"] = issuer ?? AccountEndpoints.Production.Issuer,
			["aud"] = audiences ?? [AccountEndpoints.Production.ClientId],
			["sub"] = subject
		};

		if (!neverExpires)
		{
			payload["exp"] = (expires ?? DateTimeOffset.UtcNow.AddYears(10)).ToUnixTimeSeconds();
		}

		if (notBefore is { } start)
		{
			payload["nbf"] = start.ToUnixTimeSeconds();
		}

		if (authorizedParty is not null)
		{
			payload["azp"] = authorizedParty;
		}

		if (name is not null)
		{
			payload["name"] = name;
		}

		if (picture is not null)
		{
			payload["picture"] = picture;
		}

		if (preferredUsername is not null)
		{
			payload["preferred_username"] = preferredUsername;
		}

		var signingInput = $"{Header("RS256", keyId ?? key.Id)}.{Segment(payload)}";

		return $"{signingInput}.{key.Sign(signingInput)}";
	}

	public static string WithSubject(string token, string subject)
	{
		var segments = token.Split('.');
		var payload = JsonSerializer.Deserialize<Dictionary<string, object?>>(Decode(segments[1]))!;
		payload["sub"] = subject;

		return $"{segments[0]}.{Segment(payload)}.{segments[2]}";
	}

	public static string WithTamperedSignature(string token)
	{
		var segments = token.Split('.');
		var signature = Decode(segments[2]);
		signature[0] ^= 0xFF;

		return $"{segments[0]}.{segments[1]}.{Encode(signature)}";
	}

	public static string Unsigned(string token)
	{
		return $"{Header("none", AccountTestKey.Issuer.Id)}.{token.Split('.')[1]}.";
	}

	public static string SignedWithSharedSecret(string token, string secret)
	{
		var signingInput = $"{Header("HS256", AccountTestKey.Issuer.Id)}.{token.Split('.')[1]}";
		var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.ASCII.GetBytes(signingInput));

		return $"{signingInput}.{Encode(signature)}";
	}

	public static string Encode(byte[] bytes)
	{
		return Convert.ToBase64String(bytes)
			.TrimEnd('=')
			.Replace('+', '-')
			.Replace('/', '_');
	}

	private static byte[] Decode(string segment)
	{
		var padded = segment.Replace('-', '+').Replace('_', '/');

		return Convert.FromBase64String(padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '='));
	}

	private static string Header(string algorithm, string keyId)
	{
		return Segment(new Dictionary<string, object?>(StringComparer.Ordinal)
		{
			["alg"] = algorithm, ["typ"] = "JWT", ["kid"] = keyId
		});
	}

	private static string Segment(Dictionary<string, object?> values)
	{
		return Encode(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(values)));
	}
}
