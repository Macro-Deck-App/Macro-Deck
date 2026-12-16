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
using MacroDeckHost.Tests.UnitTests.Widgets;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubCommitsWidgetTests
{
	private const string WorkId = "6a4c0d2e-0000-0000-0000-000000000031";

	private const string Repository = "octocat/hello-world";

	private static readonly string _widgetType = GitHubWidgetKeys.Qualified(GitHubCommitsWidget.Id);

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
	public async Task A_weekly_range_asks_for_the_branch_commits_and_the_weekly_statistics()
	{
		await using var session = await OpenAsync(new
		{
			account = WorkId,
			repository = "https://github.com/octocat/hello-world",
			branch = "release/2.x",
			range = "12w"
		});
		var demands = _hub.DemandsFor(WorkId);
		var commits = demands.Single(demand => demand.Kind == GitHubDemandKind.Commits);

		Assert.Multiple(() =>
		{
			Assert.That(demands, Has.Count.EqualTo(2));
			Assert.That(commits.Params.Repository, Is.EqualTo(Repository));
			Assert.That(commits.Params.Ref, Is.EqualTo("release/2.x"));
			Assert.That(demands.Any(demand => demand.Kind == GitHubDemandKind.CommitActivity), Is.True);
		});
	}

	[Test]
	public async Task A_short_range_counts_days_from_the_commit_list_without_the_statistics()
	{
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository, range = "7d" });
		var demand = _hub.DemandsFor(WorkId).Single();
		var now = DateTimeOffset.UtcNow;

		_hub.Publish(WorkId,
			demand,
			Result(GitHubList.From([
				Commit("a1", "Today", now),
				Commit("b2", "Yesterday", now.AddDays(-1)),
				Commit("c3", "Earlier", now.AddDays(-3)),
				Commit("d4", "Too old", now.AddDays(-10))
			])));
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(demand.Kind, Is.EqualTo(GitHubDemandKind.Commits));
			Assert.That(demand.Params.Limit, Is.GreaterThanOrEqualTo(100));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("3"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "wide")), Does.Contain("3 commits"));
		});
	}

	[Test]
	public async Task Data_shows_the_period_total_when_small_and_bars_and_commits_when_large()
	{
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });
		PublishCommits(Commit("4b7e91c03a", "Fix the login redirect", DateTimeOffset.UtcNow.AddHours(-2)));
		PublishActivity(Activity(false, 50, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12));
		var root = Root(session);
		var large = CalendarTree.Get(root, "large");

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("78"));
			Assert.That(CalendarTree.Texts(large), Does.Contain("Fix the login redirect"));
			Assert.That(CalendarTree.Texts(large), Does.Contain("monalisa · 4b7e91c"));
			Assert.That(CalendarTree.Texts(large), Does.Contain("2 hours ago"));
			Assert.That(Cells(CalendarTree.Get(root, "wide")), Is.GreaterThan(0));
		});
	}

	[Test]
	public async Task While_GitHub_computes_the_statistics_the_last_bars_stay_and_a_first_request_says_so()
	{
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });
		PublishCommits();
		PublishActivity(Activity(true));
		var computing = CalendarTree.Texts(CalendarTree.Get(Root(session), "wide"));

		PublishActivity(Activity(false, 4, 6));
		PublishActivity(Activity(true));
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(computing, Does.Contain("GitHub is preparing the statistics…"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("10"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "wide")), Does.Contain("10 commits"));
			Assert.That(CalendarTree.Texts(root), Does.Not.Contain("Loading…"));
		});
	}

	[Test]
	public async Task A_repository_without_commits_shows_zero_and_an_empty_message()
	{
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });
		PublishCommits();
		PublishActivity(Activity(false));
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("0"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")), Does.Contain("No commits yet"));
			Assert.That(Cells(CalendarTree.Get(root, "wide")), Is.Zero);
		});
	}

	[Test]
	public async Task A_failure_without_data_replaces_the_body_with_the_reason()
	{
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });
		_hub.Publish(WorkId,
			Demand(GitHubDemandKind.Commits),
			new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.NotFound) });
		PublishActivity(Activity(false));
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(root),
				Does.Contain("Not found on GitHub. Check the name and that the account can see it."));
			Assert.That(CalendarTree.Find(root, "small"), Is.Null);
		});
	}

	[Test]
	public async Task Without_a_repository_the_widget_asks_for_one_and_fetches_nothing()
	{
		await using var session = await OpenAsync(new { account = WorkId });

		Assert.Multiple(() =>
		{
			Assert.That(_hub.DemandsFor(WorkId), Is.Empty);
			Assert.That(CalendarTree.Texts(Root(session)), Does.Contain("Add a repository in the widget settings."));
		});
	}

	[Test]
	public async Task Pressing_a_commit_opens_it_on_GitHub()
	{
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });
		PublishCommits(Commit("4b7e91c03a", "Fix the login redirect", DateTimeOffset.UtcNow));
		PublishActivity(Activity(false, 1));

		CalendarTree.Press(session, Row(CalendarTree.Get(Root(session), "large"), "Fix the login redirect"));

		await CalendarTree.WaitForAsync(() => !_browser.Opened.IsEmpty, "The commit was not opened.");
		Assert.That(_browser.Opened.Single().AbsoluteUri,
			Is.EqualTo("https://github.com/octocat/hello-world/commit/4b7e91c03a"));
	}

	[Test]
	public async Task The_sample_renders_without_any_account()
	{
		await using var session = await OpenAsync(new { }, true);
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("112"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")), Does.Contain("Update the dependencies"));
		});
	}

	internal static int Cells(UiNode root)
	{
		return CalendarTree.Flatten(root).Count(node => node.Id.EndsWith(".cell", StringComparison.Ordinal));
	}

	internal static UiNode Row(UiNode root, string title)
	{
		return CalendarTree.Flatten(root)
			.First(node => node.Children.Any(child => child.Id.EndsWith(".dot", StringComparison.Ordinal))
				&& CalendarTree.Texts(node).Contains(title));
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

	[Test]
	public async Task Every_commit_in_the_list_shows_its_message_at_the_same_size()
	{
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });
		var now = DateTimeOffset.UtcNow;
		PublishCommits(Commit("a1", "Fix", now.AddHours(-1)),
			Commit("b2", "Move the whole settings page over to the new configuration tree", now.AddHours(-2)),
			Commit("c3", "Docs", now.AddHours(-3)),
			Commit("d4", "Speed up startup by loading integrations in parallel where possible", now.AddHours(-4)));
		PublishActivity(Activity(false, 50, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12));
		var large = CalendarTree.Get(Root(session), "large");

		ListRowText.AssertOneSize(ListRowText.Runs(large, "title"), 2);
	}

	private static GitHubCommit Commit(string sha, string message, DateTimeOffset date)
	{
		return new GitHubCommit
		{
			Sha = sha,
			Message = message,
			Author = "monalisa",
			Url = "https://github.com/" + Repository + "/commit/" + sha,
			Date = date
		};
	}

	private static GitHubCommitActivity Activity(bool pending, params int[] totals)
	{
		return new GitHubCommitActivity(pending,
			GitHubList.From(totals.Select((total, index) => new GitHubWeeklyCommits(
				new DateOnly(2026, 1, 4).AddDays(7 * index),
				total,
				GitHubList<int>.Empty))));
	}

	private static GitHubDemandResult Result(object data)
	{
		return new GitHubDemandResult { Data = data };
	}

	private GitHubDemand Demand(GitHubDemandKind kind)
	{
		return _hub.DemandsFor(WorkId).Single(demand => demand.Kind == kind);
	}

	private void PublishCommits(params GitHubCommit[] commits)
	{
		_hub.Publish(WorkId, Demand(GitHubDemandKind.Commits), Result(GitHubList.From(commits)));
	}

	private void PublishActivity(GitHubCommitActivity activity)
	{
		_hub.Publish(WorkId, Demand(GitHubDemandKind.CommitActivity), Result(activity));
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
