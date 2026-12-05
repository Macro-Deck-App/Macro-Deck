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
internal sealed class GitHubDeploymentsWidgetTests
{
	private const string WorkId = "6a4c0d2e-0000-0000-0000-000000000034";

	private const string Repository = "octocat/hello-world";

	private static readonly string _widgetType = GitHubWidgetKeys.Qualified(GitHubDeploymentsWidget.Id);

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
	public async Task The_environment_filter_narrows_the_deployments_asked_for()
	{
		await using var session = await OpenAsync(new
		{
			account = WorkId, repository = Repository, environment = "production"
		});
		var demand = _hub.DemandsFor(WorkId).Single();

		Assert.Multiple(() =>
		{
			Assert.That(demand.Kind, Is.EqualTo(GitHubDemandKind.Deployments));
			Assert.That(demand.Params.Repository, Is.EqualTo(Repository));
			Assert.That(demand.Params.Environment, Is.EqualTo("production"));
		});
	}

	[Test]
	public async Task Each_environment_shows_its_latest_deployment_and_status()
	{
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });
		var now = DateTimeOffset.UtcNow;
		Publish(Deployment(1, "production", "failure", now.AddHours(-6)),
			Deployment(3, "production", "success", now.AddHours(-1)),
			Deployment(2, "staging", "in_progress", now.AddMinutes(-3)));
		var root = Root(session);
		var large = CalendarTree.Texts(CalendarTree.Get(root, "large"));

		Assert.Multiple(() =>
		{
			Assert.That(large.Where(text => text.Contains(':', StringComparison.Ordinal)),
				Is.EqualTo(new[] { "staging: In progress", "production: Deployed" }));
			Assert.That(large, Does.Contain("main · 8f3c2a1 · monalisa"));
			Assert.That(large, Does.Contain("1 hour ago"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("In progress"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("staging"));
		});
	}

	[Test]
	public async Task Pressing_an_environment_opens_its_status_link_when_GitHub_has_one()
	{
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });
		Publish(Deployment(1, "production", "success", DateTimeOffset.UtcNow, "https://app.example.test/"));

		CalendarTree.Press(session,
			GitHubCommitsWidgetTests.Row(CalendarTree.Get(Root(session), "large"), "production: Deployed"));

		await CalendarTree.WaitForAsync(() => !_browser.Opened.IsEmpty, "The deployment was not opened.");
		Assert.That(_browser.Opened.Single().AbsoluteUri, Is.EqualTo("https://app.example.test/"));
	}

	[Test]
	public async Task Without_a_status_link_pressing_opens_the_repository_deployments()
	{
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });
		Publish(Deployment(1, "production", "success", DateTimeOffset.UtcNow));

		CalendarTree.Press(session,
			GitHubCommitsWidgetTests.Row(CalendarTree.Get(Root(session), "large"), "production: Deployed"));

		await CalendarTree.WaitForAsync(() => !_browser.Opened.IsEmpty, "The deployments were not opened.");
		Assert.That(_browser.Opened.Single().AbsoluteUri,
			Is.EqualTo("https://github.com/octocat/hello-world/deployments"));
	}

	[Test]
	public async Task A_repository_without_deployments_says_so()
	{
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });
		Publish();
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")), Does.Contain("No deployments yet"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("No deployments yet"));
		});
	}

	[Test]
	public async Task A_failure_without_data_replaces_the_body_with_the_reason()
	{
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });
		_hub.Publish(WorkId,
			_hub.DemandsFor(WorkId).Single(),
			new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.Timeout) });
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(root), Does.Contain("GitHub did not respond in time."));
			Assert.That(CalendarTree.Find(root, "large"), Is.Null);
		});
	}

	[Test]
	public async Task The_sample_renders_without_any_account()
	{
		await using var session = await OpenAsync(new { }, true);

		Assert.That(CalendarTree.Texts(CalendarTree.Get(Root(session), "large")),
			Does.Contain("production: Deployed"));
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

	private static GitHubDeployment Deployment(
		long id,
		string environment,
		string state,
		DateTimeOffset at,
		string? url = null)
	{
		return new GitHubDeployment
		{
			Id = id,
			Environment = environment,
			Ref = "main",
			Sha = "8f3c2a1d9e0b",
			Creator = "monalisa",
			CreatedAt = at,
			LatestStatus = new GitHubDeploymentStatus
			{
				Id = id * 10,
				State = state,
				Url = url,
				CreatedAt = at
			}
		};
	}

	private void Publish(params GitHubDeployment[] deployments)
	{
		_hub.Publish(WorkId,
			_hub.DemandsFor(WorkId).Single(),
			new GitHubDemandResult { Data = GitHubList.From(deployments) });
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
