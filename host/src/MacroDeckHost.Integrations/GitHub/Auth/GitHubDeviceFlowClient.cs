using System.Globalization;
using System.Net;
using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Auth;

internal sealed record GitHubDeviceCode(
	string DeviceCode,
	string UserCode,
	string VerificationUri,
	TimeSpan ExpiresIn,
	TimeSpan Interval);

internal enum GitHubDevicePollStatus
{
	Success,
	Pending,
	SlowDown,
	Expired,
	Denied,
	Rejected
}

internal sealed record GitHubDevicePoll(GitHubDevicePollStatus Status)
{
	public string? AccessToken { get; init; }

	public string? Scopes { get; init; }

	public TimeSpan? Interval { get; init; }

	public string? Error { get; init; }
}

internal interface IGitHubDeviceFlowClient
{
	Task<GitHubDeviceCode> RequestCodeAsync(
		GitHubEndpoints endpoints,
		string clientId,
		string scopes,
		CancellationToken cancellationToken);

	Task<GitHubDevicePoll> PollAsync(
		GitHubEndpoints endpoints,
		string clientId,
		string deviceCode,
		CancellationToken cancellationToken);
}

internal sealed class GitHubDeviceFlowClient : IGitHubDeviceFlowClient
{
	public const string BuiltInClientId = "Ov23liwKefoE203KdP49";

	public const string GrantType = "urn:ietf:params:oauth:grant-type:device_code";

	private static readonly Lazy<HttpClient> _shared = new(()
		=> IntegrationHttp.CreateClient(GitHubClient.RequestTimeout,
			handler => handler.AllowAutoRedirect = false));

	private readonly HttpClient _http;

	public GitHubDeviceFlowClient()
		: this(_shared.Value)
	{
	}

	internal GitHubDeviceFlowClient(HttpClient http)
	{
		_http = http;
	}

	public async Task<GitHubDeviceCode> RequestCodeAsync(
		GitHubEndpoints endpoints,
		string clientId,
		string scopes,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(endpoints);

		var (status, root) = await PostAsync(new Uri(endpoints.Web, "login/device/code"),
			new Dictionary<string, string>(StringComparer.Ordinal) { ["client_id"] = clientId, ["scope"] = scopes },
			cancellationToken);

		using (root)
		{
			var element = root.RootElement;
			if (status != HttpStatusCode.OK || GitHubJson.String(element, "error") is { } error)
			{
				throw new GitHubException(GitHubFailureKind.Invalid,
					$"GitHub refused the device authorization request ({(int)status}).",
					detail: GitHubJson.String(element, "error_description") ?? GitHubJson.String(element, "error"));
			}

			var deviceCode = GitHubJson.String(element, "device_code");
			var userCode = GitHubJson.String(element, "user_code");
			var verificationUri = GitHubJson.String(element, "verification_uri");
			if (deviceCode is null || userCode is null || verificationUri is null)
			{
				throw new GitHubException(GitHubFailureKind.Invalid, "GitHub returned an incomplete device code.");
			}

			return new GitHubDeviceCode(deviceCode,
				userCode,
				verificationUri,
				TimeSpan.FromSeconds(GitHubJson.Long(element, "expires_in") ?? 900),
				TimeSpan.FromSeconds(GitHubJson.Long(element, "interval") ?? 5));
		}
	}

	public async Task<GitHubDevicePoll> PollAsync(
		GitHubEndpoints endpoints,
		string clientId,
		string deviceCode,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(endpoints);

		var (status, root) = await PostAsync(new Uri(endpoints.Web, "login/oauth/access_token"),
			new Dictionary<string, string>(StringComparer.Ordinal)
			{
				["client_id"] = clientId,
				["device_code"] = deviceCode,
				["grant_type"] = GrantType
			},
			cancellationToken);

		using (root)
		{
			var element = root.RootElement;
			if ((int)status >= 500 || status == HttpStatusCode.TooManyRequests)
			{
				return new GitHubDevicePoll(GitHubDevicePollStatus.SlowDown);
			}

			if (GitHubJson.String(element, "access_token") is { Length: > 0 } token)
			{
				return new GitHubDevicePoll(GitHubDevicePollStatus.Success)
				{
					AccessToken = token,
					Scopes = GitHubJson.String(element, "scope")
				};
			}

			var error = GitHubJson.String(element, "error");
			var interval = GitHubJson.Long(element, "interval") is { } seconds
				? TimeSpan.FromSeconds(seconds)
				: (TimeSpan?)null;
			return error switch
			{
				"authorization_pending" => new GitHubDevicePoll(GitHubDevicePollStatus.Pending),
				"slow_down" => new GitHubDevicePoll(GitHubDevicePollStatus.SlowDown) { Interval = interval },
				"expired_token" or "token_expired" => new GitHubDevicePoll(GitHubDevicePollStatus.Expired),
				"access_denied" => new GitHubDevicePoll(GitHubDevicePollStatus.Denied),
				_ => new GitHubDevicePoll(GitHubDevicePollStatus.Rejected)
				{
					Error = error ?? ((int)status).ToString(CultureInfo.InvariantCulture)
				}
			};
		}
	}

	private async Task<(HttpStatusCode Status, JsonDocument Body)> PostAsync(
		Uri url,
		Dictionary<string, string> form,
		CancellationToken cancellationToken)
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent(form) };
		request.Headers.Accept.ParseAdd("application/json");

		try
		{
			using var response = await _http.SendAsync(request, cancellationToken);
			var text = await response.Content.ReadAsStringAsync(cancellationToken);
			try
			{
				return (response.StatusCode, JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text));
			}
			catch (JsonException)
			{
				return (response.StatusCode, JsonDocument.Parse("{}"));
			}
		}
		catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
		{
			throw new GitHubException(GitHubFailureKind.Timeout, "GitHub did not answer the device login.", exception);
		}
		catch (HttpRequestException exception)
		{
			throw new GitHubException(GitHubFailureKind.Unreachable, "GitHub could not be reached.", exception);
		}
	}
}
