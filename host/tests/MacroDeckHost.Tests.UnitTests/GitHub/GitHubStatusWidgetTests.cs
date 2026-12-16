using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Nodes;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Integrations.GitHub;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.Jira;
using MacroDeckHost.Tests.UnitTests.Widgets;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubStatusWidgetTests
{
	private static readonly string _widgetType = GitHubWidgetKeys.Qualified(GitHubStatusWidget.Id);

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
			});
	}

	[Test]
	public async Task The_status_is_asked_for_only_while_a_widget_shows_it_and_needs_no_account()
	{
		var session = await OpenAsync(new { });
		var whileShown = _hub.DemandsFor(GitHubHub.GlobalEntryId);
		var texts = CalendarTree.Texts(Root(session));
		await session.DisposeAsync();

		Assert.Multiple(() =>
		{
			Assert.That(whileShown, Is.EqualTo(new[] { GitHubDemand.Status }));
			Assert.That(texts, Does.Contain("Loading…"));
			Assert.That(texts, Does.Not.Contain("Connect a GitHub account in Integrations to use this widget."));
			Assert.That(_hub.DemandsFor(GitHubHub.GlobalEntryId), Does.Not.Contain(GitHubDemand.Status));
		});
	}

	[Test]
	public async Task With_no_accounts_an_operational_GitHub_shows_that_all_systems_work()
	{
		await using var session = await OpenAsync(new { });

		Publish(new GitHubStatusSummary
		{
			Indicator = "none",
			Components = [new GitHubStatusComponent("git", "Git Operations", "operational")]
		});
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("All systems operational"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")), Does.Not.Contain("Git Operations"));
		});
	}

	[Test]
	public async Task An_outage_lists_the_active_incident_and_the_affected_components()
	{
		await using var session = await OpenAsync(new { });

		Publish(new GitHubStatusSummary
		{
			Indicator = "major",
			Components =
			[
				new GitHubStatusComponent("git", "Git Operations", "operational"),
				new GitHubStatusComponent("actions", "Actions", "major_outage"),
				new GitHubStatusComponent("pages", "Pages", "degraded_performance")
			],
			Incidents =
			[
				new GitHubStatusIncident
				{
					Id = "inc1",
					Name = "Actions runs are failing",
					Status = "identified",
					Impact = "major",
					Url = "https://stspg.io/inc1"
				},
				new GitHubStatusIncident
				{
					Id = "inc0", Name = "Old trouble", Status = "resolved", Impact = "minor"
				}
			]
		});
		var large = CalendarTree.Texts(CalendarTree.Get(Root(session), "large"));

		Assert.Multiple(() =>
		{
			Assert.That(large, Does.Contain("Major service outage"));
			Assert.That(large, Does.Contain("Actions runs are failing"));
			Assert.That(large, Does.Contain("Cause identified"));
			Assert.That(large, Does.Contain("Major impact"));
			Assert.That(large, Does.Contain("Actions"));
			Assert.That(large, Does.Contain("Major outage"));
			Assert.That(large, Does.Contain("Pages"));
			Assert.That(large, Does.Contain("Degraded performance"));
			Assert.That(large, Does.Not.Contain("Git Operations"));
			Assert.That(large, Does.Not.Contain("Old trouble"));
		});
	}

	[Test]
	public async Task Pressing_an_incident_opens_its_page_and_the_title_opens_the_status_page()
	{
		var browser = new FakeHostBrowser();
		_hub.UseBrowser(browser);
		await using var session = await OpenAsync(new { });
		Publish(new GitHubStatusSummary
		{
			Indicator = "minor",
			Incidents =
			[
				new GitHubStatusIncident
				{
					Id = "inc1", Name = "Slow pushes", Status = "investigating", Url = "https://stspg.io/inc1"
				}
			]
		});
		var root = Root(session);
		var incident = CalendarTree.Flatten(CalendarTree.Get(root, "large"))
			.First(node => CalendarTree.IsPressable(node) && CalendarTree.Texts(node).Contains("Slow pushes"));

		CalendarTree.Press(session, incident);
		CalendarTree.Press(session, CalendarTree.Get(root, "header"));
		await WaitForAsync(() => browser.Opened.Count == 2);

		Assert.That(browser.Opened.Select(url => url.ToString()),
			Is.EqualTo(new[] { "https://stspg.io/inc1", "https://www.githubstatus.com/" }));
	}

	[Test]
	public async Task An_unreachable_status_page_shows_the_reason()
	{
		await using var session = await OpenAsync(new { });

		_hub.Publish(GitHubHub.GlobalEntryId,
			GitHubDemand.Status,
			new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.Unreachable) });

		Assert.That(CalendarTree.Texts(Root(session)), Does.Contain("GitHub cannot be reached right now."));
	}

	[Test]
	public async Task The_sample_renders_a_localized_incident()
	{
		await using var session = await OpenAsync(new { }, true);

		Assert.That(CalendarTree.Texts(Root(session)), Does.Contain("Delays in Actions runs"));
	}

	[Test]
	public async Task Every_incident_in_the_list_shows_its_title_at_the_same_size()
	{
		await using var session = await OpenAsync(new { });

		Publish(new GitHubStatusSummary
		{
			Indicator = "major",
			Components = [new GitHubStatusComponent("actions", "Actions", "major_outage")],
			Incidents =
			[
				new GitHubStatusIncident { Id = "inc1", Name = "Outage", Status = "identified", Impact = "major" },
				new GitHubStatusIncident
				{
					Id = "inc2",
					Name = "Delays in Actions runs and Pages deployments for some customers in Europe",
					Status = "investigating",
					Impact = "minor"
				}
			]
		});
		var large = CalendarTree.Get(Root(session), "large");

		ListRowText.AssertOneSize(ListRowText.Runs(large, "title"), 2);
	}

	private static async Task WaitForAsync(Func<bool> condition)
	{
		for (var attempt = 0; attempt < 100 && !condition(); attempt++)
		{
			await Task.Delay(20);
		}
	}

	private void Publish(GitHubStatusSummary summary)
	{
		_hub.Publish(GitHubHub.GlobalEntryId, GitHubDemand.Status, new GitHubDemandResult { Data = summary });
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
