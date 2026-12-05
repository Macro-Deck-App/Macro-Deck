using System.Net;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Nodes;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Integrations.GitHub;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.Delegation;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubBranchStatusWidgetTests
{
	private const string WorkId = "6a4c0d2e-0000-0000-0000-000000000031";

	private const string Repository = "octocat/hello-world";

	private static readonly string _widgetType = GitHubWidgetKeys.Qualified(GitHubBranchStatusWidget.Id);

	private readonly FakeTimeProvider _time = new();

	private GitHubHub _hub = null!;
	private GitHubUiProvider _provider = null!;

	[SetUp]
	public void SetUp()
	{
		_hub = new GitHubHub();
		var resources = new BuiltInUiResources(GitHubIntegration.IntegrationId,
			new UiResourceStore(),
			typeof(GitHubIntegration));
		_provider = new GitHubUiProvider(_hub,
			() => resources,
			_ => null,
			(_, _) =>
			{
			},
			[new GitHubBranchStatusWidget(_time)]);
	}

	[Test]
	public async Task The_widget_compares_the_branch_with_the_default_branch_and_reads_its_head()
	{
		_hub.Replace([Connected()]);

		await using var session
			= await OpenAsync(new { account = WorkId, repository = Repository, branch = "feature/x" });
		var demands = _hub.DemandsFor(WorkId);

		Assert.Multiple(() =>
		{
			var compare = demands.Single(demand => demand.Kind == GitHubDemandKind.Compare).Params;
			Assert.That(compare.Repository, Is.EqualTo(Repository));
			Assert.That(compare.Head, Is.EqualTo("feature/x"));
			Assert.That(compare.Base, Is.Null);
			Assert.That(demands.Single(demand => demand.Kind == GitHubDemandKind.Commits).Params.Ref,
				Is.EqualTo("feature/x"));
			Assert.That(demands.Single(demand => demand.Kind == GitHubDemandKind.CombinedStatus).Params.Ref,
				Is.EqualTo("feature/x"));
			Assert.That(demands.Single(demand => demand.Kind == GitHubDemandKind.CheckRuns).Params.Ref,
				Is.EqualTo("feature/x"));
		});
	}

	[Test]
	public async Task A_chosen_base_branch_is_compared_instead_of_the_default_branch()
	{
		_hub.Replace([Connected()]);

		await using var session = await OpenAsync(new
		{
			account = WorkId, repository = Repository, branch = "feature/x", @base = "develop"
		});

		Assert.That(_hub.DemandsFor(WorkId).Single(demand => demand.Kind == GitHubDemandKind.Compare).Params.Base,
			Is.EqualTo("develop"));
	}

	[Test]
	public async Task Without_a_base_branch_the_comparison_runs_against_the_repository_default_branch()
	{
		var http = new GitHubHttpHandler
		{
			Respond = request => request.Path switch
			{
				"/repos/octocat/hello-world" => GitHubHttpHandler.Json(HttpStatusCode.OK,
					"""{"full_name":"octocat/hello-world","default_branch":"trunk"}"""),
				"/graphql" => GitHubHttpHandler.Json(HttpStatusCode.OK,
					"""{"data":{"repository":{"issues":{"totalCount":0},"pullRequests":{"totalCount":0}}}}"""),
				"/repos/octocat/hello-world/compare/trunk...feature" => GitHubHttpHandler.Json(HttpStatusCode.OK,
					"""{"status":"ahead","ahead_by":2,"behind_by":0,"total_commits":2}"""),
				_ => GitHubHttpHandler.Json(HttpStatusCode.NotFound, """{"message":"Not Found"}""")
			}
		};
		var demand = GitHubDemand.Of(GitHubDemandKind.Compare,
			new GitHubDemandParams { Repository = Repository, Head = "feature" });

		var response = await GitHubDemandFetcher.FetchAsync(GitHubTestClients.Client(http),
			demand,
			"octocat",
			_time.GetUtcNow(),
			CancellationToken.None);

		Assert.That(response.Data, Is.EqualTo(new GitHubComparison("ahead", 2, 0, 2, null)));
	}

	[Test]
	public async Task Small_shows_commits_ahead_and_behind_and_large_adds_the_head_commit_and_checks()
	{
		_hub.Replace([Connected()]);
		await using var session
			= await OpenAsync(new { account = WorkId, repository = Repository, branch = "feature" });
		var options = new GitHubBranchStatusOptions { Repository = Repository, Branch = "feature" };

		Publish(options.Compare, new GitHubComparison("diverged", 3, 1, 3, null));
		Publish(options.Commits,
			GitHubList.From([
				new GitHubCommit
				{
					Sha = "abc", Message = "Fix login", Author = "monalisa", Date = _time.GetUtcNow().AddHours(-2)
				}
			]));
		Publish(options.Statuses, new GitHubCombinedStatus("pending", 0, GitHubList<GitHubCommitStatus>.Empty));
		Publish(options.CheckRuns,
			new GitHubCheckRuns(2,
				GitHubList.From([
					new GitHubCheckRun(1, "build", "completed", "success", null),
					new GitHubCheckRun(2, "test", "completed", "failure", null)
				])));
		var root = Root(session);
		var small = CalendarTree.Texts(CalendarTree.Get(root, "small"));
		var large = CalendarTree.Texts(CalendarTree.Get(root, "large"));

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Text(CalendarTree.Get(CalendarTree.Get(root, "small"), "ahead.value")),
				Is.EqualTo("3"));
			Assert.That(CalendarTree.Text(CalendarTree.Get(CalendarTree.Get(root, "small"), "behind.value")),
				Is.EqualTo("1"));
			Assert.That(small, Does.Contain("ahead").And.Contain("behind"));
			Assert.That(large, Does.Contain("Fix login"));
			Assert.That(large, Does.Contain("monalisa"));
			Assert.That(large, Does.Contain("2 hours ago"));
			Assert.That(large, Does.Contain("Checks failing"));
		});
	}

	[Test]
	public async Task A_head_without_any_status_or_check_says_so()
	{
		_hub.Replace([Connected()]);
		await using var session
			= await OpenAsync(new { account = WorkId, repository = Repository, branch = "feature" });
		var options = new GitHubBranchStatusOptions { Repository = Repository, Branch = "feature" };

		Publish(options.Compare, new GitHubComparison("identical", 0, 0, 0, null));
		Publish(options.Commits, GitHubList<GitHubCommit>.Empty);
		Publish(options.Statuses, new GitHubCombinedStatus("pending", 0, GitHubList<GitHubCommitStatus>.Empty));
		Publish(options.CheckRuns, new GitHubCheckRuns(0, GitHubList<GitHubCheckRun>.Empty));

		Assert.That(CalendarTree.Texts(CalendarTree.Get(Root(session), "large")), Does.Contain("No checks"));
	}

	[Test]
	public async Task Without_a_repository_and_branch_the_widget_asks_for_them_and_fetches_nothing()
	{
		_hub.Replace([Connected()]);

		await using var session = await OpenAsync(new { account = WorkId });

		Assert.Multiple(() =>
		{
			Assert.That(_hub.DemandsFor(WorkId), Is.Empty);
			Assert.That(CalendarTree.Texts(Root(session)),
				Does.Contain("Choose a repository and a branch in the widget settings."));
		});
	}

	[Test]
	public async Task An_unknown_branch_shows_the_reason_instead_of_numbers()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository, branch = "gone" });

		foreach (var demand in _hub.DemandsFor(WorkId))
		{
			_hub.Publish(WorkId,
				demand,
				new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.NotFound) });
		}

		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(root),
				Does.Contain("Not found on GitHub. Check the name and that the account can see it."));
			Assert.That(CalendarTree.Find(root, "small"), Is.Null);
		});
	}

	[Test]
	public async Task The_sample_renders_without_any_account()
	{
		await using var session = await OpenAsync(new { }, true);

		Assert.That(CalendarTree.Texts(Root(session)), Does.Contain("Fix the login redirect"));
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

	private void Publish(GitHubDemand demand, object data)
	{
		_hub.Publish(WorkId, demand, new GitHubDemandResult { Data = data });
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
