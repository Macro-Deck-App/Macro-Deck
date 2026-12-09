using System.Net;
using MacroDeckHost.Integrations.GitHub.Auth;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Tests.UnitTests.Delegation;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubAccountTests
{
	private const string WorkId = "work";
	private const string HomeId = "home";

	private static readonly GitHubDemand _notifications = GitHubDemand.Of(GitHubDemandKind.Notifications,
		GitHubDemandParams.None with { Limit = 20 });

	private FakeTimeProvider _time = null!;
	private GitHubHub _hub = null!;
	private GitHubHttpHandler _http = null!;
	private bool _failing;
	private bool _revoked;
	private IDisposable? _closeDuringFetch;
	private List<GitHubAccount> _accounts = null!;

	[SetUp]
	public void SetUp()
	{
		_time = new FakeTimeProvider();
		_hub = new GitHubHub();
		_failing = false;
		_revoked = false;
		_closeDuringFetch = null;
		_accounts = [];
		_http = new GitHubHttpHandler
		{
			Respond = request =>
			{
				if (request.Path == "/notifications")
				{
					Interlocked.Exchange(ref _closeDuringFetch, null)?.Dispose();
				}

				return request.Path switch
				{
					_ when _revoked => GitHubHttpHandler.Json(HttpStatusCode.Unauthorized, "{}"),
					"/user" => GitHubHttpHandler.Json(HttpStatusCode.OK, GitHubTestClients.ViewerJson),
					"/notifications" when _failing => GitHubHttpHandler.Json(HttpStatusCode.BadGateway, "{}"),
					"/notifications" when request.IfNoneMatch == "\"n1\"" => GitHubHttpHandler.Json(
						HttpStatusCode.NotModified,
						string.Empty),
					"/notifications" => GitHubHttpHandler.Json(HttpStatusCode.OK,
						Notification(request),
						("ETag", "\"n1\"")),
					_ => GitHubHttpHandler.Json(HttpStatusCode.NotFound, "{}")
				};
			}
		};
	}

	[TearDown]
	public async Task TearDown()
	{
		foreach (var account in _accounts)
		{
			await account.DisposeAsync();
		}

		_closeDuringFetch?.Dispose();
		_http.Dispose();
	}

	[Test]
	public async Task Two_widgets_on_the_same_demand_cause_one_fetch()
	{
		var work = Account(WorkId, "work-token");
		using var first = _hub.Subscribe(WorkId, _notifications);
		using var second = _hub.Subscribe(WorkId, _notifications);

		await work.PollAsync(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(_http.To("/notifications"), Has.Count.EqualTo(1));
			Assert.That(_hub.Result(WorkId, _notifications)?.As<GitHubNotifications>()?.Items, Has.Count.EqualTo(1));
		});
	}

	[Test]
	public async Task A_widget_that_subscribes_again_gets_its_data_at_the_next_poll_not_after_the_interval()
	{
		var work = Account(WorkId, "work-token");
		var before = _hub.Subscribe(WorkId, _notifications);
		await work.PollAsync(CancellationToken.None);
		before.Dispose();

		using var after = _hub.Subscribe(WorkId, _notifications);
		_time.Advance(TimeSpan.FromSeconds(5));
		await work.PollAsync(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(_http.To("/notifications"), Has.Count.EqualTo(2));
			Assert.That(_hub.Result(WorkId, _notifications)?.As<GitHubNotifications>()?.Items, Has.Count.EqualTo(1));
		});
	}

	[Test]
	public async Task A_widget_closed_while_its_data_is_being_fetched_gets_it_when_it_subscribes_again()
	{
		var work = Account(WorkId, "work-token");
		_closeDuringFetch = _hub.Subscribe(WorkId, _notifications);
		await work.PollAsync(CancellationToken.None);

		using var after = _hub.Subscribe(WorkId, _notifications);
		_time.Advance(TimeSpan.FromSeconds(5));
		await work.PollAsync(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(_http.To("/notifications"), Has.Count.EqualTo(2));
			Assert.That(_hub.Result(WorkId, _notifications)?.As<GitHubNotifications>()?.Items, Has.Count.EqualTo(1));
		});
	}

	[Test]
	public async Task A_widget_closing_while_another_still_shows_the_demand_does_not_refetch_early()
	{
		var work = Account(WorkId, "work-token");
		var closing = _hub.Subscribe(WorkId, _notifications);
		using var staying = _hub.Subscribe(WorkId, _notifications);
		await work.PollAsync(CancellationToken.None);
		closing.Dispose();

		_time.Advance(TimeSpan.FromSeconds(5));
		await work.PollAsync(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(_http.To("/notifications"), Has.Count.EqualTo(1));
			Assert.That(_hub.Result(WorkId, _notifications)?.As<GitHubNotifications>()?.Items, Has.Count.EqualTo(1));
		});
	}

	[Test]
	public async Task A_failed_refresh_keeps_the_last_data_and_marks_it_stale()
	{
		var work = Account(WorkId, "work-token");
		using var widget = _hub.Subscribe(WorkId, _notifications);
		await work.PollAsync(CancellationToken.None);
		var fresh = _hub.Result(WorkId, _notifications);

		_failing = true;
		_time.Advance(TimeSpan.FromMinutes(2));
		await work.PollAsync(CancellationToken.None);
		var stale = _hub.Result(WorkId, _notifications);

		Assert.Multiple(() =>
		{
			Assert.That(fresh!.Stale, Is.False);
			Assert.That(stale!.Stale, Is.True);
			Assert.That(stale.Data, Is.EqualTo(fresh.Data));
			Assert.That(stale.Failure?.Kind, Is.EqualTo(GitHubFailureKind.Unreachable));
		});
	}

	[Test]
	public async Task Two_accounts_fetch_with_their_own_token_and_their_own_etag_cache()
	{
		var work = Account(WorkId, "work-token");
		var home = Account(HomeId, "home-token");
		using var workWidget = _hub.Subscribe(WorkId, _notifications);
		using var homeWidget = _hub.Subscribe(HomeId, _notifications);

		await work.PollAsync(CancellationToken.None);
		await home.PollAsync(CancellationToken.None);
		var requests = _http.To("/notifications");

		Assert.Multiple(() =>
		{
			Assert.That(requests.Select(request => request.Authorization),
				Is.EqualTo(new[] { "Bearer work-token", "Bearer home-token" }));
			Assert.That(requests.Select(request => request.IfNoneMatch), Is.All.Null);
			Assert.That(Title(WorkId), Is.EqualTo("Bearer work-token"));
			Assert.That(Title(HomeId), Is.EqualTo("Bearer home-token"));
		});
	}

	[Test]
	public async Task An_unchanged_response_keeps_the_data_and_does_not_announce_a_change()
	{
		var work = Account(WorkId, "work-token");
		using var widget = _hub.Subscribe(WorkId, _notifications);
		await work.PollAsync(CancellationToken.None);
		var changes = 0;
		_hub.Changed += (_, _) => changes++;

		_time.Advance(TimeSpan.FromMinutes(2));
		await work.PollAsync(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(_http.To("/notifications")[^1].IfNoneMatch, Is.EqualTo("\"n1\""));
			Assert.That(_hub.Result(WorkId, _notifications)?.As<GitHubNotifications>()?.Items, Has.Count.EqualTo(1));
			Assert.That(changes, Is.Zero);
		});
	}

	[Test]
	public async Task A_fine_grained_token_reports_notifications_as_unavailable_without_asking_github()
	{
		var work = Account(WorkId, "github_pat_fine");
		using var widget = _hub.Subscribe(WorkId, _notifications);

		await work.PollAsync(CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(_hub.Result(WorkId, _notifications)?.Failure?.Kind,
				Is.EqualTo(GitHubFailureKind.FeatureUnavailable));
			Assert.That(_http.To("/notifications"), Is.Empty);
		});
	}

	[Test]
	public async Task A_token_revoked_between_account_checks_marks_the_account_at_the_next_refresh()
	{
		var work = Account(WorkId, "work-token");
		using var widget = _hub.Subscribe(WorkId, _notifications);
		await work.PollAsync(CancellationToken.None);

		_revoked = true;
		_time.Advance(TimeSpan.FromMinutes(2));
		await work.PollAsync(CancellationToken.None);
		await work.PollAsync(CancellationToken.None);

		Assert.That(work.Snapshot.Connection, Is.EqualTo(GitHubConnection.Unauthorized));
	}

	[Test]
	public async Task A_revoked_token_does_not_make_the_account_ask_github_again_and_again()
	{
		_revoked = true;
		var work = Account(WorkId, "work-token");
		using var widget = _hub.Subscribe(WorkId, _notifications);

		work.Start();
		await Task.Delay(TimeSpan.FromMilliseconds(500));

		Assert.Multiple(() =>
		{
			Assert.That(work.Snapshot.Connection, Is.EqualTo(GitHubConnection.Unauthorized));
			Assert.That(_http.To("/user"), Has.Count.EqualTo(1));
		});
	}

	private static string Notification(GitHubRecordedRequest request)
	{
		return $$$"""
				  [{"id":"1","unread":true,"reason":"mention","updated_at":"2026-12-01T10:00:00Z",
				  "subject":{"title":"{{{request.Authorization}}}","type":"Issue",
				  "url":"https://api.github.com/repos/octocat/hello-world/issues/1"},
				  "repository":{"full_name":"octocat/hello-world"}}]
				  """;
	}

	private string? Title(string entryId)
	{
		return _hub.Result(entryId, _notifications)?.As<GitHubNotifications>()?.Items.Single().Title;
	}

	private GitHubAccount Account(string entryId, string token)
	{
		var settings = new GitHubAccountSettings
		{
			Connection = new GitHubConnectionSettings(GitHubEndpoints.GitHubCom, token),
			Login = "octocat",
			TokenKind = GitHubTokenKinds.Detect(token)
		};
		var snapshot = new GitHubAccountSnapshot
		{
			EntryId = entryId,
			Title = entryId,
			VariableKey = entryId,
			Endpoints = GitHubEndpoints.GitHubCom,
			Login = "octocat",
			TokenKind = settings.TokenKind
		};
		var accounts = _hub.Accounts.Where(account => account.EntryId != entryId).Append(snapshot).ToList();
		_hub.Replace(accounts);
		var account = new GitHubAccount(snapshot,
			settings,
			GitHubTestClients.Client(_http, _time, token: token),
			_hub,
			_time);
		_accounts.Add(account);
		return account;
	}
}
