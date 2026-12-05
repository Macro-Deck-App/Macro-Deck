using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Protocol;

internal sealed partial class GitHubClient : IGitHubClient
{
	public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);

	public const int MaximumPages = 5;

	public const int MaximumCachedResponses = 256;

	public const string ApiVersion = "2022-11-28";

	private static readonly Lazy<HttpClient> _shared = new(CreateHttpClient);

	private readonly HttpClient _http;
	private readonly TimeSpan _timeout;
	private readonly TimeProvider _time;
	private readonly AuthenticationHeaderValue _authorization;
	private readonly GitHubRateLimits _limits;
	private readonly Lock _cacheSync = new();
	private readonly Dictionary<string, CachedResponse> _cache = new(StringComparer.Ordinal);

	public GitHubClient(GitHubEndpoints endpoints, string token)
		: this(endpoints, token, _shared.Value, RequestTimeout, TimeProvider.System)
	{
	}

	internal GitHubClient(GitHubEndpoints endpoints, string token, HttpClient http, TimeSpan timeout, TimeProvider time)
	{
		ArgumentNullException.ThrowIfNull(endpoints);
		ArgumentNullException.ThrowIfNull(token);
		ArgumentNullException.ThrowIfNull(http);

		Endpoints = endpoints;
		_http = http;
		_timeout = timeout;
		_time = time;
		_authorization = new AuthenticationHeaderValue("Bearer", token);
		_limits = new GitHubRateLimits(time);
	}

	public event EventHandler? Unauthorized;

	public GitHubEndpoints Endpoints { get; }

	public GitHubRateLimitState RateLimit(GitHubRateBucket bucket)
	{
		return _limits.State(bucket);
	}

	private Uri Api(string path)
	{
		return new Uri(Endpoints.Api, path);
	}

	private async Task<RawResponse> GetAsync(
		string path,
		GitHubRateBucket bucket,
		CancellationToken cancellationToken)
	{
		return await SendAsync(HttpMethod.Get, Api(path), bucket, null, cancellationToken);
	}

	private async Task<(List<JsonElement> Items, DateTimeOffset? Date, bool NotModified, TimeSpan? PollInterval)>
		GetPagedAsync(
			string path,
			string? arrayProperty,
			int limit,
			GitHubRateBucket bucket,
			CancellationToken cancellationToken)
	{
		var items = new List<JsonElement>();
		var perPage = Math.Clamp(limit, 1, 100);
		var separator = path.Contains('?', StringComparison.Ordinal) ? '&' : '?';
		var next = Api(string.Create(CultureInfo.InvariantCulture, $"{path}{separator}per_page={perPage}"));
		DateTimeOffset? date = null;
		TimeSpan? pollInterval = null;
		var notModified = true;

		for (var page = 0; page < MaximumPages && next is not null && items.Count < limit; page++)
		{
			var response = await SendAsync(HttpMethod.Get, next, bucket, null, cancellationToken);
			date ??= response.Date;
			pollInterval ??= response.PollInterval;
			notModified &= response.NotModified;

			using var document = Parse(response.Body, path);
			var list = arrayProperty is null
				? document.RootElement
				: GitHubJson.Property(document.RootElement, arrayProperty);
			if (list.ValueKind != JsonValueKind.Array)
			{
				throw Invalid(path);
			}

			var count = 0;
			foreach (var item in list.EnumerateArray())
			{
				items.Add(item.Clone());
				count++;
			}

			next = count == 0 ? null : NextPage(response.Link);
		}

		return (items.Count > limit ? items.GetRange(0, limit) : items, date, notModified, pollInterval);
	}

	private async Task<(JsonDocument Data, DateTimeOffset? Date)> GraphQlAsync(
		string query,
		JsonObject variables,
		CancellationToken cancellationToken)
	{
		var body = new JsonObject { ["query"] = query, ["variables"] = variables };
		var response = await SendAsync(HttpMethod.Post,
			Endpoints.GraphQl,
			GitHubRateBucket.GraphQl,
			body,
			cancellationToken);
		var document = Parse(response.Body, "graphql");
		var root = document.RootElement;

		var rateLimit = GitHubJson.Path(root, "data", "rateLimit");
		if (rateLimit.ValueKind == JsonValueKind.Object)
		{
			_limits.Record(GitHubRateBucket.GraphQl,
				(int?)GitHubJson.Long(rateLimit, "remaining"),
				GitHubJson.Date(rateLimit, "resetAt"));
		}

		var errors = GitHubJson.Property(root, "errors");
		if (errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0)
		{
			var first = errors[0];
			var type = GitHubJson.String(first, "type");
			var message = GitHubJson.String(first, "message");
			var kind = type switch
			{
				"NOT_FOUND" => GitHubFailureKind.NotFound,
				"FORBIDDEN" or "INSUFFICIENT_SCOPES" => GitHubFailureKind.MissingPermission,
				"RATE_LIMITED" => GitHubFailureKind.RateLimited,
				_ => GitHubFailureKind.Invalid
			};

			var data = GitHubJson.Property(root, "data");
			if (kind != GitHubFailureKind.Invalid || data.ValueKind != JsonValueKind.Object)
			{
				document.Dispose();
				if (kind == GitHubFailureKind.RateLimited)
				{
					var delay = _limits.Block(GitHubRateBucket.GraphQl, GitHubRateLimits.SecondaryLimitDelay);
					throw new GitHubException(kind,
						"GitHub is rate limiting GraphQL requests.",
						detail: message,
						bucket: GitHubRateBucket.GraphQl,
						retryAfter: delay);
				}

				throw new GitHubException(kind, $"GitHub refused the GraphQL query: {message}", detail: message);
			}
		}

		if (GitHubJson.Property(root, "data").ValueKind != JsonValueKind.Object)
		{
			document.Dispose();
			throw Invalid("graphql");
		}

		return (document, response.Date);
	}

	private async Task<RawResponse> SendAsync(
		HttpMethod method,
		Uri url,
		GitHubRateBucket bucket,
		JsonNode? body,
		CancellationToken cancellationToken)
	{
		_limits.ThrowIfBlocked(bucket);

		var cacheKey = method == HttpMethod.Get ? url.AbsoluteUri : null;
		CachedResponse? cached = null;
		if (cacheKey is not null)
		{
			lock (_cacheSync)
			{
				cached = _cache.GetValueOrDefault(cacheKey);
			}
		}

		using var request = new HttpRequestMessage(method, url);
		request.Headers.Authorization = _authorization;
		request.Headers.Accept.ParseAdd("application/vnd.github+json");
		request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", ApiVersion);
		if (cached is not null)
		{
			request.Headers.TryAddWithoutValidation("If-None-Match", cached.ETag);
		}

		if (body is not null)
		{
			request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
		}

		using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeout.CancelAfter(_timeout);

		try
		{
			using var response
				= await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
			RecordLimits(response, bucket);
			var date = response.Headers.Date;
			var pollInterval = Header(response, "X-Poll-Interval") is { } poll
				&& int.TryParse(poll, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds)
				&& seconds > 0
					? TimeSpan.FromSeconds(seconds)
					: (TimeSpan?)null;
			var link = Header(response, "Link");

			if (response.StatusCode == HttpStatusCode.NotModified && cached is not null)
			{
				return new RawResponse(cached.Body, date, pollInterval, true, cached.Link, cached.Scopes);
			}

			var text = await response.Content.ReadAsStringAsync(timeout.Token);
			ThrowIfFailed(response, text, url, bucket);

			var scopes = response.Headers.TryGetValues("X-OAuth-Scopes", out var values)
				? string.Join(',', values)
				: null;
			if (cacheKey is not null && response.Headers.ETag is { } etag)
			{
				lock (_cacheSync)
				{
					if (_cache.Count >= MaximumCachedResponses && !_cache.ContainsKey(cacheKey))
					{
						_cache.Clear();
					}

					_cache[cacheKey] = new CachedResponse(etag.ToString(), text, link, scopes);
				}
			}

			return new RawResponse(text, date, pollInterval, false, link, scopes);
		}
		catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
		{
			throw new GitHubException(GitHubFailureKind.Timeout,
				$"GitHub did not answer within {_timeout.TotalSeconds:0} s.",
				exception);
		}
		catch (HttpRequestException exception)
		{
			throw new GitHubException(GitHubFailureKind.Unreachable,
				$"Could not reach GitHub at {Endpoints.Api.Host}: {exception.Message}",
				exception);
		}
	}

	private void RecordLimits(HttpResponseMessage response, GitHubRateBucket requested)
	{
		var remaining = Header(response, "x-ratelimit-remaining");
		if (remaining is null)
		{
			return;
		}

		var bucket = GitHubRateLimits.ParseResource(Header(response, "x-ratelimit-resource")) ?? requested;
		_limits.Record(bucket,
			int.TryParse(remaining, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) ? count : null,
			GitHubRateLimits.ParseReset(Header(response, "x-ratelimit-reset")));
	}

	private void ThrowIfFailed(HttpResponseMessage response, string text, Uri url, GitHubRateBucket requested)
	{
		if (response.IsSuccessStatusCode)
		{
			return;
		}

		var code = (int)response.StatusCode;
		var path = url.AbsolutePath;
		var message = ErrorMessage(text);
		var bucket = GitHubRateLimits.ParseResource(Header(response, "x-ratelimit-resource")) ?? requested;

		if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
		{
			var delay = RetryAfter(response);
			var exhausted = Header(response, "x-ratelimit-remaining") == "0";
			var secondary = message?.Contains("secondary rate limit", StringComparison.OrdinalIgnoreCase) == true
				|| message?.Contains("abuse", StringComparison.OrdinalIgnoreCase) == true;
			if (delay is not null || exhausted || secondary || response.StatusCode == HttpStatusCode.TooManyRequests)
			{
				var wait = delay
					?? (exhausted && GitHubRateLimits.ParseReset(Header(response, "x-ratelimit-reset")) is { } reset
						? reset - _time.GetUtcNow()
						: GitHubRateLimits.SecondaryLimitDelay);
				if (wait <= TimeSpan.Zero)
				{
					wait = TimeSpan.FromSeconds(1);
				}

				_limits.Block(bucket, wait);
				throw new GitHubException(GitHubFailureKind.RateLimited,
					$"GitHub is rate limiting {bucket} requests; retrying after {wait.TotalSeconds:0} s.",
					detail: message,
					bucket: bucket,
					retryAfter: wait);
			}
		}

		var kind = response.StatusCode switch
		{
			HttpStatusCode.Unauthorized => GitHubFailureKind.Unauthorized,
			HttpStatusCode.Forbidden when IsDisabled(message) => GitHubFailureKind.FeatureDisabled,
			HttpStatusCode.Forbidden => GitHubFailureKind.MissingPermission,
			HttpStatusCode.NotFound when IsDisabled(message) => GitHubFailureKind.FeatureDisabled,
			HttpStatusCode.NotFound => GitHubFailureKind.NotFound,
			HttpStatusCode.Gone => GitHubFailureKind.FeatureDisabled,
			_ when code >= 500 => GitHubFailureKind.Unreachable,
			_ => GitHubFailureKind.Invalid
		};

		if (kind == GitHubFailureKind.Unauthorized)
		{
			Unauthorized?.Invoke(this, EventArgs.Empty);
		}

		throw new GitHubException(kind, $"GitHub answered {path} with HTTP {code}: {message}", detail: message);
	}

	private static bool IsDisabled(string? message)
	{
		return message is not null
			&& (message.Contains("disabled", StringComparison.OrdinalIgnoreCase)
				|| message.Contains("no analysis found", StringComparison.OrdinalIgnoreCase)
				|| message.Contains("not enabled", StringComparison.OrdinalIgnoreCase));
	}

	private TimeSpan? RetryAfter(HttpResponseMessage response)
	{
		if (response.Headers.RetryAfter is not { } header)
		{
			return null;
		}

		if (header.Delta is { } delta)
		{
			return delta > TimeSpan.Zero ? delta : null;
		}

		return header.Date is { } date && date > _time.GetUtcNow() ? date - _time.GetUtcNow() : null;
	}

	private static string? ErrorMessage(string text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}

		try
		{
			using var document = JsonDocument.Parse(text);
			return GitHubJson.String(document.RootElement, "message");
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static string? Header(HttpResponseMessage response, string name)
	{
		return response.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;
	}

	private static Uri? NextPage(string? link)
	{
		if (string.IsNullOrEmpty(link))
		{
			return null;
		}

		foreach (var part in link.Split(','))
		{
			var segments = part.Split(';');
			if (segments.Length < 2
				|| !segments.Skip(1).Any(segment => segment.Trim() == "rel=\"next\""))
			{
				continue;
			}

			var target = segments[0].Trim().TrimStart('<').TrimEnd('>');
			return Uri.TryCreate(target, UriKind.Absolute, out var uri) ? uri : null;
		}

		return null;
	}

	private static JsonDocument Parse(string text, string path)
	{
		try
		{
			return JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text);
		}
		catch (JsonException exception)
		{
			throw Invalid(path, exception);
		}
	}

	private static GitHubException Invalid(string path, Exception? innerException = null)
	{
		return new GitHubException(GitHubFailureKind.Invalid,
			$"The response to {path} does not match the GitHub API.",
			innerException);
	}

	private static string Escape(string value)
	{
		return Uri.EscapeDataString(value);
	}

	private static string Repo(string repository)
	{
		var slash = repository.IndexOf('/', StringComparison.Ordinal);
		if (slash <= 0 || slash == repository.Length - 1)
		{
			throw new GitHubException(GitHubFailureKind.Invalid, $"'{repository}' is not an owner/name repository.");
		}

		return "repos/" + Escape(repository[..slash]) + "/" + Escape(repository[(slash + 1)..]);
	}

	private static HttpClient CreateHttpClient()
	{
		return IntegrationHttp.CreateClient(Timeout.InfiniteTimeSpan,
			handler =>
			{
				handler.AllowAutoRedirect = false;
				handler.AutomaticDecompression = DecompressionMethods.All;
				handler.ConnectTimeout = RequestTimeout;
				handler.PooledConnectionLifetime = TimeSpan.FromMinutes(5);
			});
	}

	private sealed record CachedResponse(string ETag, string Body, string? Link, string? Scopes);

	private sealed record RawResponse(
		string Body,
		DateTimeOffset? Date,
		TimeSpan? PollInterval,
		bool NotModified,
		string? Link,
		string? Scopes);
}
