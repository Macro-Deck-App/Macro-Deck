using System.Globalization;
using System.Net;
using System.Text.Json;
using MacroDeckHost.Application.Accounts;

namespace MacroDeckHost.Infrastructure.Accounts;

public sealed class AccountIdentityClient : IAccountIdentityClient, IDisposable
{
	public const string HttpClientName = "macrodeck-account";

	private static readonly HashSet<string> _deadCredentialErrors = new(StringComparer.Ordinal)
	{
		"Errors.User.RefreshToken.Invalid", "Errors.OIDCSession.RefreshTokenInvalid", "Errors.User.NotActive"
	};

	private readonly HttpClient _http;
	private readonly bool _ownsClient;
	private readonly AccountEndpoints _endpoints;

	public AccountIdentityClient(IHttpClientFactory httpClientFactory, AccountEndpoints endpoints)
	{
		_http = httpClientFactory.CreateClient(HttpClientName);
		_ownsClient = false;
		_endpoints = endpoints;
	}

	internal AccountIdentityClient(HttpMessageHandler handler, AccountEndpoints endpoints)
	{
		_http = new HttpClient(handler, false) { Timeout = TimeSpan.FromSeconds(15) };
		_ownsClient = true;
		_endpoints = endpoints;
	}

	public async Task<AccountDeviceAuthorization> RequestDeviceAuthorization(CancellationToken cancellationToken)
	{
		using var response = await Post(_endpoints.DeviceAuthorizationEndpoint,
			new Dictionary<string, string>(StringComparer.Ordinal)
			{
				["client_id"] = _endpoints.ClientId, ["scope"] = AccountEndpoints.Scope
			},
			cancellationToken);

		var body = await ReadBody(response, cancellationToken);

		if (!response.IsSuccessStatusCode)
		{
			throw Classify(response, body);
		}

		using var document = ParseOrThrow(body);
		var root = document.RootElement;

		var deviceCode = ReadString(root, "device_code");
		var userCode = ReadString(root, "user_code");
		var verificationUri = ReadVerificationUri(root, "verification_uri");

		if (deviceCode is null || userCode is null || verificationUri is null)
		{
			throw new AccountAuthTransientException(
				"The Macro Deck account service returned an incomplete device authorization.");
		}

		return new AccountDeviceAuthorization(deviceCode,
			userCode,
			verificationUri,
			ReadVerificationUri(root, "verification_uri_complete") ?? verificationUri,
			TimeSpan.FromSeconds(ReadInt(root, "expires_in") ?? 900),
			TimeSpan.FromSeconds(ReadInt(root, "interval") ?? 5));
	}

	public async Task<AccountDevicePollResult> PollDeviceToken(
		string deviceCode,
		CancellationToken cancellationToken)
	{
		using var response = await Post(_endpoints.TokenEndpoint,
			new Dictionary<string, string>(StringComparer.Ordinal)
			{
				["grant_type"] = AccountEndpoints.DeviceCodeGrantType,
				["device_code"] = deviceCode,
				["client_id"] = _endpoints.ClientId
			},
			cancellationToken);

		var body = await ReadBody(response, cancellationToken);

		if (response.IsSuccessStatusCode)
		{
			return new AccountDevicePollResult(AccountDevicePollStatus.Success, ReadTokens(body));
		}

		// Deliberately not Classify: there, access_denied means the account is suspended. On a device poll
		// it means the user declined this authorization, which must not touch the session's suspension
		// state or its stored credential.
		var (error, description) = ReadError(body);

		return error switch
		{
			"authorization_pending" => new AccountDevicePollResult(AccountDevicePollStatus.Pending),
			"slow_down" => new AccountDevicePollResult(AccountDevicePollStatus.SlowDown),
			"access_denied" => new AccountDevicePollResult(AccountDevicePollStatus.Denied, null, description),
			// invalid_grant is what an unknown or already redeemed device code answers, which for a poll is
			// indistinguishable from an expired one.
			"expired_token" or "invalid_grant" => new AccountDevicePollResult(AccountDevicePollStatus.Expired,
				null,
				description),
			_ when response.StatusCode is HttpStatusCode.TooManyRequests =>
				throw new AccountAuthTransientException(
					"The Macro Deck account service is rate-limiting the token endpoint.")
				{
					IsRateLimit = true, RetryAfter = ReadRetryAfter(response)
				},
			_ => throw new AccountAuthTransientException(error is { Length: > 0 }
				? $"The Macro Deck account service answered {(int)response.StatusCode} ({error}) while polling."
				: $"The Macro Deck account service answered {(int)response.StatusCode} while polling.")
		};
	}

