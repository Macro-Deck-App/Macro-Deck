using System.Globalization;
using MacroDeck.Sdk.Ui;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.Widgets;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubPullRequestsWidgetTests
{
	private GitHubWidgetBench _bench = null!;

	[SetUp]
	public void SetUp()
	{
		_bench = new GitHubWidgetBench();
	}

	[Test]
	public async Task Without_filters_the_widget_searches_the_open_pull_requests_the_account_authored()
	{
		await using var session = await OpenAsync();
		var query = _bench.Demand().Params.Query;

		Assert.Multiple(() =>
		{
			Assert.That(_bench.Demand().Kind, Is.EqualTo(GitHubDemandKind.IssueSearch));
			Assert.That(query, Does.Contain("is:pr"));
			Assert.That(query, Does.Contain("is:open"));
			Assert.That(query, Does.Contain("author:octocat"));
		});
	}

	[Test]
	public async Task The_review_queue_asks_for_pull_requests_waiting_on_the_account_across_repositories()
	{
		await using var session = await OpenAsync(new { account = GitHubWidgetBench.WorkId, reviewRequested = true });
		var query = _bench.Demand().Params.Query;

		Assert.Multiple(() =>
		{
			Assert.That(query, Does.Contain("review-requested:octocat"));
			Assert.That(query, Does.Not.Contain("author:"));
			Assert.That(query, Does.Not.Contain("repo:"));
		});
	}

	[Test]
	public async Task Filters_become_search_qualifiers()
	{
		await using var session = await OpenAsync(new
		{
			account = GitHubWidgetBench.WorkId,
			repositories = "octocat/hello-world",
			reviewer = "@me",
			labels = "needs review",
			draft = "exclude",
			checks = "failure"
		});
		var query = _bench.Demand().Params.Query;

		Assert.Multiple(() =>
		{
			Assert.That(query, Does.Contain("repo:octocat/hello-world"));
			Assert.That(query, Does.Contain("reviewed-by:octocat"));
			Assert.That(query, Does.Contain("label:\"needs review\""));
			Assert.That(query, Does.Contain("draft:false"));
			Assert.That(query, Does.Contain("status:failure"));
		});
	}

	[Test]
	public async Task Data_shows_the_count_when_small_and_the_pull_requests_with_their_state_when_large()
	{
		await using var session = await OpenAsync();

		_bench.Publish(_bench.Demand(),
			Search(5,
				PullRequest(12, "Speed up startup") with
				{
					ReviewDecision = "APPROVED",
					ChecksState = "FAILURE",
					Mergeable = "CONFLICTING"
				},
				PullRequest(13, "Try a new layout") with { IsDraft = true }));
		var root = GitHubWidgetBench.Root(session);
		var large = CalendarTree.Texts(CalendarTree.Get(root, "large"));

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("5"));
			Assert.That(large, Does.Contain("#12"));
			Assert.That(large, Does.Contain("Speed up startup"));
			Assert.That(large, Does.Contain("Approved"));
			Assert.That(large, Does.Contain("Checks failing"));
			Assert.That(large, Does.Contain("Merge conflict"));
			Assert.That(large, Does.Contain("Draft"));
		});
	}

	[Test]
	public async Task No_matching_pull_requests_show_zero_and_an_empty_message()
	{
		await using var session = await OpenAsync(new { account = GitHubWidgetBench.WorkId, reviewRequested = true });

		_bench.Publish(_bench.Demand(), Search(0));
		var root = GitHubWidgetBench.Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("0"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")),
				Does.Contain("Nothing is waiting for your review"));
		});
	}

	[Test]
	public async Task A_failure_without_data_replaces_the_body_with_the_reason()
	{
		await using var session = await OpenAsync();

		_bench.Fail(_bench.Demand(), GitHubFailureKind.RateLimited);
		var root = GitHubWidgetBench.Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Find(root, "small"), Is.Null);
			Assert.That(CalendarTree.Find(root, "message"), Is.Not.Null);
		});
	}

	[Test]
	public async Task Pressing_a_pull_request_opens_it()
	{
		await using var session = await OpenAsync();
		_bench.Publish(_bench.Demand(), Search(1, PullRequest(12, "Speed up startup")));

		var row = CalendarTree.Flatten(CalendarTree.Get(GitHubWidgetBench.Root(session), "large"))
			.First(node => CalendarTree.IsPressable(node) && CalendarTree.Texts(node).Contains("#12"));
		CalendarTree.Press(session, row);
		await CalendarTree.WaitForAsync(() => !_bench.Browser.Opened.IsEmpty, "nothing was opened");

		Assert.That(_bench.Browser.Opened.Single().AbsoluteUri,
			Is.EqualTo("https://github.com/octocat/hello-world/pull/12"));
	}

	[Test]
	public async Task Every_pull_request_in_the_list_shows_its_title_at_the_same_size()
	{
		await using var session = await OpenAsync();

		_bench.Publish(_bench.Demand(),
			Search(4,
				PullRequest(1, "Fix"),
				PullRequest(2, "Move the whole settings page over to the new configuration tree"),
				PullRequest(3, "Docs"),
				PullRequest(4, "Speed up startup by loading integrations in parallel where possible")));
		var large = CalendarTree.Get(GitHubWidgetBench.Root(session), "large");

		ListRowText.AssertOneSize(ListRowText.Runs(large, "title"), 2);
	}

	private static GitHubIssueSearch Search(long total, params GitHubIssueItem[] items)
	{
		return new GitHubIssueSearch(total, GitHubList.From(items));
	}

	private static GitHubIssueItem PullRequest(long number, string title)
	{
		var text = number.ToString(CultureInfo.InvariantCulture);
		return new GitHubIssueItem
		{
			Id = "PR_" + text,
			Number = number,
			Title = title,
			Url = "https://github.com/octocat/hello-world/pull/" + text,
			Repository = "octocat/hello-world",
			IsPullRequest = true
		};
	}

	private Task<IUiSession> OpenAsync(object? data = null)
	{
		return _bench.OpenAsync(GitHubPullRequestsWidget.Id, data ?? new { account = GitHubWidgetBench.WorkId });
	}
}
