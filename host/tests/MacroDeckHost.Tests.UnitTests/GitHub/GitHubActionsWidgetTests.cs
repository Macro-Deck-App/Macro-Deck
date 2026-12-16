using System.Globalization;
using MacroDeck.Sdk.Ui;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.Widgets;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubActionsWidgetTests
{
	private static readonly DateTimeOffset _start = new(2026, 3, 2, 8, 0, 0, TimeSpan.Zero);

	private GitHubWidgetBench _bench = null!;

	[SetUp]
	public void SetUp()
	{
		_bench = new GitHubWidgetBench();
	}

	[Test]
	public async Task Each_monitored_workflow_becomes_a_run_demand_for_its_repository_workflow_and_branch()
	{
		await using var session = await OpenAsync("octocat/hello-world:ci.yml@main, octocat/spoon-knife");
		var demands = _bench.Hub.DemandsFor(GitHubWidgetBench.WorkId);

		Assert.Multiple(() =>
		{
			Assert.That(demands.Select(demand => demand.Kind), Is.All.EqualTo(GitHubDemandKind.WorkflowRuns));
			Assert.That(demands.Select(demand => (demand.Params.Repository, demand.Params.Workflow, demand.Params.Ref)),
				Is.EquivalentTo(new (string?, string?, string?)[]
				{
					("octocat/hello-world", "ci.yml", "main"),
					("octocat/spoon-knife", null, null)
				}));
		});
	}

	[Test]
	public async Task Data_shows_the_latest_state_when_small_and_name_duration_and_branch_when_large()
	{
		await using var session = await OpenAsync("octocat/hello-world:ci.yml@main");

		_bench.Publish(_bench.Demand(), Runs(Run(3, "completed", "success"), Run(2, "completed", "failure")));
		var root = GitHubWidgetBench.Root(session);
		var list = CalendarTree.Texts(CalendarTree.Get(root, "list"));

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("Succeeded"));
			Assert.That(list, Does.Contain("CI"));
			Assert.That(list, Does.Contain("2:34"));
			Assert.That(list, Does.Contain("main"));
		});
	}

	[Test]
	public async Task Queued_running_failed_and_cancelled_runs_are_told_apart()
	{
		var targets = new[] { "octocat/a", "octocat/b", "octocat/c", "octocat/d" };
		await using var session = await OpenAsync(string.Join(", ", targets));
		var demands = _bench.Hub.DemandsFor(GitHubWidgetBench.WorkId);

		_bench.Publish(demands.Single(demand => demand.Params.Repository == "octocat/a"), Runs(Run(1, "queued", null)));
		_bench.Publish(demands.Single(demand => demand.Params.Repository == "octocat/b"),
			Runs(Run(1, "in_progress", null)));
		_bench.Publish(demands.Single(demand => demand.Params.Repository == "octocat/c"),
			Runs(Run(1, "completed", "timed_out")));
		_bench.Publish(demands.Single(demand => demand.Params.Repository == "octocat/d"),
			Runs(Run(1, "completed", "cancelled")));
		var list = CalendarTree.Texts(CalendarTree.Get(GitHubWidgetBench.Root(session), "list"));

		Assert.That(list, Is.SupersetOf(new[] { "Queued", "Running", "Failed", "Cancelled" }));
	}

	[Test]
	public async Task A_workflow_without_runs_says_so()
	{
		await using var session = await OpenAsync("octocat/hello-world");

		_bench.Publish(_bench.Demand(), Runs());

		Assert.That(CalendarTree.Texts(CalendarTree.Get(GitHubWidgetBench.Root(session), "small")),
			Does.Contain("No runs yet"));
	}

	[Test]
	public async Task Without_workflows_the_widget_asks_for_one()
	{
		await using var session = await OpenAsync(string.Empty);

		Assert.That(CalendarTree.Texts(GitHubWidgetBench.Root(session)),
			Does.Contain("Add a workflow in the widget settings."));
	}

	[Test]
	public async Task A_failure_without_data_replaces_the_body_with_the_reason()
	{
		await using var session = await OpenAsync("octocat/hello-world");

		_bench.Fail(_bench.Demand(), GitHubFailureKind.MissingPermission);
		var root = GitHubWidgetBench.Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Find(root, "small"), Is.Null);
			Assert.That(CalendarTree.Find(root, "message"), Is.Not.Null);
		});
	}

	[Test]
	public async Task Pressing_the_widget_opens_the_latest_run()
	{
		await using var session = await OpenAsync("octocat/hello-world");
		_bench.Publish(_bench.Demand(), Runs(Run(3, "completed", "success"), Run(2, "completed", "failure")));

		GitHubWidgetBench.PressIn(session, "small");
		await CalendarTree.WaitForAsync(() => !_bench.Browser.Opened.IsEmpty, "nothing was opened");

		Assert.That(_bench.Browser.Opened.Single().AbsoluteUri,
			Is.EqualTo("https://github.com/octocat/hello-world/actions/runs/3"));
	}

	[Test]
	public async Task Every_workflow_in_the_list_shows_its_name_at_the_same_size()
	{
		await using var session = await OpenAsync("octocat/a, octocat/b, octocat/c");
		var demands = _bench.Hub.DemandsFor(GitHubWidgetBench.WorkId);

		_bench.Publish(demands.Single(demand => demand.Params.Repository == "octocat/a"),
			Runs(Run(1, "completed", "success") with { Name = "CI" }));
		_bench.Publish(demands.Single(demand => demand.Params.Repository == "octocat/b"),
			Runs(Run(2, "completed", "success") with
			{
				Name = "Build, sign and publish every package to every registry"
			}));
		_bench.Publish(demands.Single(demand => demand.Params.Repository == "octocat/c"),
			Runs(Run(3, "completed", "failure") with { Name = "Docs" }));
		var list = CalendarTree.Get(GitHubWidgetBench.Root(session), "list");

		ListRowText.AssertOneSize(ListRowText.Runs(list, "name"), 2);
	}

	private static GitHubWorkflowRuns Runs(params GitHubWorkflowRun[] runs)
	{
		return new GitHubWorkflowRuns(runs.Length, GitHubList.From(runs));
	}

	private static GitHubWorkflowRun Run(long id, string status, string? conclusion)
	{
		return new GitHubWorkflowRun
		{
			Id = id,
			Name = "CI",
			Status = status,
			Conclusion = conclusion,
			Branch = "main",
			Url = "https://github.com/octocat/hello-world/actions/runs/" + id.ToString(CultureInfo.InvariantCulture),
			CreatedAt = _start,
			RunStartedAt = _start,
			UpdatedAt = _start.AddSeconds(154)
		};
	}

	private Task<IUiSession> OpenAsync(string workflows)
	{
		return _bench.OpenAsync(GitHubActionsWidget.Id, new { account = GitHubWidgetBench.WorkId, workflows });
	}
}
