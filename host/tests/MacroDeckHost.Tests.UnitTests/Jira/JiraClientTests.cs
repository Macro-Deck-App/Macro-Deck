using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using MacroDeckHost.Integrations.Jira.Protocol;
using MacroDeckHost.Integrations.Jira.State;
using MacroDeckHost.Tests.UnitTests.Delegation;

namespace MacroDeckHost.Tests.UnitTests.Jira;

[TestFixture]
internal sealed class JiraClientTests
{
	private const string MyselfJson = """{"accountId":"abc-123","displayName":"Alex Morgan"}""";

	[Test]
	public async Task The_email_and_api_token_are_sent_as_basic_auth()
	{
		var handler = new RoutingHandler { ["GET /rest/api/3/myself"] = (HttpStatusCode.OK, MyselfJson) };

		var myself = await Client(handler).GetMyselfAsync(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(myself, Is.EqualTo(new JiraMyself("abc-123", "Alex Morgan")));
			Assert.That(handler.Requests.Single().Authorization,
				Is.EqualTo("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("me@example.com:token"))));
		});
	}

	[TestCase(HttpStatusCode.Unauthorized, JiraFailure.Unauthorized)]
	[TestCase(HttpStatusCode.Forbidden, JiraFailure.Forbidden)]
	[TestCase(HttpStatusCode.NotFound, JiraFailure.NotFound)]
	[TestCase(HttpStatusCode.BadRequest, JiraFailure.Rejected)]
	[TestCase(HttpStatusCode.Found, JiraFailure.Incompatible)]
	[TestCase(HttpStatusCode.ServiceUnavailable, JiraFailure.Unreachable)]
	public async Task Http_failures_are_classified(HttpStatusCode status, JiraFailure expected)
	{
		var handler = new RoutingHandler { ["GET /rest/api/3/myself"] = (status, "{}") };

		var exception = await Assert.ThrowsAsync<JiraException>(() => Client(handler).GetMyselfAsync(CancellationToken.None));

		Assert.That(exception!.Failure, Is.EqualTo(expected));
	}

	[Test]
	public async Task A_rejected_query_carries_the_reason_jira_gave()
	{
		var handler = new RoutingHandler
		{
			["POST /rest/api/3/search/approximate-count"] = (HttpStatusCode.BadRequest,
				"""{"errorMessages":["Field 'colour' does not exist."],"errors":{}}""")
		};

		var exception = await Assert.ThrowsAsync<JiraException>(()
			=> Client(handler).CountAsync("colour = red", CancellationToken.None));

		Assert.Multiple(() =>
		{
			Assert.That(exception!.Failure, Is.EqualTo(JiraFailure.Rejected));
			Assert.That(exception.Detail, Does.Contain("Field 'colour' does not exist."));
		});
	}

	[Test]
	public async Task A_rate_limit_holds_back_further_requests_until_retry_after_has_passed()
	{
		var time = new FakeTimeProvider();
		var handler = new RoutingHandler { ["GET /rest/api/3/myself"] = (HttpStatusCode.TooManyRequests, "{}") };
		handler.RetryAfter = TimeSpan.FromSeconds(20);
		var client = Client(handler, time);

		var first = await Assert.ThrowsAsync<JiraException>(() => client.GetMyselfAsync(CancellationToken.None));
		handler["GET /rest/api/3/myself"] = (HttpStatusCode.OK, MyselfJson);
		var second = await Assert.ThrowsAsync<JiraException>(() => client.GetMyselfAsync(CancellationToken.None));
		var requestsWhileBlocked = handler.Requests.Count;
		time.Advance(TimeSpan.FromSeconds(21));
		var myself = await client.GetMyselfAsync(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(first!.Failure, Is.EqualTo(JiraFailure.RateLimited));
			Assert.That(first.RetryAfter, Is.EqualTo(TimeSpan.FromSeconds(20)));
			Assert.That(second!.Failure, Is.EqualTo(JiraFailure.RateLimited));
			Assert.That(requestsWhileBlocked, Is.EqualTo(1), "nothing is sent while Jira asked to wait");
			Assert.That(myself.AccountId, Is.EqualTo("abc-123"));
		});
	}

