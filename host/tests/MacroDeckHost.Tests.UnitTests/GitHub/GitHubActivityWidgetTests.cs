using System.Collections.Concurrent;
using System.Text.Json;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Model.Nodes;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Integrations.GitHub;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Variables;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.Delegation;
using MacroDeckHost.Tests.UnitTests.Jira;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubActivityWidgetTests
{
	private static readonly DateOnly _today = new(2026, 1, 10);

	private GitHubWidgetBench _bench = null!;

	[SetUp]
	public void SetUp()
	{
		var time = new FakeTimeProvider { Now = new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero) };
		time.Zone = TimeZoneInfo.Utc;
		_bench = new GitHubWidgetBench([new GitHubActivityWidget(time)]);
	}

	[Test]
	public async Task By_default_the_widget_asks_for_a_year_of_the_account_own_contributions()
	{
		await using var session = await OpenAsync();
		var demand = _bench.Demand();

		Assert.Multiple(() =>
		{
			Assert.That(demand.Kind, Is.EqualTo(GitHubDemandKind.Contributions));
			Assert.That(demand.Params.Login, Is.Null);
			Assert.That(demand.Params.Days, Is.EqualTo(365));
			Assert.That(demand, Is.EqualTo(GitHubVariables.Contributions));
		});
	}

	[Test]
	public async Task A_chosen_user_and_range_narrow_the_contributions_demand()
	{
		await using var session = await OpenAsync(new
		{
			account = GitHubWidgetBench.WorkId,
			user = "@mona",
			range = "3m"
		});
		var demand = _bench.Demand();

		Assert.Multiple(() =>
		{
			Assert.That(demand.Params.Login, Is.EqualTo("mona"));
			Assert.That(demand.Params.Days, Is.InRange(84, 98));
		});
	}

	[Test]
	public void A_day_without_contributions_today_does_not_break_the_running_streak()
	{
		var stats = GitHubActivityCalendar.Compute(Calendar(), _today);

		Assert.Multiple(() =>
		{
			Assert.That(stats.Today, Is.Zero);
			Assert.That(stats.CurrentStreak, Is.EqualTo(3));
			Assert.That(stats.LongestStreak, Is.EqualTo(5));
			Assert.That(stats.Total, Is.EqualTo(19));
		});
	}

	[Test]
	public void Contributions_today_extend_the_current_streak()
	{
		var stats = GitHubActivityCalendar.Compute(Calendar(), _today.AddDays(-1));

		Assert.Multiple(() =>
		{
			Assert.That(stats.Today, Is.EqualTo(5));
			Assert.That(stats.CurrentStreak, Is.EqualTo(3));
		});
	}

	[Test]
	public void A_quiet_yesterday_ends_the_current_streak()
	{
		var stats = GitHubActivityCalendar.Compute(Calendar(), _today.AddDays(1));

		Assert.Multiple(() =>
		{
			Assert.That(stats.Today, Is.Zero);
			Assert.That(stats.CurrentStreak, Is.Zero);
			Assert.That(stats.LongestStreak, Is.EqualTo(5));
		});
	}

	[Test]
	public async Task Data_shows_today_and_the_streak_when_small_and_the_heatmap_with_totals_when_large()
	{
		await using var session = await OpenAsync();

		_bench.Publish(_bench.Demand(), Calendar());
		var root = GitHubWidgetBench.Root(session);
		var large = CalendarTree.Get(root, "large");

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("0"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("3-day streak"));
			Assert.That(CalendarTree.Texts(large), Does.Contain("19"));
			Assert.That(CalendarTree.Texts(large), Does.Contain("Longest streak"));
			Assert.That(CalendarTree.Get(large, "heat").Children, Has.Count.EqualTo(53 * 7));
		});
	}

	[TestCase("1m", 5)]
	[TestCase("1y", 53)]
	public async Task The_heatmap_keeps_its_day_cells_square_whatever_the_widget_shape(string range, int weeks)
	{
		await using var session = await OpenAsync(new { account = GitHubWidgetBench.WorkId, range });

		_bench.Publish(_bench.Demand(), Calendar());
		var large = CalendarTree.Get(GitHubWidgetBench.Root(session), "large");
		var frame = CalendarTree.Flatten(large)
			.Single(node => node.Children.Any(child => child.Id.EndsWith(".heat", StringComparison.Ordinal)));

		Assert.That(frame.Properties["frame"].GetProperty("aspectRatio").GetDouble(),
			Is.EqualTo(weeks / 7d).Within(1e-9));
	}

	[Test]
	public async Task The_newest_heatmap_column_ends_on_today_in_the_accent_colour()
	{
		await using var session = await OpenAsync(new
		{
			account = GitHubWidgetBench.WorkId,
			range = "1m",
			accentColor = "#112233"
		});

		_bench.Publish(_bench.Demand(), Calendar());
		var cells = CalendarTree.Get(CalendarTree.Get(GitHubWidgetBench.Root(session), "large"), "heat").Children;
		const int weeks = 5;

		Assert.Multiple(() =>
		{
			Assert.That(Color(cells[(int)DayOfWeek.Friday * weeks + weeks - 1]), Does.StartWith("#112233"));
			Assert.That(Color(cells[(int)DayOfWeek.Tuesday * weeks + weeks - 1]), Does.Not.StartWith("#112233"));
		});
	}

	[Test]
	public async Task No_contributions_show_zero_everywhere()
	{
		await using var session = await OpenAsync();

		_bench.Publish(_bench.Demand(), new GitHubContributions(0, GitHubList<GitHubContributionDay>.Empty));
		var root = GitHubWidgetBench.Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("0-day streak"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")), Has.Some.EqualTo("0"));
		});
	}

	[Test]
	public async Task A_failure_without_data_replaces_the_body_with_the_reason()
	{
		await using var session = await OpenAsync();

		_bench.Fail(_bench.Demand(), GitHubFailureKind.NotFound);
		var root = GitHubWidgetBench.Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Find(root, "small"), Is.Null);
			Assert.That(CalendarTree.Find(root, "message"), Is.Not.Null);
		});
	}

	[Test]
	public async Task A_full_year_heatmap_stays_within_the_protocol_tree_limits()
	{
		await using var session = await OpenAsync();

		_bench.Publish(_bench.Demand(), Calendar());
		var root = GitHubWidgetBench.Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Flatten(root).Count(), Is.LessThan(ProtocolLimits.MaxUiNodesPerTree));
			Assert.That(JsonSerializer.SerializeToUtf8Bytes(session.BuildTree()).Length,
				Is.LessThan(ProtocolLimits.MaxUiTreeBytes));
		});
	}

	[Test]
	public async Task The_sample_renders_without_any_account()
	{
		await using var session = await OpenAsync(new { }, true);

		Assert.That(CalendarTree.Find(GitHubWidgetBench.Root(session), "heat"), Is.Not.Null);
	}

	private Task<IUiSession> OpenAsync(object? data = null, bool sample = false)
	{
		return _bench.OpenAsync(GitHubActivityWidget.Id, data ?? new { account = GitHubWidgetBench.WorkId }, sample);
	}

	private static GitHubContributions Calendar()
	{
		int[] counts = [2, 1, 4, 1, 3, 0, 1, 2, 5, 0];
		var days = counts.Select((count, index) => new GitHubContributionDay(new DateOnly(2026, 1, 1 + index),
			count,
			count == 0 ? 0 : Math.Min(4, count),
			null));
		return new GitHubContributions(counts.Sum(), GitHubList.From(days));
	}

	private static string? Color(UiNode node)
	{
		return node.Properties.TryGetValue(UiComponentProperties.Color, out var value) ? value.GetString() : null;
	}
}

