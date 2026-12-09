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
internal sealed class GitHubSecurityAlertsWidgetTests
{
	private const string WorkId = "6a4c0d2e-0000-0000-0000-000000000035";

	private const string Repository = "octocat/hello-world";

	private const string MissingPermission
		= "The token does not have permission for this. Allow the missing access in the integration settings.";

	private static readonly string _widgetType = GitHubWidgetKeys.Qualified(GitHubSecurityAlertsWidget.Id);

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
	public async Task Each_chosen_alert_type_of_each_repository_is_asked_for()
	{
		var all = await OpenAsync(new { account = WorkId, repositories = Repository });
		var everything = _hub.DemandsFor(WorkId).Select(demand => demand.Kind).ToList();
		await all.DisposeAsync();

		await using var some = await OpenAsync(new
		{
			account = WorkId, repositories = Repository, types = new[] { "secretScanning" }
		});

		Assert.Multiple(() =>
		{
			Assert.That(everything,
				Is.EquivalentTo(new[]
				{
					GitHubDemandKind.DependabotAlerts,
					GitHubDemandKind.CodeScanningAlerts,
					GitHubDemandKind.SecretScanningAlerts
				}));
			Assert.That(_hub.DemandsFor(WorkId).Single().Kind, Is.EqualTo(GitHubDemandKind.SecretScanningAlerts));
		});
	}

