using System.Net;
using System.Text.Json;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Model.Nodes;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Integrations.GitHub;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubTrafficWidgetTests
{
	private const string WorkId = "6a4c0d2e-0000-0000-0000-000000000034";

	private const string Repository = "octocat/hello-world";

	private static readonly string _widgetType = GitHubWidgetKeys.Qualified(GitHubTrafficWidget.Id);

	private static readonly GitHubDemand _views
		= GitHubDemand.ForRepository(GitHubDemandKind.TrafficViews, Repository);

	private static readonly GitHubDemand _clones
		= GitHubDemand.ForRepository(GitHubDemandKind.TrafficClones, Repository);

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
	public async Task The_widget_reads_views_and_clones_of_the_repository()
	{
		_hub.Replace([Connected()]);

		await using var session = await OpenAsync(new
		{
			account = WorkId, repository = "https://github.com/octocat/hello-world"
		});

		Assert.That(_hub.DemandsFor(WorkId), Is.EquivalentTo(new[] { _views, _clones }));
	}

	[Test]
	public async Task Small_shows_the_views_and_large_adds_clones_uniques_and_a_daily_chart()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });

		Publish(_views, Traffic((10, 4), (30, 9), (20, 5)));
		Publish(_clones, Traffic((1, 1), (3, 2), (0, 0)));
		var root = Root(session);
		var large = CalendarTree.Get(root, "large");
		var chart = CalendarTree.Get(CalendarTree.Get(root, "chartLarge"), "chart");
		var points = chart.Properties[UiComponentProperties.Points];

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Text(CalendarTree.Get(CalendarTree.Get(root, "small"), "value")),
				Is.EqualTo("60"));
			Assert.That(CalendarTree.Texts(large), Does.Contain("4"));
			Assert.That(CalendarTree.Texts(large), Does.Contain("18 unique visitors"));
			Assert.That(CalendarTree.Texts(large), Does.Contain("3 unique cloners"));
			Assert.That(points.Deserialize<double[]>(), Is.EqualTo(new[] { 1d / 3, 1d, 2d / 3 }).Within(1e-9));
			Assert.That(CalendarTree.Flatten(CalendarTree.Get(root, "content")), Does.Not.Contain(chart));
		});
	}

	[Test]
	public async Task The_full_tile_chart_is_drawn_only_with_a_body_that_leaves_room_for_it()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });

		Publish(_views, Traffic((10, 4), (30, 9)));
		Publish(_clones, Traffic((1, 1), (3, 2)));
		var root = Root(session);

		await Assert.MultipleAsync(() =>
		{
			Assert.That(CalendarTree.Find(CalendarTree.Get(root, "largeTile"), "large"), Is.Not.Null);
			Assert.That(CalendarTree.Find(CalendarTree.Get(root, "largeTile"), "chartLarge"), Is.Not.Null);
			Assert.That(CalendarTree.Find(CalendarTree.Get(root, "tallTile"), "tall"), Is.Not.Null);
			Assert.That(CalendarTree.Find(CalendarTree.Get(root, "tallTile"), "chartTall"), Is.Not.Null);
			Assert.That(CalendarTree.Find(CalendarTree.Get(root, "smallTile"), "chart"), Is.Null);
			Assert.That(CalendarTree.Find(CalendarTree.Get(root, "wideTile"), "chart"), Is.Null);
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task The_chart_can_show_unique_cloners_instead()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new
		{
			account = WorkId, repository = Repository, chart = GitHubTrafficOptions.UniqueClonesChart
		});

		Publish(_views, Traffic((10, 4), (30, 9)));
		Publish(_clones, Traffic((5, 1), (6, 4)));
		var points = CalendarTree.Get(CalendarTree.Get(Root(session), "chartLarge"), "chart")
			.Properties[UiComponentProperties.Points];

		Assert.That(points.Deserialize<double[]>(), Is.EqualTo(new[] { 0.25, 1d }).Within(1e-9));
	}

	[Test]
	public async Task A_quiet_repository_shows_zero_and_draws_no_chart()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });

		Publish(_views, Traffic());
		Publish(_clones, Traffic());
		var root = Root(session);
		var chart = CalendarTree.Get(CalendarTree.Get(root, "chartLarge"), "chart");

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Text(CalendarTree.Get(CalendarTree.Get(root, "small"), "value")),
				Is.EqualTo("0"));
			Assert.That(chart.Properties.TryGetValue(UiComponentProperties.Points, out var points)
					? points.GetArrayLength()
					: 0,
				Is.Zero);
		});
	}

	[Test]
	public async Task Without_push_access_GitHub_refuses_and_the_widget_shows_the_missing_permission()
	{
		var http = new GitHubHttpHandler
		{
			Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.Forbidden,
				"""{"message":"Must have push access to repository"}""")
		};
		var refusal = await Assert.ThrowsAsync<GitHubException>(() => GitHubDemandFetcher.FetchAsync(
			GitHubTestClients.Client(http),
			_views,
			"octocat",
			DateTimeOffset.UtcNow,
			CancellationToken.None));
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, repository = Repository });

		_hub.Publish(WorkId, _views, new GitHubDemandResult { Failure = new GitHubFailure(refusal!.Kind) });
		Publish(_clones, Traffic((1, 1)));
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(refusal.Kind, Is.EqualTo(GitHubFailureKind.MissingPermission));
			Assert.That(CalendarTree.Texts(root),
				Does.Contain(
					"The token does not have permission for this. Allow the missing access in the integration settings."));
			Assert.That(CalendarTree.Find(root, "small"), Is.Null);
		});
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

		Assert.That(CalendarTree.Texts(Root(session)), Does.Contain("Views"));
	}

	private static GitHubTraffic Traffic(params (long Count, long Uniques)[] days)
	{
		var start = new DateOnly(2026, 6, 1);
		var list = days.Select((day, index) => new GitHubTrafficDay(start.AddDays(index), day.Count, day.Uniques))
			.ToList();
		return new GitHubTraffic(list.Sum(day => day.Count), list.Sum(day => day.Uniques), GitHubList.From(list));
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

	private void Publish(GitHubDemand demand, GitHubTraffic traffic)
	{
		_hub.Publish(WorkId, demand, new GitHubDemandResult { Data = traffic });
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