	[Test]
	public async Task A_site_that_never_answers_times_out()
	{
		var client = new JiraClient(Settings(),
			new HttpClient(new RoutingHandler { NeverAnswers = true }),
			TimeSpan.FromMilliseconds(50),
			TimeProvider.System);

		var exception = await Assert.ThrowsAsync<JiraException>(() => client.GetMyselfAsync(CancellationToken.None));

		Assert.That(exception!.Failure, Is.EqualTo(JiraFailure.Timeout));
	}

	[Test]
	public async Task Search_follows_the_next_page_token_and_reads_the_status_category()
	{
		var handler = new RoutingHandler();
		handler.Pages["POST /rest/api/3/search/jql"] = new Queue<string>([
			"""
			{"issues":[{"key":"PROJ-1","fields":{"summary":"First",
				"status":{"name":"In Progress","statusCategory":{"key":"indeterminate"}},
				"assignee":{"displayName":"Alex"}}}],"nextPageToken":"next"}
			""",
			"""
			{"issues":[{"key":"PROJ-2","fields":{"summary":"Second",
				"status":{"name":"To Do","statusCategory":{"key":"new"}},"assignee":null}}],"isLast":true}
			"""
		]);

		var issues = await Client(handler).SearchAsync("project = PROJ", 10, CancellationToken.None);
		var second = JsonNode.Parse(handler.Requests[1].Body!)!;

		Assert.Multiple(() =>
		{
			Assert.That(issues.Select(issue => issue.Key), Is.EqualTo(new[] { "PROJ-1", "PROJ-2" }));
			Assert.That(issues[0].StatusCategory, Is.EqualTo(JiraStatusCategories.InProgress));
			Assert.That(issues[0].Assignee, Is.EqualTo("Alex"));
			Assert.That(issues[1].Assignee, Is.Null);
			Assert.That((string?)second["jql"], Is.EqualTo("project = PROJ"));
			Assert.That((string?)second["nextPageToken"], Is.EqualTo("next"));
		});
	}

