using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Components;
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
internal sealed class GitHubMilestoneWidgetTests
{
	private const string WorkId = "6a4c0d2e-0000-0000-0000-000000000032";

	private const string Repository = "octocat/hello-world";

	private static readonly string _widgetType = GitHubWidgetKeys.Qualified(GitHubMilestoneWidget.Id);

	private readonly FakeTimeProvider _time = new() { Now = new DateTimeOffset(2026, 6, 10, 12, 0, 0, TimeSpan.Zero) };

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
			[new GitHubMilestoneWidget(_time)]);
	}

	[Test]
	public async Task Without_a_title_the_widget_reads_the_open_milestones_of_the_repository()
	{
		_hub.Replace([Connected()]);

		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });
		var demand = _hub.DemandsFor(WorkId).Single();

		Assert.Multiple(() =>
		{
			Assert.That(demand.Kind, Is.EqualTo(GitHubDemandKind.Milestones));
			Assert.That(demand.Params.Repository, Is.EqualTo(Repository));
			Assert.That(demand.Params.State, Is.EqualTo("open"));
		});
	}

	[Test]
	public async Task Without_a_title_the_open_milestone_due_next_is_shown()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });

		Publish(Milestone(1, "Backlog", 9, 0, null),
			Milestone(2, "v3.0", 4, 0, _time.GetUtcNow().AddDays(60)),
			Milestone(3, "v2.0", 6, 18, _time.GetUtcNow().AddDays(9)),
			Milestone(4, "v1.0", 0, 30, _time.GetUtcNow().AddDays(-30), "closed"));
		var root = Root(session);
		var large = CalendarTree.Texts(CalendarTree.Get(root, "large"));

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(root).Count(text => text == "v2.0"), Is.EqualTo(1));
			Assert.That(large, Does.Contain("75%"));
			Assert.That(large, Does.Contain("6 open issues left"));
			Assert.That(large, Does.Contain("Due in 9 days"));
		});
	}

	[Test]
	public async Task A_named_milestone_is_shown_even_when_another_is_due_sooner()
	{
		_hub.Replace([Connected()]);
		await using var session
			= await OpenAsync(new { account = WorkId, repository = Repository, milestone = "V3.0" });

		Publish(Milestone(2, "v3.0", 1, 3, _time.GetUtcNow().AddDays(60)),
			Milestone(3, "v2.0", 6, 18, _time.GetUtcNow().AddDays(9)));
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(_hub.DemandsFor(WorkId).Single().Params.State, Is.EqualTo("all"));
			Assert.That(CalendarTree.Text(CalendarTree.Get(CalendarTree.Get(root, "small"), "progress.value")),
				Is.EqualTo("75%"));
			Assert.That(CalendarTree.Texts(root), Does.Contain("v3.0"));
		});
	}

	[Test]
	public async Task An_open_milestone_past_its_due_date_is_shown_as_overdue()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });

		Publish(Milestone(5, "Sprint 12", 2, 8, _time.GetUtcNow().AddDays(-3)));
		var due = CalendarTree.Get(CalendarTree.Get(Root(session), "large"), "due");

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Text(due), Is.EqualTo("Overdue by 3 days"));
			Assert.That(due.Properties[UiComponentProperties.Color].GetString(), Is.EqualTo(GitHubWidgetStyle.Closed));
		});
	}

	[Test]
	public async Task A_repository_without_a_matching_milestone_says_so()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });

		Publish();

		Assert.That(CalendarTree.Texts(Root(session)), Does.Contain("No matching milestone."));
	}

	[Test]
	public async Task A_failure_without_data_replaces_the_body_with_the_reason()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });

		_hub.Publish(WorkId,
			_hub.DemandsFor(WorkId).Single(),
			new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.Unreachable) });

		Assert.That(CalendarTree.Texts(Root(session)), Does.Contain("GitHub cannot be reached right now."));
	}

	[Test]
	public async Task Without_a_repository_the_widget_asks_for_one()
	{
		_hub.Replace([Connected()]);

		await using var session = await OpenAsync(new { account = WorkId });

		Assert.Multiple(() =>
		{
			Assert.That(_hub.DemandsFor(WorkId), Is.Empty);
			Assert.That(CalendarTree.Texts(Root(session)), Does.Contain("Choose a repository in the widget settings."));
		});
	}

	[Test]
	public async Task The_sample_renders_without_any_account()
	{
		await using var session = await OpenAsync(new { }, true);

		Assert.That(CalendarTree.Texts(Root(session)), Does.Contain("75%"));
	}

	private static GitHubMilestone Milestone(
		long number,
		string title,
		long open,
		long closed,
		DateTimeOffset? due,
		string state = "open")
	{
		return new GitHubMilestone
		{
			Number = number,
			Title = title,
			State = state,
			OpenIssues = open,
			ClosedIssues = closed,
			DueOn = due,
			Url = "https://github.com/octocat/hello-world/milestone/" + number
		};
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

	private void Publish(params GitHubMilestone[] milestones)
	{
		_hub.Publish(WorkId,
			_hub.DemandsFor(WorkId).Single(),
			new GitHubDemandResult { Data = GitHubList.From(milestones) });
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
