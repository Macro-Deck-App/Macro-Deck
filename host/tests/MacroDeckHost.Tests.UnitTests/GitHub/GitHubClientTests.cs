using System.Net;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Tests.UnitTests.Delegation;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubClientTests
{
	private const string ContributionsJson = """
											 {"data":{"user":{"contributionsCollection":{"contributionCalendar":{"totalContributions":3,
											 "weeks":[{"contributionDays":[{"date":"2026-12-01","contributionCount":3,
											 "contributionLevel":"FIRST_QUARTILE","color":"#9be9a8"}]}]}}},
											 "rateLimit":{"cost":1,"remaining":4999,"resetAt":"2026-12-05T13:00:00Z"}}}
											 """;

	[Test]
	public async Task Notifications_follow_the_next_page_when_github_serves_fewer_per_page_than_asked()
	{
		var handler = new GitHubHttpHandler();
		handler.Respond = request =>
		{
			var second = request.Query.Contains("page=2", StringComparison.Ordinal);
			var items = Enumerable.Range(second ? 50 : 0, 50).Select(Notification);
			return second
				? GitHubHttpHandler.Json(HttpStatusCode.OK, "[" + string.Join(',', items) + "]")
				: GitHubHttpHandler.Json(HttpStatusCode.OK,
					"[" + string.Join(',', items) + "]",
					("Link", "<https://api.github.com/notifications?per_page=100&page=2>; rel=\"next\""));
		};
		var client = GitHubTestClients.Client(handler);

		var notifications = await client.GetNotificationsAsync(false, null, 100, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(notifications.Data.Items, Has.Count.EqualTo(100));
			Assert.That(handler.Requests, Has.Count.EqualTo(2));
		});
	}

	[Test]
	public async Task Project_items_follow_the_cursor_until_github_reports_no_further_page()
	{
		var handler = new GitHubHttpHandler();
		handler.Respond = request =>
		{
			var second = request.Body!.Contains("\"after\":\"c1\"", StringComparison.Ordinal);
			var info = second
				? "{\"hasNextPage\":false,\"endCursor\":null}"
				: "{\"hasNextPage\":true,\"endCursor\":\"c1\"}";
			var node = second ? "\"I_2\"" : "\"I_1\"";
			return GitHubHttpHandler.Json(HttpStatusCode.OK,
				"{\"data\":{\"repositoryOwner\":{\"projectV2\":{\"title\":\"Roadmap\",\"url\":null,"
				+ "\"items\":{\"totalCount\":2,\"pageInfo\":"
				+ info
				+ ",\"nodes\":[{\"id\":"
				+ node
				+ ",\"type\":\"ISSUE\",\"content\":{\"title\":\"t\"}}]}}}}}");
		};
		var client = GitHubTestClients.Client(handler);

		var project = await client.GetProjectItemsAsync("octo-org", 1, 500, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(project.Data.Items.Select(item => item.Id), Is.EqualTo(new[] { "I_1", "I_2" }));
			Assert.That(project.Data.TotalCount, Is.EqualTo(2));
			Assert.That(handler.Requests, Has.Count.EqualTo(2));
		});
	}

	[Test]
	public async Task Deployments_ask_for_the_status_of_only_the_newest_deployment_per_environment()
	{
		var handler = new GitHubHttpHandler();
		handler.Respond = request => request.Path.EndsWith("/statuses", StringComparison.Ordinal)
			? GitHubHttpHandler.Json(HttpStatusCode.OK, "[{\"state\":\"success\"}]")
			: GitHubHttpHandler.Json(HttpStatusCode.OK,
				"[{\"id\":3,\"environment\":\"preview\"},{\"id\":2,\"environment\":\"preview\"},"
				+ "{\"id\":1,\"environment\":\"production\"}]");
		var client = GitHubTestClients.Client(handler);

		var deployments = await client.GetDeploymentsAsync("octo/app", null, 100, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(deployments.Data.Select(deployment => deployment.Id), Is.EqualTo(new long[] { 3, 1 }));
			Assert.That(handler.Requests.Select(request => request.Path),
				Is.EqualTo(new[]
				{
					"/repos/octo/app/deployments",
					"/repos/octo/app/deployments/3/statuses",
					"/repos/octo/app/deployments/1/statuses"
				}));
		});
	}

	[Test]
	public async Task A_repeated_read_revalidates_with_the_etag_and_serves_the_cached_body_on_304()
	{
		var handler = new GitHubHttpHandler();
		handler.Respond = request => request.IfNoneMatch == "\"v1\""
			? GitHubHttpHandler.Json(HttpStatusCode.NotModified, string.Empty)
			: GitHubHttpHandler.Json(HttpStatusCode.OK, GitHubTestClients.ViewerJson, ("ETag", "\"v1\""));
		var client = GitHubTestClients.Client(handler, token: "secret-token");

		var first = await client.GetViewerAsync(CancellationToken.None);
		var second = await client.GetViewerAsync(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(second.Data, Is.EqualTo(first.Data));
			Assert.That(first.NotModified, Is.False);
			Assert.That(second.NotModified, Is.True);
			Assert.That(handler.Requests.Select(request => request.IfNoneMatch), Is.EqualTo(new[] { null, "\"v1\"" }));
			Assert.That(handler.Requests[0].Authorization, Is.EqualTo("Bearer secret-token"));
			Assert.That(handler.Requests[0].ApiVersion, Is.EqualTo(GitHubClient.ApiVersion));
		});
	}

	[Test]
	public async Task A_rate_limited_rest_bucket_holds_rest_calls_until_retry_after_but_not_graphql()
	{
		var time = new FakeTimeProvider();
		var limited = true;
		var handler = new GitHubHttpHandler();
		handler.Respond = request => request.Path switch
		{
			"/graphql" => GitHubHttpHandler.Json(HttpStatusCode.OK, ContributionsJson),
			_ when limited => GitHubHttpHandler.Json(HttpStatusCode.TooManyRequests,
				"""{"message":"slow down"}""",
				("Retry-After", "30")),
			_ => GitHubHttpHandler.Json(HttpStatusCode.OK, GitHubTestClients.ViewerJson)
		};
		var client = GitHubTestClients.Client(handler, time);

		var first = await Assert.ThrowsAsync<GitHubException>(() => client.GetViewerAsync(CancellationToken.None));
		limited = false;
		var held = await Assert.ThrowsAsync<GitHubException>(() => client.GetViewerAsync(CancellationToken.None));
		var restCallsWhileHeld = handler.To("/user").Count;
		var contributions = await client.GetContributionsAsync("octocat",
			time.GetUtcNow().AddDays(-7),
			time.GetUtcNow(),
			CancellationToken.None);
		time.Advance(TimeSpan.FromSeconds(31));
		var viewer = await client.GetViewerAsync(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(first!.Kind, Is.EqualTo(GitHubFailureKind.RateLimited));
			Assert.That(first.Bucket, Is.EqualTo(GitHubRateBucket.Core));
			Assert.That(held!.Kind, Is.EqualTo(GitHubFailureKind.RateLimited));
			Assert.That(restCallsWhileHeld, Is.EqualTo(1));
			Assert.That(contributions.Data.Total, Is.EqualTo(3));
			Assert.That(viewer.Data.Login, Is.EqualTo("octocat"));
		});
	}

	[Test]
	public async Task A_secondary_rate_limit_without_retry_after_holds_the_bucket_for_a_minute()
	{
		var time = new FakeTimeProvider();
		var handler = new GitHubHttpHandler
		{
			Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.Forbidden,
				"""{"message":"You have exceeded a secondary rate limit. Please wait a few minutes."}""")
		};
		var client = GitHubTestClients.Client(handler, time);

		var first = await Assert.ThrowsAsync<GitHubException>(() => client.GetViewerAsync(CancellationToken.None));
		time.Advance(TimeSpan.FromSeconds(59));
		var stillHeld = await Assert.ThrowsAsync<GitHubException>(() => client.GetViewerAsync(CancellationToken.None));
		var callsWhileHeld = handler.Requests.Count;
		time.Advance(TimeSpan.FromSeconds(2));
		await Assert.ThrowsAsync<GitHubException>(() => client.GetViewerAsync(CancellationToken.None));

		Assert.Multiple(() =>
		{
			Assert.That(first!.Kind, Is.EqualTo(GitHubFailureKind.RateLimited));
			Assert.That(stillHeld!.Kind, Is.EqualTo(GitHubFailureKind.RateLimited));
			Assert.That(callsWhileHeld, Is.EqualTo(1));
			Assert.That(handler.Requests, Has.Count.EqualTo(2));
		});
	}

	[TestCase(HttpStatusCode.Unauthorized, """{"message":"Bad credentials"}""", GitHubFailureKind.Unauthorized)]
	[TestCase(HttpStatusCode.Forbidden,
		"""{"message":"Resource not accessible by integration"}""",
		GitHubFailureKind.MissingPermission)]
	[TestCase(HttpStatusCode.NotFound, """{"message":"Not Found"}""", GitHubFailureKind.NotFound)]
	[TestCase(HttpStatusCode.BadGateway, "{}", GitHubFailureKind.Unreachable)]
	public async Task Http_failures_are_classified(HttpStatusCode status, string body, GitHubFailureKind expected)
	{
		var handler = new GitHubHttpHandler { Respond = _ => GitHubHttpHandler.Json(status, body) };

		var exception = await Assert.ThrowsAsync<GitHubException>(()
			=> GitHubTestClients.Client(handler).GetViewerAsync(CancellationToken.None));

		Assert.That(exception!.Kind, Is.EqualTo(expected));
	}

	[Test]
	public async Task An_enterprise_server_is_reached_under_api_v3_and_api_graphql()
	{
		GitHubEndpoints.TryParseEnterprise("https://ghe.example.com", out var origin);
		var handler = new GitHubHttpHandler
		{
			Respond = request => GitHubHttpHandler.Json(HttpStatusCode.OK,
				request.Path.EndsWith("graphql", StringComparison.Ordinal)
					? ContributionsJson
					: GitHubTestClients.ViewerJson)
		};
		var client = GitHubTestClients.Client(handler, endpoints: GitHubEndpoints.ForEnterprise(origin!));

		await client.GetViewerAsync(CancellationToken.None);
		await client.GetContributionsAsync("octocat",
			DateTimeOffset.UtcNow.AddDays(-7),
			DateTimeOffset.UtcNow,
			CancellationToken.None);

		Assert.That(handler.Requests.Select(request => request.Path),
			Is.EqualTo(new[] { "/api/v3/user", "/api/graphql" }));
	}

	[Test]
	public async Task A_token_without_a_scopes_header_reports_its_scopes_as_unknown()
	{
		var handler = new GitHubHttpHandler
		{
			Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.OK, GitHubTestClients.ViewerJson)
		};

		var viewer = await GitHubTestClients.Client(handler, token: "github_pat_fine")
			.GetViewerAsync(CancellationToken.None);

		Assert.That(viewer.Data.Scopes.Known, Is.False);
	}

	[Test]
	public async Task A_classic_token_reports_the_scopes_github_granted()
	{
		var handler = new GitHubHttpHandler
		{
			Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.OK,
				GitHubTestClients.ViewerJson,
				("X-OAuth-Scopes", "repo, read:org"))
		};

		var viewer = await GitHubTestClients.Client(handler).GetViewerAsync(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(viewer.Data.Scopes.Known, Is.True);
			Assert.That(viewer.Data.Scopes.Covers("public_repo"), Is.True);
			Assert.That(viewer.Data.Scopes.Covers("notifications"), Is.False);
		});
	}

	private static string Notification(int id)
	{
		return $$$"""
				  {"id":"{{{id}}}","unread":true,"reason":"mention","updated_at":"2026-12-01T10:00:00Z",
				  "subject":{"title":"n{{{id}}}","type":"Issue","url":null},
				  "repository":{"full_name":"octocat/hello-world"}}
				  """;
	}
}
