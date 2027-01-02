using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MacroDeckHost.Tests.UnitTests.Accounts;

internal sealed class AccountTestKey
{
	public static readonly AccountTestKey Issuer = new("issuer-key-1");
	public static readonly AccountTestKey NextIssuer = new("issuer-key-2");
	public static readonly AccountTestKey Foreign = new("issuer-key-1");

	private readonly RSA _rsa = RSA.Create(2048);

	private AccountTestKey(string id)
	{
		Id = id;
	}

	public string Id { get; }

	public string PublicKeyPem => _rsa.ExportSubjectPublicKeyInfoPem();

	public string Sign(string signingInput)
	{
		lock (_rsa)
		{
			return AccountJwt.Encode(_rsa.SignData(Encoding.ASCII.GetBytes(signingInput),
				HashAlgorithmName.SHA256,
				RSASignaturePadding.Pkcs1));
		}
	}

	public static string Jwks(params AccountTestKey[] keys)
	{
		return JsonSerializer.Serialize(new { keys = keys.Select(key => key.ToJwk("sig")) });
	}

	public static string EncryptionJwks(AccountTestKey key)
	{
		return JsonSerializer.Serialize(new { keys = new[] { key.ToJwk("enc") } });
	}

	private object ToJwk(string use)
	{
		var parameters = _rsa.ExportParameters(false);

		return new
		{
			kty = "RSA",
			use,
			alg = "RS256",
			kid = Id,
			n = AccountJwt.Encode(parameters.Modulus!),
			e = AccountJwt.Encode(parameters.Exponent!)
		};
	}
}