	public async Task<AccountTokenResponse> Refresh(string refreshToken, CancellationToken cancellationToken)
	{
		using var response = await Post(_endpoints.TokenEndpoint,
			new Dictionary<string, string>(StringComparer.Ordinal)
			{
				["grant_type"] = "refresh_token",
				["refresh_token"] = refreshToken,
				["client_id"] = _endpoints.ClientId
			},
			cancellationToken);
		var body = await ReadBody(response, cancellationToken);

		if (response.IsSuccessStatusCode)
		{
			return ReadTokens(body);
		}

		// ZITADEL answers a dead credential with invalid_request carrying its message key, never invalid_grant.
		// Only these keys mean the credential is gone; Errors.Internal and the rest are its own outages.
		if (response.StatusCode is HttpStatusCode.BadRequest
			&& ReadError(body) is ("invalid_request", { } key)
			&& _deadCredentialErrors.Contains(key))
		{
			throw new AccountAuthRejectedException("Macro Deck Account rejected the credential.");
		}

		throw Classify(response, body);
	}

	public async Task Revoke(string refreshToken, CancellationToken cancellationToken)
	{
		using var response = await Post(_endpoints.RevokeEndpoint,
			new Dictionary<string, string>(StringComparer.Ordinal)
			{
				["token"] = refreshToken,
				["token_type_hint"] = "refresh_token",
				["client_id"] = _endpoints.ClientId
			},
			cancellationToken);

		if (!response.IsSuccessStatusCode)
		{
			var body = await ReadBody(response, cancellationToken);
			throw Classify(response, body);
		}
	}

	public async Task<string> FetchSigningKeys(CancellationToken cancellationToken)
	{
		using var request = new HttpRequestMessage(HttpMethod.Get, _endpoints.KeysEndpoint);
		using var response = await Send(request, cancellationToken);

		// Deliberately not Classify: no answer about the keys says anything about the credential.
		if (!response.IsSuccessStatusCode)
		{
			throw new AccountAuthTransientException(
				$"The Macro Deck account service answered {(int)response.StatusCode} to a request for its signing keys.")
			{
				IsRateLimit = response.StatusCode is HttpStatusCode.TooManyRequests,
				RetryAfter = ReadRetryAfter(response)
			};
		}

		return await ReadBody(response, cancellationToken);
	}

	public void Dispose()
	{
		if (_ownsClient)
		{
			_http.Dispose();
		}
	}

	private static AccountTokenResponse ReadTokens(string body)
	{
		using var document = ParseOrThrow(body);
		var root = document.RootElement;

		var accessToken = ReadString(root, "access_token");
		var refreshToken = ReadString(root, "refresh_token");
		var idToken = ReadString(root, "id_token");

		if (accessToken is null || refreshToken is null || idToken is null)
		{
			throw new AccountAuthTransientException(
				"The Macro Deck account service returned an incomplete token response.");
		}

		return new AccountTokenResponse(accessToken,
			refreshToken,
			idToken,
			TimeSpan.FromSeconds(ReadInt(root, "expires_in") ?? 600));
	}

	private static JsonDocument ParseOrThrow(string body)
	{
		try
		{
			return JsonDocument.Parse(body);
		}
		catch (JsonException ex)
		{
			throw new AccountAuthTransientException("The Macro Deck account service returned an unreadable response.",
				ex);
		}
	}

	private async Task<HttpResponseMessage> Post(
		string url,
		Dictionary<string, string> form,
		CancellationToken cancellationToken)
	{
		// A public client: the client_id travels in the form body and there is no secret to send anywhere,
		// in any header or any field.
		using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent(form) };

