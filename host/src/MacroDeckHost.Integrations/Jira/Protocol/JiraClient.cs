using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeckHost.Integrations.Jira.State;

namespace MacroDeckHost.Integrations.Jira.Protocol;

internal sealed class JiraClient : IJiraClient
{
	public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);

	public static readonly TimeSpan DefaultRetryAfter = TimeSpan.FromSeconds(30);

	private const int PageSize = 50;

	private const int MaximumPages = 20;

	private static readonly Lazy<HttpClient> _shared = new(CreateClient);

	private static readonly string[] _issueFields = ["summary", "status", "assignee", "priority", "issuetype"];

	private readonly JiraConnectionSettings _settings;
	private readonly HttpClient _http;
	private readonly TimeSpan _timeout;
	private readonly TimeProvider _time;
	private readonly AuthenticationHeaderValue _authorization;
	private readonly Lock _sync = new();

	private DateTimeOffset _blockedUntil = DateTimeOffset.MinValue;

	public JiraClient(JiraConnectionSettings settings)
		: this(settings, _shared.Value, RequestTimeout, TimeProvider.System)
	{
	}

	internal JiraClient(JiraConnectionSettings settings, HttpClient http, TimeSpan timeout, TimeProvider time)
	{
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(http);

		_settings = settings;
		_http = http;
		_timeout = timeout;
		_time = time;
		var credentials = Encoding.UTF8.GetBytes($"{settings.Email}:{settings.ApiToken}");
		_authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(credentials));
	}

	public async Task<JiraMyself> GetMyselfAsync(CancellationToken cancellationToken)
	{
		using var document = await SendAsync(HttpMethod.Get, "rest/api/3/myself", null, cancellationToken);
		var root = document.RootElement;
		if (ReadString(root, "accountId") is not { Length: > 0 } accountId)
		{
			throw Incompatible("myself");
		}

		return new JiraMyself(accountId, ReadString(root, "displayName"));
	}

	public async Task<IReadOnlyList<JiraIssue>> SearchAsync(
		string jql,
		int maxResults,
		CancellationToken cancellationToken)
	{
		var issues = new List<JiraIssue>();
		string? pageToken = null;

		for (var page = 0; page < MaximumPages && issues.Count < maxResults; page++)
		{
			var body = new JsonObject
			{
				["jql"] = jql,
				["maxResults"] = Math.Min(maxResults - issues.Count, 100),
				["fields"] = new JsonArray([.. _issueFields.Select(field => JsonValue.Create(field))])
			};
			if (pageToken is not null)
			{
				body["nextPageToken"] = pageToken;
			}

			using var document = await SendAsync(HttpMethod.Post, "rest/api/3/search/jql", body, cancellationToken);
			var root = document.RootElement;
			if (!root.TryGetProperty("issues", out var list) || list.ValueKind != JsonValueKind.Array)
			{
				throw Incompatible("search/jql");
			}

			issues.AddRange(list.EnumerateArray().Select(ParseIssue).OfType<JiraIssue>());

			pageToken = ReadString(root, "nextPageToken");
			if (pageToken is null || ReadBool(root, "isLast") == true)
			{
				break;
			}
		}

		return issues.Count > maxResults ? issues.GetRange(0, maxResults) : issues;
	}

	public async Task<long> CountAsync(string jql, CancellationToken cancellationToken)
	{
		using var document = await SendAsync(HttpMethod.Post,
			"rest/api/3/search/approximate-count",
			new JsonObject { ["jql"] = jql },
			cancellationToken);

		return ReadLong(document.RootElement, "count") ?? throw Incompatible("search/approximate-count");
	}

	public async Task<JiraIssue> GetIssueAsync(string key, CancellationToken cancellationToken)
	{
		using var document = await SendAsync(HttpMethod.Get,
			$"rest/api/3/issue/{Uri.EscapeDataString(key)}?fields={string.Join(',', _issueFields)}",
			null,
			cancellationToken);

		return ParseIssue(document.RootElement) ?? throw Incompatible("issue");
	}

	public async Task<IReadOnlyList<JiraTransition>> GetTransitionsAsync(
		string key,
		CancellationToken cancellationToken)
	{
		using var document = await SendAsync(HttpMethod.Get,
			$"rest/api/3/issue/{Uri.EscapeDataString(key)}/transitions",
			null,
			cancellationToken);

		if (!document.RootElement.TryGetProperty("transitions", out var list) || list.ValueKind != JsonValueKind.Array)
		{
			throw Incompatible("transitions");
		}

		return
		[
			.. list.EnumerateArray()
				.Where(item => ReadString(item, "id") is not null && ReadString(item, "name") is not null)
				.Select(item => new JiraTransition(ReadString(item, "id")!,
					ReadString(item, "name")!,
					item.TryGetProperty("to", out var to) ? ReadString(to, "name") : null))
		];
	}

	public async Task TransitionAsync(string key, string transitionId, CancellationToken cancellationToken)
	{
		using var document = await SendAsync(HttpMethod.Post,
			$"rest/api/3/issue/{Uri.EscapeDataString(key)}/transitions",
			new JsonObject { ["transition"] = new JsonObject { ["id"] = transitionId } },
			cancellationToken);
	}

	public async Task AssignAsync(string key, string accountId, CancellationToken cancellationToken)
	{
		using var document = await SendAsync(HttpMethod.Put,
			$"rest/api/3/issue/{Uri.EscapeDataString(key)}/assignee",
			new JsonObject { ["accountId"] = accountId },
			cancellationToken);
	}

	public async Task<string> CreateIssueAsync(JiraNewIssue issue, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(issue);

		using var document = await SendAsync(HttpMethod.Post,
			"rest/api/3/issue",
			CreateBody(issue),
			cancellationToken);

		return ReadString(document.RootElement, "key") ?? throw Incompatible("issue");
	}

	public async Task<IReadOnlyList<JiraProject>> GetProjectsAsync(CancellationToken cancellationToken)
	{
		var projects = await PagedAsync("rest/api/3/project/search", "values", cancellationToken);
		return
		[
			.. projects.Where(item => ReadString(item, "key") is not null)
				.Select(item => new JiraProject(ReadString(item, "id") ?? string.Empty,
					ReadString(item, "key")!,
					ReadString(item, "name") ?? ReadString(item, "key")!))
		];
	}

	public async Task<IReadOnlyList<JiraNamedItem>> GetIssueTypesAsync(
		string project,
		CancellationToken cancellationToken)
	{
		var types = await PagedAsync($"rest/api/3/issue/createmeta/{Uri.EscapeDataString(project)}/issuetypes",
			"issueTypes",
			cancellationToken);
		return [.. types.Select(Named).OfType<JiraNamedItem>()];
	}

	public async Task<IReadOnlyList<JiraNamedItem>> GetPrioritiesAsync(CancellationToken cancellationToken)
	{
		var priorities = await PagedAsync("rest/api/3/priority/search", "values", cancellationToken);
		return [.. priorities.Select(Named).OfType<JiraNamedItem>()];
	}

	public async Task<IReadOnlyList<JiraBoard>> GetBoardsAsync(string? type, CancellationToken cancellationToken)
	{
		var path = type is null
			? "rest/agile/1.0/board"
			: $"rest/agile/1.0/board?type={Uri.EscapeDataString(type)}";
		var boards = await PagedAsync(path, "values", cancellationToken);
		return
		[
			.. boards.Where(item => ReadLong(item, "id") is not null)
				.Select(item => new JiraBoard(ReadLong(item, "id")!.Value,
					ReadString(item, "name") ?? string.Empty,
					ReadString(item, "type")))
		];
	}

	public async Task<IReadOnlyList<JiraSprint>> GetActiveSprintsAsync(
		long boardId,
		CancellationToken cancellationToken)
	{
		var sprints = await PagedAsync(
			$"rest/agile/1.0/board/{boardId.ToString(CultureInfo.InvariantCulture)}/sprint?state=active",
			"values",
			cancellationToken);
		return
		[
			.. sprints.Where(item => ReadLong(item, "id") is not null)
				.Select(item => new JiraSprint(ReadLong(item, "id")!.Value,
					ReadString(item, "name") ?? string.Empty,
					DateTimeOffset.TryParse(ReadString(item, "endDate"),
						CultureInfo.InvariantCulture,
						DateTimeStyles.AssumeUniversal,
						out var end)
						? end
						: null))
		];
	}

	internal static JsonObject CreateBody(JiraNewIssue issue)
	{
		var fields = new JsonObject
		{
			["project"] = issue.Project.All(char.IsAsciiDigit)
				? new JsonObject { ["id"] = issue.Project }
				: new JsonObject { ["key"] = issue.Project },
			["issuetype"] = new JsonObject { ["id"] = issue.IssueTypeId },
			["summary"] = issue.Summary
		};

		if (!string.IsNullOrWhiteSpace(issue.Description))
		{
			fields["description"] = JiraAdf.FromText(issue.Description);
		}

		if (!string.IsNullOrEmpty(issue.PriorityId))
		{
			fields["priority"] = new JsonObject { ["id"] = issue.PriorityId };
		}

		if (issue.Labels.Count > 0)
		{
			fields["labels"] = new JsonArray([.. issue.Labels.Select(label => JsonValue.Create(label))]);
		}

		if (!string.IsNullOrEmpty(issue.AssigneeAccountId))
		{
			fields["assignee"] = new JsonObject { ["accountId"] = issue.AssigneeAccountId };
		}

		if (issue.AdditionalFields is { } additional)
		{
			foreach (var (name, value) in additional)
			{
				fields[name] = value?.DeepClone();
			}
		}

		return new JsonObject { ["fields"] = fields };
	}

	private async Task<List<JsonElement>> PagedAsync(string path, string property, CancellationToken cancellationToken)
	{
		var items = new List<JsonElement>();
		var separator = path.Contains('?', StringComparison.Ordinal) ? '&' : '?';

		for (var page = 0; page < MaximumPages; page++)
		{
			var startAt = page * PageSize;
			var query = string.Create(CultureInfo.InvariantCulture,
				$"{path}{separator}startAt={startAt}&maxResults={PageSize}");
			using var document = await SendAsync(HttpMethod.Get, query, null, cancellationToken);
			var root = document.RootElement;
			if (!root.TryGetProperty(property, out var list) && !root.TryGetProperty("values", out list)
				|| list.ValueKind != JsonValueKind.Array)
			{
				throw Incompatible(path);
			}

			var count = 0;
			foreach (var item in list.EnumerateArray())
			{
				items.Add(item.Clone());
				count++;
			}

			var last = ReadBool(root, "isLast")
				?? (ReadLong(root, "total") is { } total
					? startAt + count >= total
					: count < PageSize);
			if (last || count == 0)
			{
				break;
			}
		}

		return items;
	}

	private async Task<JsonDocument> SendAsync(
		HttpMethod method,
		string path,
		JsonNode? body,
		CancellationToken cancellationToken)
	{
		ThrowIfBlocked();

		using var request = new HttpRequestMessage(method, new Uri(_settings.Site, path));
		request.Headers.Authorization = _authorization;
		request.Headers.Accept.ParseAdd("application/json");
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
			await EnsureSuccessAsync(response, path, timeout.Token);

			var text = await response.Content.ReadAsStringAsync(timeout.Token);
			if (string.IsNullOrWhiteSpace(text))
			{
				return JsonDocument.Parse("{}");
			}

			try
			{
				return JsonDocument.Parse(text);
			}
			catch (JsonException exception)
			{
				throw Incompatible(path, exception);
			}
		}
		catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
		{
			throw new JiraException(JiraFailure.Timeout,
				$"Jira at {_settings.Site} did not answer within {_timeout.TotalSeconds:0} s.",
				exception);
		}
		catch (HttpRequestException exception)
		{
			throw new JiraException(JiraFailure.Unreachable,
				$"Could not reach Jira at {_settings.Site}: {exception.Message}",
				exception);
		}
	}

	private void ThrowIfBlocked()
	{
		var now = _time.GetUtcNow();
		DateTimeOffset until;
		lock (_sync)
		{
			until = _blockedUntil;
		}

		if (now < until)
		{
			throw new JiraException(JiraFailure.RateLimited,
				$"Jira asked to wait until {until:O} before the next request.",
				retryAfter: until - now);
		}
	}

	private async Task EnsureSuccessAsync(HttpResponseMessage response, string path, CancellationToken token)
	{
		if (response.IsSuccessStatusCode)
		{
			return;
		}

		var code = (int)response.StatusCode;
		switch (response.StatusCode)
		{
			case HttpStatusCode.Unauthorized:
				throw new JiraException(JiraFailure.Unauthorized, $"Jira rejected the credentials (HTTP {code}).");
			case HttpStatusCode.Forbidden:
				throw new JiraException(JiraFailure.Forbidden, $"Jira refused {path} for this account (HTTP 403).");
			case HttpStatusCode.NotFound:
				throw new JiraException(JiraFailure.NotFound,
					$"Jira found nothing at {path} (HTTP 404).",
					detail: await ReadDetailAsync(response, token));
			case HttpStatusCode.TooManyRequests:
				var retryAfter = RetryAfter(response) ?? DefaultRetryAfter;
				lock (_sync)
				{
					_blockedUntil = _time.GetUtcNow() + retryAfter;
				}

				throw new JiraException(JiraFailure.RateLimited,
					$"Jira is rate limiting requests; retrying after {retryAfter.TotalSeconds:0} s.",
					retryAfter: retryAfter);
		}

		if (code is >= 300 and < 400)
		{
			throw new JiraException(JiraFailure.Incompatible,
				$"Jira redirected {path} (HTTP {code}) to {response.Headers.Location}.");
		}

		if (code is >= 400 and < 500)
		{
			var detail = await ReadDetailAsync(response, token);
			throw new JiraException(JiraFailure.Rejected,
				$"Jira refused {path} with HTTP {code}: {detail}",
				detail: detail);
		}

		throw new JiraException(JiraFailure.Unreachable, $"Jira answered {path} with HTTP {code}.");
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

	private static async Task<string?> ReadDetailAsync(HttpResponseMessage response, CancellationToken token)
	{
		try
		{
			var text = await response.Content.ReadAsStringAsync(token);
			using var document = JsonDocument.Parse(text);
			var root = document.RootElement;
			var messages = new List<string>();
			if (root.TryGetProperty("errorMessages", out var list) && list.ValueKind == JsonValueKind.Array)
			{
				messages.AddRange(list.EnumerateArray()
					.Where(item => item.ValueKind == JsonValueKind.String)
					.Select(item => item.GetString()!));
			}

			if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
			{
				messages.AddRange(errors.EnumerateObject()
					.Where(item => item.Value.ValueKind == JsonValueKind.String)
					.Select(item => $"{item.Name}: {item.Value.GetString()}"));
			}

			return messages.Count > 0 ? string.Join(" ", messages) : null;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static JiraIssue? ParseIssue(JsonElement item)
	{
		if (item.ValueKind != JsonValueKind.Object
			|| ReadString(item, "key") is not { Length: > 0 } key
			|| !item.TryGetProperty("fields", out var fields)
			|| fields.ValueKind != JsonValueKind.Object)
		{
			return null;
		}

		var status = fields.TryGetProperty("status", out var statusElement) ? statusElement : default;
		var category = status.ValueKind == JsonValueKind.Object
			&& status.TryGetProperty("statusCategory", out var categoryElement)
				? ReadString(categoryElement, "key")
				: null;

		return new JiraIssue(key,
			ReadString(fields, "summary") ?? string.Empty,
			ReadString(status, "name") ?? string.Empty,
			category ?? string.Empty,
			Nested(fields, "assignee", "displayName"),
			Nested(fields, "priority", "name"),
			Nested(fields, "issuetype", "name"));
	}

	private static JiraNamedItem? Named(JsonElement item)
	{
		return ReadString(item, "id") is { } id && ReadString(item, "name") is { } name
			? new JiraNamedItem(id, name)
			: null;
	}

	private static string? Nested(JsonElement element, string property, string name)
	{
		return element.TryGetProperty(property, out var child) ? ReadString(child, name) : null;
	}

	private static string? ReadString(JsonElement element, string name)
	{
		if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
		{
			return null;
		}

		return value.ValueKind switch
		{
			JsonValueKind.String => value.GetString(),
			JsonValueKind.Number => value.GetRawText(),
			_ => null
		};
	}

	private static long? ReadLong(JsonElement element, string name)
	{
		if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
		{
			return null;
		}

		return value.ValueKind switch
		{
			JsonValueKind.Number when value.TryGetInt64(out var number) => number,
			JsonValueKind.String when long.TryParse(value.GetString(),
				NumberStyles.Integer,
				CultureInfo.InvariantCulture,
				out var number) => number,
			_ => null
		};
	}

	private static bool? ReadBool(JsonElement element, string name)
	{
		return element.ValueKind == JsonValueKind.Object
			&& element.TryGetProperty(name, out var value)
			&& value.ValueKind is JsonValueKind.True or JsonValueKind.False
				? value.GetBoolean()
				: null;
	}

	private static JiraException Incompatible(string path, Exception? innerException = null)
	{
		return new JiraException(JiraFailure.Incompatible,
			$"The response to {path} does not match the Jira Cloud API.",
			innerException);
	}

	private static HttpClient CreateClient()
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
}