	[Test]
	public async Task Alerts_are_counted_per_severity_and_listed_most_severe_first()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = Repository });
		Publish(GitHubDemandKind.DependabotAlerts,
			Alert(1, "dependabot", "medium", "Regular expression denial of service"),
			Alert(2, "dependabot", "critical", "Prototype pollution"));
		Publish(GitHubDemandKind.CodeScanningAlerts, Alert(3, "code-scanning", "error", "SQL injection"));
		Publish(GitHubDemandKind.SecretScanningAlerts,
			Alert(4, "secret-scanning", null, "GitHub Personal Access Token"));
		var root = Root(session);
		var large = CalendarTree.Get(root, "large");
		string[] order = ["Prototype pollution", "SQL injection", "Regular expression denial of service"];

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("4"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(large, "critical")),
				Is.EqualTo(new[] { "1", "Critical" }));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(large, "high")), Is.EqualTo(new[] { "1", "High" }));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(large, "medium")), Is.EqualTo(new[] { "1", "Medium" }));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(large, "low")), Is.EqualTo(new[] { "0", "Low" }));
			Assert.That(CalendarTree.Texts(large).Where(order.Contains), Is.EqualTo(order));
			Assert.That(CalendarTree.Texts(large), Does.Contain("Dependabot · octocat/hello-world"));
		});
	}

	[TestCase(1, 2)]
	[TestCase(1, 3)]
	public async Task A_one_cell_wide_tile_shows_four_counts_as_two_rows_of_two(int columns, int rows)
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = Repository });
		Publish(GitHubDemandKind.DependabotAlerts,
			Alert(1, "dependabot", "critical", "Prototype pollution"),
			Alert(2, "dependabot", "medium", "Regular expression denial of service"));
		Publish(GitHubDemandKind.CodeScanningAlerts);
		Publish(GitHubDemandKind.SecretScanningAlerts);
		var counts = CalendarTree.Get(Drawn(Root(session), columns, rows), "counts");
		string[][] expected = [["1", "Critical", "0", "High"], ["1", "Medium", "0", "Low"]];

		Assert.Multiple(() =>
		{
			Assert.That(Rows(counts), Is.EqualTo(expected));
			Assert.That(Justify(counts.Children[1]), Is.EqualTo(UiComponentJustify.SpaceBetween));
			Assert.That(CalendarTree.IsPressable(counts), Is.True);
			Assert.That(Labels(counts).Select(MayShrink), Is.All.True);
		});
	}

	[Test]
	public async Task A_one_cell_wide_tile_centres_the_third_count_under_the_first_two()
	{
		await using var session = await OpenAsync(new
		{
			account = WorkId,
			repositories = Repository,
			types = "dependabot",
			severities = new[] { "critical", "high", "low" }
		});
		Publish(GitHubDemandKind.DependabotAlerts, Alert(1, "dependabot", "low", "Minor issue"));
		var counts = CalendarTree.Get(Drawn(Root(session), 1, 2), "counts");
		string[][] expected = [["0", "Critical", "0", "High"], ["1", "Low"]];

		Assert.Multiple(() =>
		{
			Assert.That(Rows(counts), Is.EqualTo(expected));
			Assert.That(Justify(counts.Children[1]), Is.EqualTo(UiComponentJustify.Center));
		});
	}

	[TestCase("critical", "high")]
	[TestCase("critical")]
	public async Task A_one_cell_wide_tile_keeps_one_or_two_counts_in_one_row(params string[] severities)
	{
		await using var session = await OpenAsync(new
		{
			account = WorkId, repositories = Repository, types = "dependabot", severities
		});
		Publish(GitHubDemandKind.DependabotAlerts, Alert(1, "dependabot", "critical", "Prototype pollution"));
		var counts = CalendarTree.Get(Drawn(Root(session), 1, 2), "counts");
		string[] both = ["1", "Critical", "0", "High"];
		string[][] expected = [both[..(severities.Length * 2)]];

		Assert.Multiple(() =>
		{
			Assert.That(Rows(counts), Is.EqualTo(expected));
			Assert.That(Justify(counts), Is.EqualTo(UiComponentJustify.SpaceBetween));
		});
	}

	[TestCase(2, 1)]
	[TestCase(2, 2)]
	[TestCase(2, 3)]
	[TestCase(3, 2)]
	public async Task Tiles_two_or_more_cells_wide_keep_all_four_counts_in_one_row(int columns, int rows)
	{
		await using var session = await OpenAsync(new
		{
			account = WorkId, repositories = Repository, types = "dependabot"
		});
		Publish(GitHubDemandKind.DependabotAlerts, Alert(1, "dependabot", "critical", "Prototype pollution"));
		var counts = CalendarTree.Get(Drawn(Root(session), columns, rows), "counts");
		string[][] expected = [["1", "Critical", "0", "High", "0", "Medium", "0", "Low"]];

		Assert.Multiple(() =>
		{
			Assert.That(Rows(counts), Is.EqualTo(expected));
			Assert.That(Labels(counts).Select(MayShrink), Is.All.False);
		});
	}

	[Test]
	public async Task A_single_count_in_a_wide_tile_stays_where_it_was()
	{
		await using var session = await OpenAsync(new
		{
			account = WorkId, repositories = Repository, types = "dependabot", severities = new[] { "critical" }
		});
		Publish(GitHubDemandKind.DependabotAlerts, Alert(1, "dependabot", "critical", "Prototype pollution"));

		Assert.That(Justify(CalendarTree.Get(Drawn(Root(session), 2, 2), "counts")),
			Is.EqualTo(UiComponentJustify.SpaceBetween));
	}

	[Test]
	public async Task A_forbidden_alert_type_is_explained_inline_while_the_other_types_still_show()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = Repository });
		Publish(GitHubDemandKind.DependabotAlerts, Alert(2, "dependabot", "high", "Prototype pollution"));
		_hub.Publish(WorkId,
			Demand(GitHubDemandKind.CodeScanningAlerts),
			new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.MissingPermission) });
		Publish(GitHubDemandKind.SecretScanningAlerts);
		var root = Root(session);
		var large = CalendarTree.Texts(CalendarTree.Get(root, "large"));

		Assert.Multiple(() =>
		{
			Assert.That(large, Does.Contain("Prototype pollution"));
			Assert.That(large, Does.Contain("Code scanning is unavailable for octocat/hello-world"));
			Assert.That(large, Does.Contain(MissingPermission));
			Assert.That(CalendarTree.Find(root, "notice"), Is.Null);
		});
	}

	[Test]
	public async Task When_every_alert_type_is_forbidden_the_body_gives_the_reason()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = Repository });
		foreach (var demand in _hub.DemandsFor(WorkId))
		{
			_hub.Publish(WorkId,
				demand,
				new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.MissingPermission) });
		}

		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(root), Does.Contain(MissingPermission));
			Assert.That(CalendarTree.Find(root, "large"), Is.Null);
		});
	}

	[Test]
	public async Task The_severity_filter_leaves_out_other_severities()
	{
		await using var session = await OpenAsync(new
		{
			account = WorkId, repositories = Repository, types = "dependabot", severities = "critical"
		});
		Publish(GitHubDemandKind.DependabotAlerts,
			Alert(1, "dependabot", "low", "Minor issue"),
			Alert(2, "dependabot", "critical", "Prototype pollution"));
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("1"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")), Does.Not.Contain("Minor issue"));
			Assert.That(CalendarTree.Find(CalendarTree.Get(root, "large"), "low"), Is.Null);
		});
	}

	[Test]
	public async Task Without_open_alerts_the_widget_shows_zero_and_an_empty_message()
	{
		await using var session = await OpenAsync(new { account = WorkId, repositories = Repository });
		foreach (var demand in _hub.DemandsFor(WorkId))
		{
			_hub.Publish(WorkId, demand, new GitHubDemandResult { Data = GitHubList<GitHubSecurityAlert>.Empty });
		}

		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("0"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")),
				Does.Contain("No open security alerts"));
		});
	}

	[Test]
	public async Task Pressing_an_alert_opens_it_on_GitHub()
	{
		await using var session = await OpenAsync(new
		{
			account = WorkId, repositories = Repository, types = "dependabot"
		});
		Publish(GitHubDemandKind.DependabotAlerts, Alert(7, "dependabot", "high", "Prototype pollution"));

		CalendarTree.Press(session,
			GitHubCommitsWidgetTests.Row(CalendarTree.Get(Root(session), "large"), "Prototype pollution"));

		await CalendarTree.WaitForAsync(() => !_browser.Opened.IsEmpty, "The alert was not opened.");
		Assert.That(_browser.Opened.Single().AbsoluteUri,
			Is.EqualTo("https://github.com/octocat/hello-world/security/dependabot/7"));
	}

	[Test]
	public async Task The_sample_renders_without_any_account()
	{
		await using var session = await OpenAsync(new { }, true);

		Assert.That(CalendarTree.Texts(CalendarTree.Get(Root(session), "small")), Does.Contain("3"));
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

	private static GitHubSecurityAlert Alert(long number, string tool, string? severity, string summary)
	{
		return new GitHubSecurityAlert
		{
			Number = number,
			Tool = tool,
			Severity = severity,
			Summary = summary,
			Url = "https://github.com/" + Repository + "/security/" + tool + "/" + number,
			CreatedAt = DateTimeOffset.UtcNow.AddDays(-number)
		};
	}

	private GitHubDemand Demand(GitHubDemandKind kind)
	{
		return _hub.DemandsFor(WorkId).Single(demand => demand.Kind == kind);
	}

	private void Publish(GitHubDemandKind kind, params GitHubSecurityAlert[] alerts)
	{
		_hub.Publish(WorkId, Demand(kind), new GitHubDemandResult { Data = GitHubList.From(alerts) });
	}

	private static UiNode Drawn(UiNode root, int columns, int rows)
	{
		var tiers = CalendarTree.Get(root, "alerts");
		var index = UiResponsiveSelection.SelectChild(tiers.Properties[UiComponentProperties.Variants],
			tiers.Children.Count,
			columns - 0.2,
			rows - 0.4);

		return tiers.Children[index];
	}

	private static string[][] Rows(UiNode counts)
	{
		var single = counts.Children.All(child
			=> child.Children.Any(part => part.Id.EndsWith(".value", StringComparison.Ordinal)));
		return single
			? [[.. CalendarTree.Texts(counts)]]
			: [.. counts.Children.Select(row => CalendarTree.Texts(row).ToArray())];
	}

	private static IEnumerable<UiNode> Labels(UiNode counts)
	{
		return CalendarTree.Flatten(counts).Where(node => node.Id.EndsWith(".label", StringComparison.Ordinal));
	}

	private static bool MayShrink(UiNode label)
	{
		return label.Properties.ContainsKey(UiComponentProperties.MinSize);
	}

	private static string? Justify(UiNode node)
	{
		return node.Properties.TryGetValue(UiComponentProperties.Justify, out var justify)
			? justify.GetString()
			: null;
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