	[Test]
	public async Task Counting_uses_the_approximate_count_endpoint()
	{
		var handler = new RoutingHandler
		{
			["POST /rest/api/3/search/approximate-count"] = (HttpStatusCode.OK, """{"count":42}""")
		};

		var count = await Client(handler).CountAsync("assignee = currentUser()", CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(count, Is.EqualTo(42));
			Assert.That((string?)JsonNode.Parse(handler.Requests.Single().Body!)!["jql"],
				Is.EqualTo("assignee = currentUser()"));
		});
	}

	[Test]
	public async Task Active_sprints_are_read_with_their_end_date()
	{
		var handler = new RoutingHandler
		{
			["GET /rest/agile/1.0/board/7/sprint"] = (HttpStatusCode.OK,
				"""
				{"isLast":true,"values":[
					{"id":12,"name":"Sprint 24","state":"active","endDate":"2026-12-10T12:00:00.000Z"}]}
				""")
		};

		var sprints = await Client(handler).GetActiveSprintsAsync(7, CancellationToken.None);

		Assert.That(sprints,
			Is.EqualTo(new[]
			{
				new JiraSprint(12, "Sprint 24", new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero))
			}));
	}

	[Test]
	public async Task A_new_issue_is_sent_with_an_adf_description_and_extra_fields_override_the_form()
	{
		var handler = new RoutingHandler
		{
			["POST /rest/api/3/issue"] = (HttpStatusCode.Created, """{"id":"10010","key":"PROJ-200"}""")
		};

		var key = await Client(handler)
			.CreateIssueAsync(new JiraNewIssue("PROJ",
					"10001",
					"Broken build",
					"First line\nsecond line\n\nNext paragraph",
					"3",
					["ci", "urgent"],
					"abc-123",
					new JsonObject { ["customfield_10020"] = 5, ["summary"] = "Overridden" }),
				CancellationToken.None);
		var fields = JsonNode.Parse(handler.Requests.Single().Body!)!["fields"]!;
		var description = fields["description"]!;

		Assert.Multiple(() =>
		{
			Assert.That(key, Is.EqualTo("PROJ-200"));
			Assert.That((string?)fields["project"]!["key"], Is.EqualTo("PROJ"));
			Assert.That((string?)fields["issuetype"]!["id"], Is.EqualTo("10001"));
			Assert.That((string?)fields["summary"], Is.EqualTo("Overridden"));
			Assert.That((string?)fields["priority"]!["id"], Is.EqualTo("3"));
			Assert.That((string?)fields["assignee"]!["accountId"], Is.EqualTo("abc-123"));
			Assert.That(fields["labels"]!.AsArray().Select(label => (string?)label),
				Is.EqualTo(new[] { "ci", "urgent" }));
			Assert.That((int?)fields["customfield_10020"], Is.EqualTo(5));
			Assert.That((string?)description["type"], Is.EqualTo("doc"));
			Assert.That((int?)description["version"], Is.EqualTo(1));
			Assert.That(description["content"]!.AsArray(), Has.Count.EqualTo(2));
			Assert.That(description.ToJsonString(), Does.Contain("hardBreak"));
		});
	}

	private static JiraConnectionSettings Settings()
	{
		return new JiraConnectionSettings(new Uri("https://your-team.atlassian.net/"), "me@example.com", "token");
	}

	private static JiraClient Client(HttpMessageHandler handler, TimeProvider? time = null)
	{
		return new JiraClient(Settings(),
			new HttpClient(handler),
			TimeSpan.FromSeconds(5),
			time ?? TimeProvider.System);
	}

	private sealed class RoutingHandler : HttpMessageHandler,
		IEnumerable<KeyValuePair<string, (HttpStatusCode, string)>>
	{
		private readonly Dictionary<string, (HttpStatusCode Status, string Body)> _routes = new(StringComparer.Ordinal);

		public bool NeverAnswers { get; init; }

		public TimeSpan? RetryAfter { get; set; }

		public Dictionary<string, Queue<string>> Pages { get; } = new(StringComparer.Ordinal);

		public List<(string Path, string? Authorization, string? Body)> Requests { get; } = [];

		public (HttpStatusCode, string) this[string route]
		{
			get => _routes[route];
			set => _routes[route] = value;
		}

		public IEnumerator<KeyValuePair<string, (HttpStatusCode, string)>> GetEnumerator()
		{
			return _routes.Select(pair => new KeyValuePair<string, (HttpStatusCode, string)>(pair.Key, pair.Value))
				.GetEnumerator();
		}

		global::System.Collections.IEnumerator global::System.Collections.IEnumerable.GetEnumerator()
		{
			return GetEnumerator();
		}

		protected override async Task<HttpResponseMessage> SendAsync(
			HttpRequestMessage request,
			CancellationToken cancellationToken)
		{
			if (NeverAnswers)
			{
				await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
			}

			var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
			Requests.Add((request.RequestUri!.AbsolutePath, request.Headers.Authorization?.ToString(), body));

			var route = $"{request.Method} {request.RequestUri.AbsolutePath}";
			var (status, text) = Pages.TryGetValue(route, out var pages) && pages.Count > 0
				? (HttpStatusCode.OK, pages.Dequeue())
				: _routes.TryGetValue(route, out var found)
					? found
					: (HttpStatusCode.NotFound, "{}");
			var response = new HttpResponseMessage(status) { Content = new StringContent(text) };
			if (status == HttpStatusCode.TooManyRequests && RetryAfter is { } delay)
			{
				response.Headers.RetryAfter = new global::System.Net.Http.Headers.RetryConditionHeaderValue(delay);
			}

			return response;
		}
	}
}
