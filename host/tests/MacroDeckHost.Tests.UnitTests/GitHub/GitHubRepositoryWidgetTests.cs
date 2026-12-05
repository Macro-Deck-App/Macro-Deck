using System.Net;
using MacroDeck.Sdk.Ui;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubRepositoryWidgetTests
{
	private const string Repository = "octocat/hello-world";

	private const string RepositoryJson = """
										  {"full_name":"octocat/hello-world","html_url":"https://github.com/octocat/hello-world",
										  "stargazers_count":2481,"watchers_count":2481,"subscribers_count":87,"forks_count":316,
										  "open_issues_count":51}
										  """;

	private const string CountsJson = """
									  {"data":{"repository":{"issues":{"totalCount":42},"pullRequests":{"totalCount":9}}}}
									  """;

	private GitHubWidgetBench _bench = null!;

	[SetUp]
	public void SetUp()
	{
		_bench = new GitHubWidgetBench();
	}

	[Test]
	public async Task The_widget_asks_for_the_repository_and_its_latest_release()
	{
		await using var session = await OpenAsync();
		var demands = _bench.Hub.DemandsFor(GitHubWidgetBench.WorkId);

		Assert.That(demands.Select(demand => (demand.Kind, demand.Params.Repository)),
			Is.EquivalentTo(new[]
			{
				(GitHubDemandKind.Repository, (string?)Repository),
				(GitHubDemandKind.LatestRelease, (string?)Repository)
			}));
	}

	[Test]
	public async Task Without_release_metrics_the_latest_release_is_not_fetched()
	{
		await using var session = await OpenAsync(new
		{
			account = GitHubWidgetBench.WorkId,
			repository = Repository,
			metrics = new[] { "stars", "issues" }
		});

		Assert.That(_bench.Demand().Kind, Is.EqualTo(GitHubDemandKind.Repository));
	}

	[Test]
	public async Task Watchers_are_the_repository_subscribers_not_its_stargazers()
	{
		var http = new GitHubHttpHandler
		{
			Respond = request => GitHubHttpHandler.Json(HttpStatusCode.OK,
				request.Path == "/graphql" ? CountsJson : RepositoryJson)
		};
		var details = (await GitHubTestClients.Client(http).GetRepositoryAsync(Repository, CancellationToken.None))
			.Data;
		await using var session = await OpenAsync(new
		{
			account = GitHubWidgetBench.WorkId,
			repository = Repository,
			metrics = new[] { "watchers" }
		});

		_bench.Publish(_bench.Demand(), details);
		var small = CalendarTree.Texts(CalendarTree.Get(GitHubWidgetBench.Root(session), "small"));

		Assert.Multiple(() =>
		{
			Assert.That(details.Watchers, Is.EqualTo(87));
			Assert.That(small, Does.Contain("87"));
			Assert.That(small, Does.Contain("Watchers"));
		});
	}

	[Test]
	public async Task Data_shows_the_first_metric_when_small_and_every_metric_with_the_release_when_large()
	{
		await using var session = await OpenAsync();
		var demands = _bench.Hub.DemandsFor(GitHubWidgetBench.WorkId);

		_bench.Publish(demands.Single(demand => demand.Kind == GitHubDemandKind.Repository), Details());
		_bench.Publish(demands.Single(demand => demand.Kind == GitHubDemandKind.LatestRelease),
			new GitHubLatestRelease(new GitHubRelease
			{
				Id = 1,
				TagName = "v3.2.0",
				Assets =
				[
					new GitHubReleaseAsset("app.zip", 1200, 0, null),
					new GitHubReleaseAsset("app.dmg", 300, 0, null)
				]
			}));
		var root = GitHubWidgetBench.Root(session);
		var large = CalendarTree.Texts(CalendarTree.Get(root, "large"));

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("2.5k"));
			Assert.That(large, Does.Contain("316"));
			Assert.That(large, Does.Contain("42"));
			Assert.That(large, Does.Contain("9"));
			Assert.That(large, Does.Contain("v3.2.0"));
			Assert.That(large, Does.Contain("1.5k"));
		});
	}

	[Test]
	public async Task A_repository_without_releases_shows_no_release()
	{
		await using var session = await OpenAsync();
		var demands = _bench.Hub.DemandsFor(GitHubWidgetBench.WorkId);

		_bench.Publish(demands.Single(demand => demand.Kind == GitHubDemandKind.Repository), Details());
		_bench.Publish(demands.Single(demand => demand.Kind == GitHubDemandKind.LatestRelease),
			new GitHubLatestRelease(null));
		var large = CalendarTree.Texts(CalendarTree.Get(GitHubWidgetBench.Root(session), "large"));

		Assert.Multiple(() =>
		{
			Assert.That(large, Does.Contain("Latest release"));
			Assert.That(large, Does.Not.Contain("v3.2.0"));
		});
	}

	[Test]
	public async Task Without_a_repository_the_widget_asks_for_one()
	{
		await using var session = await OpenAsync(new { account = GitHubWidgetBench.WorkId });

		Assert.Multiple(() =>
		{
			Assert.That(_bench.Hub.DemandsFor(GitHubWidgetBench.WorkId), Is.Empty);
			Assert.That(CalendarTree.Texts(GitHubWidgetBench.Root(session)),
				Does.Contain("Choose a repository in the widget settings."));
		});
	}

	[Test]
	public async Task A_failure_without_data_replaces_the_body_with_the_reason()
	{
		await using var session = await OpenAsync();

		foreach (var demand in _bench.Hub.DemandsFor(GitHubWidgetBench.WorkId))
		{
			_bench.Fail(demand, GitHubFailureKind.NotFound);
		}

		var root = GitHubWidgetBench.Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Find(root, "small"), Is.Null);
			Assert.That(CalendarTree.Find(root, "message"), Is.Not.Null);
		});
	}

	[Test]
	public async Task Pressing_a_count_opens_the_repository()
	{
		await using var session = await OpenAsync();
		var demands = _bench.Hub.DemandsFor(GitHubWidgetBench.WorkId);
		_bench.Publish(demands.Single(demand => demand.Kind == GitHubDemandKind.Repository), Details());
		_bench.Publish(demands.Single(demand => demand.Kind == GitHubDemandKind.LatestRelease),
			new GitHubLatestRelease(null));

		GitHubWidgetBench.PressIn(session, "small");
		await CalendarTree.WaitForAsync(() => !_bench.Browser.Opened.IsEmpty, "nothing was opened");

		Assert.That(_bench.Browser.Opened.Single().AbsoluteUri, Is.EqualTo("https://github.com/octocat/hello-world"));
	}

	private static GitHubRepository Details()
	{
		return new GitHubRepository
		{
			FullName = Repository,
			Stars = 2481,
			Forks = 316,
			Watchers = 87,
			OpenIssues = 42,
			OpenPullRequests = 9
		};
	}

	private Task<IUiSession> OpenAsync(object? data = null)
	{
		return _bench.OpenAsync(GitHubRepositoryWidget.Id,
			data ?? new { account = GitHubWidgetBench.WorkId, repository = Repository });
	}
}