		return await Send(request, cancellationToken);
	}

	private async Task<HttpResponseMessage> Send(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		try
		{
			return await _http.SendAsync(request, cancellationToken);
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			throw new AccountAuthTransientException("The request to the Macro Deck account service timed out.");
		}
		catch (HttpRequestException ex)
		{
			throw new AccountAuthTransientException("The Macro Deck account service could not be reached.", ex);
		}
	}

	private static async Task<string> ReadBody(HttpResponseMessage response, CancellationToken cancellationToken)
	{
		try
		{
			return await response.Content.ReadAsStringAsync(cancellationToken);
		}
		catch (HttpRequestException ex)
		{
			throw new AccountAuthTransientException(
				"The response from the Macro Deck account service could not be read.",
				ex);
		}
	}

	private static Exception Classify(HttpResponseMessage response, string body)
	{
		var (error, description) = ReadError(body);

		// access_denied for a suspended account does not revoke the authorization, so it must never be
		// treated as a reason to drop the credential.
		if (string.Equals(error, "access_denied", StringComparison.Ordinal))
		{
			return new AccountSuspendedException(description ?? "This account has been suspended.");
		}

		if (string.Equals(error, "invalid_grant", StringComparison.Ordinal))
		{
			return new AccountAuthRejectedException(description is { Length: > 0 }
				? $"Macro Deck Account rejected the credential: {description}"
				: "Macro Deck Account rejected the credential.");
		}

		if (response.StatusCode is HttpStatusCode.TooManyRequests)
		{
			return new AccountAuthTransientException(
				"The Macro Deck account service is rate-limiting the token endpoint.")
			{
				IsRateLimit = true, RetryAfter = ReadRetryAfter(response)
			};
		}

		// invalid_client, invalid_request and unsupported_grant_type are our own bug, not the user's: the
		// credential is kept and retried on the normal schedule so that shipping a fix restores the
		// session without an interactive sign-in.
		return new AccountAuthTransientException(error is { Length: > 0 }
			? $"The Macro Deck account service answered {(int)response.StatusCode} ({error})."
			: $"The Macro Deck account service answered {(int)response.StatusCode}.");
	}

	private static TimeSpan? ReadRetryAfter(HttpResponseMessage response)
	{
		var retryAfter = response.Headers.RetryAfter;

		if (retryAfter?.Delta is { } delta)
		{
			return delta;
		}

		return retryAfter?.Date is { } date && date > DateTimeOffset.UtcNow ? date - DateTimeOffset.UtcNow : null;
	}

	private static (string? Error, string? Description) ReadError(string body)
	{
		if (string.IsNullOrWhiteSpace(body))
		{
			return (null, null);
		}

		try
		{
			using var document = JsonDocument.Parse(body);
			var root = document.RootElement;

			return root.ValueKind is JsonValueKind.Object
				? (ReadString(root, "error"), ReadString(root, "error_description"))
				: (null, null);
		}
		catch (JsonException)
		{
			return (null, null);
		}
	}

	private Uri? ReadVerificationUri(JsonElement root, string name)
	{
		return ReadString(root, name) is { Length: > 0 } value
			&& Uri.TryCreate(value, UriKind.Absolute, out var uri)
			&& (uri.Scheme == Uri.UriSchemeHttps || uri.IsLoopback && HasSchemeOfIssuer(uri))
				? uri
				: null;
	}

	private bool HasSchemeOfIssuer(Uri uri)
	{
		return uri.Scheme == new Uri(_endpoints.Issuer).Scheme;
	}

	private static string? ReadString(JsonElement root, string name)
	{
		return root.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String
			? value.GetString()
			: null;
	}

	private static int? ReadInt(JsonElement root, string name)
	{
		if (!root.TryGetProperty(name, out var value))
		{
			return null;
		}

		return value.ValueKind switch
		{
			JsonValueKind.Number when value.TryGetInt32(out var number) => number,
			JsonValueKind.String when int.TryParse(value.GetString(),
				NumberStyles.Integer,
				CultureInfo.InvariantCulture,
				out var parsed) => parsed,
			_ => null
		};
	}
}
