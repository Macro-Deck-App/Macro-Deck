using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Nodes;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Integrations.GitHub;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.Jira;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubActivityFeedWidgetTests
{
	private const string WorkId = "6a4c0d2e-0000-0000-0000-000000000032";

	private const string First = "octocat/hello-world";

	private const string Second = "octocat/spoon-knife";

	private static readonly string _widgetType = GitHubWidgetKeys.Qualified(GitHubActivityFeedWidget.Id);

	private GitHubHub _hub = null!;
	private FakeHostBrowser _browser = null!;
	private GitHubUiProvider _provider = null!;

	[SetUp]
	public void SetUp()
	{
		_hub = new GitHubHub();
		_browser = new FakeHostBrowser();
		_hub.UseBrowser(_browser);
		var resources = new BuiltInUiResources(GitHubIntegration.IntegrationId,
			new UiResourceStore(),
			typeof(GitHubIntegration));
		_provider = new GitHubUiProvider(_hub,
			() => resources,
			_ => null,
			(_, _) =>
			{
			});
		_hub.Replace([Connected()]);
	}

	[Test]
	public async Task Each_repository_has_its_own_event_feed()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = First + ", " + Second });
		var demands = _hub.DemandsFor(WorkId);

		Assert.Multiple(() =>
		{
			Assert.That(demands.Select(demand => demand.Kind), Is.All.EqualTo(GitHubDemandKind.RepositoryEvents));
			Assert.That(demands.Select(demand => demand.Params.Repository),
				Is.EquivalentTo(new[] { First, Second }));
		});
	}

	[Test]
	public async Task Events_of_all_repositories_are_merged_newest_first_as_sentences()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = First + ", " + Second });
		var now = DateTimeOffset.UtcNow;
		Publish(First,
			Event("1", "IssuesEvent", "alice", First, now.AddMinutes(-5)) with
			{
				Action = "opened", Number = 7, Title = "Fix login"
			},
			Event("2", "PushEvent", "bob", First, now.AddHours(-3)) with { Ref = "refs/heads/main" });
		Publish(Second,
			Event("3", "ReleaseEvent", "carol", Second, now.AddHours(-1)) with
			{
				Action = "published", Title = "v2.0"
			});
		var texts = CalendarTree.Texts(CalendarTree.Get(Root(session), "large"));
		string[] expected = ["alice opened issue #7", "carol published release v2.0", "bob pushed to main"];

		Assert.Multiple(() =>
		{
			Assert.That(texts.Where(expected.Contains), Is.EqualTo(expected));
			Assert.That(texts, Does.Contain("octocat/hello-world · Fix login"));
			Assert.That(texts, Does.Contain("5 minutes ago"));
		});
	}

	[Test]
	public async Task The_type_filter_hides_other_kinds_of_activity()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = First, types = "releases" });
		Publish(First,
			Event("1", "IssuesEvent", "alice", First, DateTimeOffset.UtcNow) with { Action = "opened", Number = 7 },
			Event("2", "ReleaseEvent", "carol", First, DateTimeOffset.UtcNow) with { Title = "v2.0" });
		var texts = CalendarTree.Texts(CalendarTree.Get(Root(session), "large"));

		Assert.Multiple(() =>
		{
			Assert.That(texts, Does.Contain("carol published release v2.0"));
			Assert.That(texts, Does.Not.Contain("alice opened issue #7"));
		});
	}

	[Test]
	public async Task A_quiet_repository_shows_an_empty_message()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = First });
		Publish(First);

		Assert.That(CalendarTree.Texts(CalendarTree.Get(Root(session), "large")), Does.Contain("No recent activity"));
	}

	[Test]
	public async Task A_failing_repository_is_named_inline_while_the_others_still_show()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = First + ", " + Second });
		Publish(First,
			Event("1", "WatchEvent", "dave", First, DateTimeOffset.UtcNow) with { Action = "started" });
		_hub.Publish(WorkId,
			Demand(Second),
			new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.NotFound) });
		var texts = CalendarTree.Texts(CalendarTree.Get(Root(session), "large"));

		Assert.Multiple(() =>
		{
			Assert.That(texts, Does.Contain("dave starred octocat/hello-world"));
			Assert.That(texts, Does.Contain("Not found on GitHub. Check the name and that the account can see it."));
			Assert.That(texts, Does.Contain(Second));
		});
	}

	[Test]
	public async Task When_every_repository_fails_the_body_gives_the_reason()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = First });
		_hub.Publish(WorkId,
			Demand(First),
			new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.Unreachable) });
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(root), Does.Contain("GitHub cannot be reached right now."));
			Assert.That(CalendarTree.Find(root, "large"), Is.Null);
		});
	}

	[Test]
	public async Task Pressing_an_event_opens_its_target()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = First });
		Publish(First,
			Event("1", "IssuesEvent", "alice", First, DateTimeOffset.UtcNow) with
			{
				Action = "closed", Number = 7, Url = "https://github.com/octocat/hello-world/issues/7"
			});

		CalendarTree.Press(session,
			GitHubCommitsWidgetTests.Row(CalendarTree.Get(Root(session), "large"), "alice closed issue #7"));

		await CalendarTree.WaitForAsync(() => !_browser.Opened.IsEmpty, "The event target was not opened.");
		Assert.That(_browser.Opened.Single().AbsoluteUri,
			Is.EqualTo("https://github.com/octocat/hello-world/issues/7"));
	}

	[Test]
	public async Task The_sample_renders_without_any_account()
	{
		await using var session = await OpenAsync(new { }, true);

		Assert.That(CalendarTree.Texts(CalendarTree.Get(Root(session), "large")),
			Does.Contain("monalisa pushed to main"));
	}

	private static GitHubAccountSnapshot Connected()
	{
		return new GitHubAccountSnapshot
		{
			EntryId = WorkId,
			Title = "Work",
			VariableKey = "work",
			Endpoints = GitHubEndpoints.GitHubCom,
			Login = "octocat",
			Connection = GitHubConnection.Connected
		};
	}

	private static GitHubEvent Event(string id, string type, string actor, string repository, DateTimeOffset at)
	{
		return new GitHubEvent
		{
			Id = id,
			Type = type,
			Actor = actor,
			Repository = repository,
			CreatedAt = at
		};
	}

	private GitHubDemand Demand(string repository)
	{
		return _hub.DemandsFor(WorkId).Single(demand => demand.Params.Repository == repository);
	}

	private void Publish(string repository, params GitHubEvent[] events)
	{
		_hub.Publish(WorkId, Demand(repository), new GitHubDemandResult { Data = GitHubList.From(events) });
	}

	private static UiNode Root(IUiSession session)
	{
		return session.BuildTree().Root;
	}

	private async Task<IUiSession> OpenAsync(object data, bool sample = false)
	{
		return (await _provider.CreateSessionAsync(new UiSessionRequest
			{
				Surface = CalendarWidgetHarness.WidgetSurface(_widgetType, data, sample),
				UiModelVersion = 1
			},
			CancellationToken.None))!;
	}
}