internal sealed class GitHubWidgetBench
{
	public const string WorkId = "6a4c0d2e-0000-0000-0000-000000000031";

	public GitHubWidgetBench(IReadOnlyList<IGitHubWidgetDefinition>? definitions = null)
	{
		var resources = new BuiltInUiResources(GitHubIntegration.IntegrationId,
			new UiResourceStore(),
			typeof(GitHubIntegration));
		Hub.UseBrowser(Browser);
		Hub.Replace([Connected()]);
		Provider = new GitHubUiProvider(Hub,
			() => resources,
			_ => GitHubTestClients.Client(Http),
			(entryId, demand) => Refreshes.Enqueue((entryId, demand)),
			definitions);
	}

	public GitHubHub Hub { get; } = new();

	public FakeHostBrowser Browser { get; } = new();

	public GitHubHttpHandler Http { get; } = new();

	public ConcurrentQueue<(string EntryId, GitHubDemand? Demand)> Refreshes { get; } = new();

	public GitHubUiProvider Provider { get; }

	public static GitHubAccountSnapshot Connected()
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

	public static UiNode Root(IUiSession session)
	{
		return session.BuildTree().Root;
	}

	public static void PressIn(IUiSession session, string key)
	{
		var scope = CalendarTree.Get(Root(session), key);
		CalendarTree.Press(session, CalendarTree.Flatten(scope).First(CalendarTree.IsPressable));
	}

	public GitHubDemand Demand()
	{
		return Hub.DemandsFor(WorkId).Single();
	}

	public void Publish(GitHubDemand demand, object data)
	{
		Hub.Publish(WorkId, demand, new GitHubDemandResult { Data = data });
	}

	public void Fail(GitHubDemand demand, GitHubFailureKind kind)
	{
		Hub.Publish(WorkId, demand, new GitHubDemandResult { Failure = new GitHubFailure(kind) });
	}

	public async Task<IUiSession> OpenAsync(string localId, object data, bool sample = false)
	{
		return (await Provider.CreateSessionAsync(new UiSessionRequest
			{
				Surface = CalendarWidgetHarness.WidgetSurface(GitHubWidgetKeys.Qualified(localId), data, sample),
				UiModelVersion = 1
			},
			CancellationToken.None))!;
	}
}
