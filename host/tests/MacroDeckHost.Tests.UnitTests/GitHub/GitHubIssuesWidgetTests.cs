using System.Globalization;
using System.Net;
using System.Text.Json;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Nodes;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Integrations.GitHub;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.Delegation;
using MacroDeckHost.Tests.UnitTests.Widgets;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubIssuesWidgetTests
{
	private const string WorkId = "6a4c0d2e-0000-0000-0000-000000000021";

	private const string EmptySearchJson = """{"data":{"search":{"issueCount":0,"nodes":[]}}}""";

	private static readonly string _widgetType = GitHubWidgetKeys.Qualified(GitHubIssuesWidget.Id);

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
	public async Task Without_filters_the_widget_asks_for_the_open_issues_assigned_to_the_account()
	{
		_hub.Replace([Connected()]);

		await using var session = await OpenAsync(new { account = WorkId });
		var query = _hub.DemandsFor(WorkId).Single().Params.Query;

		Assert.Multiple(() =>
		{
			Assert.That(query, Does.Contain("is:issue"));
			Assert.That(query, Does.Contain("is:open"));
			Assert.That(query, Does.Contain("assignee:octocat"));
		});
	}

	[Test]
	public async Task Filters_narrow_the_search_to_the_chosen_repositories_and_labels()
	{
		_hub.Replace([Connected()]);

		await using var session = await OpenAsync(new
		{
			account = WorkId,
			repositories = "octocat/hello-world, https://github.com/octocat/spoon-knife",
			labels = "bug, help wanted"
		});
		var query = _hub.DemandsFor(WorkId).Single().Params.Query;

		Assert.Multiple(() =>
		{
			Assert.That(query, Does.Contain("repo:octocat/hello-world"));
			Assert.That(query, Does.Contain("repo:octocat/spoon-knife"));
			Assert.That(query, Does.Contain("label:bug"));
			Assert.That(query, Does.Contain("label:\"help wanted\""));
			Assert.That(query, Does.Not.Contain("assignee:"));
		});
	}

	[Test]
	public async Task While_the_first_result_is_pending_the_widget_says_it_is_loading()
	{
		_hub.Replace([Connected()]);

		await using var session = await OpenAsync(new { account = WorkId });

		Assert.That(CalendarTree.Texts(Root(session)), Does.Contain("Loading…"));
	}

	[Test]
	public async Task Data_shows_the_count_when_small_and_the_issues_when_large()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId });

		Publish(new GitHubDemandResult { Data = Search(12, Issue(7, "Fix login")) });
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("12"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")), Does.Contain("Fix login"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")), Does.Contain("#7"));
			Assert.That(CalendarTree.Find(root, "stale"), Is.Null);
		});
	}

	[Test]
	public async Task No_matching_issues_shows_zero_and_an_empty_message()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId });

		Publish(new GitHubDemandResult { Data = Search(0) });
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("0"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")), Does.Contain("No open issues"));
		});
	}

	[Test]
	public async Task A_failure_without_data_replaces_the_body_with_the_reason()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId });

		Publish(new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.Unreachable) });
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(root), Does.Contain("GitHub cannot be reached right now."));
			Assert.That(CalendarTree.Find(root, "small"), Is.Null);
		});
	}

	[Test]
	public async Task A_failed_refresh_keeps_showing_the_last_issues_and_flags_them_stale()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId });

		Publish(new GitHubDemandResult
		{
			Data = Search(3, Issue(7, "Fix login")),
			Failure = new GitHubFailure(GitHubFailureKind.Unreachable),
			Stale = true
		});
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")), Does.Contain("Fix login"));
			Assert.That(CalendarTree.Find(root, "stale"), Is.Not.Null);
		});
	}

	[Test]
	public async Task Without_any_account_the_widget_explains_how_to_connect_one()
	{
		await using var session = await OpenAsync(new { });

		Assert.That(CalendarTree.Texts(Root(session)),
			Does.Contain("Connect a GitHub account in Integrations to use this widget."));
	}

	[Test]
	public async Task The_sample_renders_without_any_account()
	{
		await using var session = await OpenAsync(new { }, true);

		Assert.That(CalendarTree.Texts(Root(session)), Does.Contain("12"));
	}

	[Test]
	public async Task The_token_never_reaches_the_widget_or_its_configuration()
	{
		const string token = "ghp_never_in_the_tree_0123456789";
		var context = new FakeGitHubContext();
		context.AddEntry("Work", "work", token);
		var http = new GitHubHttpHandler
		{
			Respond = request => GitHubHttpHandler.Json(HttpStatusCode.OK,
				request.Path == "/user" ? GitHubTestClients.ViewerJson : EmptySearchJson)
		};
		var integration = new GitHubIntegration(settings => GitHubTestClients.Client(http, token: settings.Token),
			() => new GitHubStatusClient(new HttpClient(http), TimeSpan.FromSeconds(5)),
			new FakeTimeProvider());
		await integration.InitializeAsync(context);
		try
		{
			await using var widget = await integration.CreateSessionAsync(new UiSessionRequest
				{
					Surface = CalendarWidgetHarness.WidgetSurface(_widgetType, new { }),
					UiModelVersion = 1
				},
				CancellationToken.None);
			await using var config = await integration.CreateSessionAsync(new UiSessionRequest
				{
					Surface = CalendarWidgetHarness.ConfigSurface(_widgetType, new { }),
					UiModelVersion = 1
				},
				CancellationToken.None);

			Assert.Multiple(() =>
			{
				Assert.That(JsonSerializer.Serialize(widget!.BuildTree()), Does.Not.Contain(token));
				Assert.That(JsonSerializer.Serialize(config!.BuildTree()), Does.Not.Contain(token));
			});
		}
		finally
		{
			await integration.ShutdownAsync();
			integration.Dispose();
		}
	}

	[Test]
	public async Task Every_issue_in_the_list_shows_its_title_at_the_same_size()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId });

		Publish(new GitHubDemandResult
		{
			Data = Search(4,
				Issue(1, "Bug"),
				Issue(2, "The deck stays blank after the phone wakes up from a long sleep"),
				Issue(3, "Docs"),
				Issue(4, "Widgets with long titles draw them smaller than their short neighbours"))
		});
		var large = CalendarTree.Get(Root(session), "large");

		ListRowText.AssertOneSize(ListRowText.Runs(large, "title"), 2);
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

	private static GitHubIssueSearch Search(long total, params GitHubIssueItem[] items)
	{
		return new GitHubIssueSearch(total, GitHubList.From(items));
	}

	private static GitHubIssueItem Issue(long number, string title)
	{
		return new GitHubIssueItem
		{
			Id = "I_" + number.ToString(CultureInfo.InvariantCulture),
			Number = number,
			Title = title,
			Url = "https://github.com/octocat/hello-world/issues/" + number.ToString(CultureInfo.InvariantCulture),
			Repository = "octocat/hello-world"
		};
	}

	private void Publish(GitHubDemandResult result)
	{
		_hub.Publish(WorkId, _hub.DemandsFor(WorkId).Single(), result);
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
