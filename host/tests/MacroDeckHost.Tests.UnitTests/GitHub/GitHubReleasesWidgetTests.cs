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
using MacroDeckHost.Tests.UnitTests.Jira;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubReleasesWidgetTests
{
	private const string WorkId = "6a4c0d2e-0000-0000-0000-000000000033";

	private const string First = "octocat/hello-world";

	private const string Second = "octocat/spoon-knife";

	private const string MissingPermission
		= "The token does not have permission for this. Allow the missing access in the integration settings.";

	private static readonly string _widgetType = GitHubWidgetKeys.Qualified(GitHubReleasesWidget.Id);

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
	public async Task Without_pre_releases_each_repository_asks_for_its_latest_release()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = First + ", " + Second });
		var demands = _hub.DemandsFor(WorkId);

		Assert.Multiple(() =>
		{
			Assert.That(demands.Select(demand => demand.Kind), Is.All.EqualTo(GitHubDemandKind.LatestRelease));
			Assert.That(demands.Select(demand => demand.Params.Repository),
				Is.EquivalentTo(new[] { First, Second }));
		});
	}

	[Test]
	public async Task With_pre_releases_the_newest_published_release_is_shown_even_when_it_is_a_pre_release()
	{
		await using var session = await OpenAsync(new
		{
			account = WorkId, repositories = First, includePrereleases = true
		});
		var demand = _hub.DemandsFor(WorkId).Single();
		var now = DateTimeOffset.UtcNow;

		_hub.Publish(WorkId,
			demand,
			Result(GitHubList.From([
				Release(3, "v3.0.0-draft", now) with { Draft = true },
				Release(2, "v2.1.0-rc.1", now.AddDays(-1)) with { Prerelease = true },
				Release(1, "v2.0.0", now.AddDays(-5))
			])));
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(demand.Kind, Is.EqualTo(GitHubDemandKind.Releases));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("v2.1.0-rc.1"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")),
				Does.Contain("v2.1.0-rc.1 (pre-release)"));
			Assert.That(CalendarTree.Texts(root), Does.Not.Contain("v3.0.0-draft"));
		});
	}

	[Test]
	public async Task Data_shows_the_newest_version_when_small_and_every_repository_when_large()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = First + ", " + Second });
		var now = DateTimeOffset.UtcNow;
		Publish(First, Release(1, "v1.0.0", now.AddDays(-10)));
		Publish(Second, Release(2, "v4.2.0", now.AddDays(-2)));
		var root = Root(session);
		var large = CalendarTree.Texts(CalendarTree.Get(root, "large"));

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("v4.2.0"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")),
				Does.Contain("octocat/spoon-knife · 2 days ago"));
			Assert.That(large.Where(text => text.StartsWith('v')), Is.EqualTo(new[] { "v4.2.0", "v1.0.0" }));
			Assert.That(large, Does.Contain("octocat/hello-world · 1500 downloads"));
		});
	}

	[Test]
	public async Task The_age_of_each_release_keeps_room_of_its_own_beside_the_title_where_the_tile_is_wide_enough()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = First + ", " + Second });
		var now = DateTimeOffset.UtcNow;
		Publish(First, Release(1, "v1.0.0", now.AddDays(-10)));
		Publish(Second, Release(2, "v4.2.0", now.AddDays(-2)));
		var root = Root(session);
		var times = Times(CalendarTree.Get(root, "large"));

		Assert.Multiple(() =>
		{
			Assert.That(times.Select(node => CalendarTree.Text(node)),
				Is.EquivalentTo(new[] { "2 days ago", "10 days ago" }));
			Assert.That(times.All(node => node.Properties.ContainsKey(UiComponentProperties.MainSize)), Is.True);
			Assert.That(Times(CalendarTree.Get(root, "tall")), Is.Empty);
		});
	}

	private static List<UiNode> Times(UiNode tier)
	{
		return
		[
			.. CalendarTree.Flatten(tier).Where(node => node.Id.EndsWith(".time", StringComparison.Ordinal))
		];
	}

	[Test]
	public async Task A_repository_without_releases_says_so_next_to_the_others()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = First + ", " + Second });
		Publish(First, null);
		Publish(Second, Release(2, "v4.2.0", DateTimeOffset.UtcNow));
		var large = CalendarTree.Texts(CalendarTree.Get(Root(session), "large"));

		Assert.Multiple(() =>
		{
			Assert.That(large, Does.Contain("No release yet"));
			Assert.That(large, Does.Contain("v4.2.0"));
		});
	}

	[Test]
	public async Task When_every_repository_fails_the_body_gives_the_reason()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = First });
		_hub.Publish(WorkId,
			_hub.DemandsFor(WorkId).Single(),
			new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.MissingPermission) });

		Assert.That(CalendarTree.Texts(Root(session)), Does.Contain(MissingPermission));
	}

	[Test]
	public async Task Pressing_a_release_opens_it_on_GitHub()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = First });
		Publish(First, Release(1, "v1.0.0", DateTimeOffset.UtcNow));

		CalendarTree.Press(session, GitHubCommitsWidgetTests.Row(CalendarTree.Get(Root(session), "large"), "v1.0.0"));

		await CalendarTree.WaitForAsync(() => !_browser.Opened.IsEmpty, "The release was not opened.");
		Assert.That(_browser.Opened.Single().AbsoluteUri,
			Is.EqualTo("https://github.com/octocat/hello-world/releases/tag/v1.0.0"));
	}

	[Test]
	public async Task The_sample_renders_without_any_account()
	{
		await using var session = await OpenAsync(new { }, true);

		Assert.That(CalendarTree.Texts(CalendarTree.Get(Root(session), "small")), Does.Contain("v2.4.0"));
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

	private static GitHubRelease Release(long id, string tag, DateTimeOffset published)
	{
		return new GitHubRelease
		{
			Id = id,
			TagName = tag,
			Url = "https://github.com/octocat/hello-world/releases/tag/" + tag,
			PublishedAt = published,
			Assets =
			[
				new GitHubReleaseAsset("app.zip", 1000, 1, null),
				new GitHubReleaseAsset("app.tar.gz", 500, 1, null)
			]
		};
	}

	private static GitHubDemandResult Result(object data)
	{
		return new GitHubDemandResult { Data = data };
	}

	private void Publish(string repository, GitHubRelease? release)
	{
		_hub.Publish(WorkId,
			_hub.DemandsFor(WorkId).Single(demand => demand.Params.Repository == repository),
			Result(new GitHubLatestRelease(release)));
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
