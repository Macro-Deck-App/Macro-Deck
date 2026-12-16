using System.Globalization;
using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Model.Events;
using MacroDeck.Ui.Model.Nodes;
using MacroDeckHost.Application.Devices.Surfaces;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Integrations.Jira;
using MacroDeckHost.Integrations.Jira.Connections;
using MacroDeckHost.Integrations.Jira.State;
using MacroDeckHost.Integrations.Jira.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.Delegation;
using MacroDeckHost.Tests.UnitTests.Widgets;

namespace MacroDeckHost.Tests.UnitTests.Jira;

[TestFixture]
internal sealed class JiraWidgetTests
{
	private static readonly double[] _tileGaps = [0, 0.1];

	private const string WorkId = "6a4c0d2e-0000-0000-0000-000000000011";
	private const string HomeId = "6a4c0d2e-0000-0000-0000-000000000012";

	private static readonly Uri _site = new("https://work.atlassian.net/");

	private JiraHub _hub = null!;
	private FakeHostBrowser _browser = null!;
	private FakeTimeProvider _time = null!;
	private JiraUiProvider _provider = null!;
	private CultureInfo _culture = null!;

	[SetUp]
	public void SetUp()
	{
		_culture = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = new CultureInfo("en-US");
		_hub = new JiraHub();
		_browser = new FakeHostBrowser();
		_hub.UseBrowser(_browser);
		_time = new FakeTimeProvider();
		var resources = new BuiltInUiResources(JiraIntegration.IntegrationId,
			new UiResourceStore(),
			typeof(JiraIntegration));
		_provider = new JiraUiProvider(_hub, () => resources, _time);
	}

	[TearDown]
	public void TearDown()
	{
		CultureInfo.CurrentCulture = _culture;
	}

	[TestCase("assigned", "PROJ-128")]
	[TestCase("query", "PROJ-128")]
	[TestCase("issue", "PROJ-123")]
	[TestCase("sprint", "12 of 20 done")]
	public async Task Every_view_has_a_sample_without_any_site(string view, string expected)
	{
		await using var session = await OpenAsync(new { view }, true);

		Assert.That(CalendarTree.Texts(session.BuildTree().Root), Has.Some.Contains(expected));
	}

	[Test]
	public async Task The_assigned_view_shows_the_count_and_the_issues_of_its_site()
	{
		_hub.Replace([
			Connected(WorkId, "Work", Result(JiraDemand.Assigned, 2, Issue("PROJ-1", "Fix login", "indeterminate"))),
			Connected(HomeId, "Home", Result(JiraDemand.Assigned, 9))
		]);

		await using var session = await OpenAsync(new { instance = WorkId });
		var texts = CalendarTree.Texts(session.BuildTree().Root);

		Assert.Multiple(() =>
		{
			Assert.That(texts, Does.Contain("2"));
			Assert.That(texts, Does.Contain("PROJ-1"));
			Assert.That(texts, Does.Contain("Fix login"));
			Assert.That(texts, Has.None.EqualTo("9"));
		});
	}

	[Test]
	public async Task A_widget_registers_its_demand_only_while_it_is_open()
	{
		_hub.Replace([Connected(WorkId, "Work")]);
		var demand = new JiraDemand(JiraDemandKind.Query, "type = Bug");

		var session = await OpenAsync(new { instance = WorkId, view = "query", jql = "type = Bug" });
		var whileOpen = _hub.DemandsFor(WorkId);
		await session.DisposeAsync();

		Assert.Multiple(() =>
		{
			Assert.That(whileOpen, Is.EqualTo(new[] { demand }));
			Assert.That(_hub.DemandsFor(WorkId), Is.Empty);
		});
	}

	[Test]
	public async Task Two_widgets_on_the_same_issue_share_one_demand_until_both_close()
	{
		_hub.Replace([Connected(WorkId, "Work")]);

		var first = await OpenAsync(new { instance = WorkId, view = "issue", issueKey = "proj-7" });
		var second = await OpenAsync(new { instance = WorkId, view = "issue", issueKey = "PROJ-7" });
		await first.DisposeAsync();
		var afterFirst = _hub.DemandsFor(WorkId);
		await second.DisposeAsync();

		Assert.Multiple(() =>
		{
			Assert.That(afterFirst, Is.EqualTo(new[] { new JiraDemand(JiraDemandKind.Issue, "PROJ-7") }));
			Assert.That(_hub.DemandsFor(WorkId), Is.Empty);
		});
	}

	[Test]
	public async Task The_issue_view_shows_status_summary_and_assignee()
	{
		var demand = new JiraDemand(JiraDemandKind.Issue, "PROJ-7");
		_hub.Replace([
			Connected(WorkId,
				"Work",
				(demand, new JiraDemandResult { Issue = Issue("PROJ-7", "Ship the release", "done", "Sam") }))
		]);

		await using var session = await OpenAsync(new { instance = WorkId, view = "issue", issueKey = "PROJ-7" });
		var texts = CalendarTree.Texts(session.BuildTree().Root);

		Assert.That(texts, Is.SupersetOf(new[] { "PROJ-7", "Status done", "Ship the release", "Sam" }));
	}

	[Test]
	public async Task A_board_id_that_is_not_set_up_still_shows_its_sprint_on_demand()
	{
		var demand = JiraWidgetSettings.BoardDemand(42);
		var active = new JiraSprint(12, "Sprint 24", _time.GetUtcNow().AddDays(3.5));
		var sprint = new JiraSprintState(42, active, 10, 4, false);
		_hub.Replace([
			Connected(WorkId, "Work", (demand, new JiraDemandResult { Sprint = sprint })) with
			{
				Boards = [Board(7, "Team board", "Web sprint")]
			}
		]);

		await using var session = await OpenAsync(new { instance = WorkId, view = "sprint", board = "42" });
		var texts = CalendarTree.Texts(session.BuildTree().Root);

		Assert.Multiple(() =>
		{
			Assert.That(texts, Is.SupersetOf(new[] { "Sprint 24", "4 of 10 done", "4 days left" }));
			Assert.That(_hub.DemandsFor(WorkId), Is.EqualTo(new[] { demand }));
		});
	}

	[Test]
	public async Task A_widget_bound_to_the_second_board_shows_that_boards_sprint()
	{
		_hub.Replace([
			Connected(WorkId, "Work") with
			{
				Boards = [Board(7, "Team board", "Web sprint"), Board(9, "Mobile", "App sprint")]
			}
		]);

		await using var second = await OpenAsync(new { instance = WorkId, view = "sprint", board = "9" });
		await using var unset = await OpenAsync(new { instance = WorkId, view = "sprint" });
		var secondTexts = CalendarTree.Texts(second.BuildTree().Root);
		var unsetTexts = CalendarTree.Texts(unset.BuildTree().Root);

		Assert.Multiple(() =>
		{
			Assert.That(secondTexts, Does.Contain("App sprint").And.Not.Contain("Web sprint"));
			Assert.That(unsetTexts, Does.Contain("Web sprint"));
		});
	}

	[Test]
	public async Task The_board_dropdown_offers_the_boards_set_up_for_the_selected_site()
	{
		_hub.Replace([
			Connected(HomeId, "Home") with { Boards = [Board(3, "Garden", null)] },
			Connected(WorkId, "Work") with
			{
				Boards = [Board(7, "Team board", null), Board(9, "Mobile", null)]
			}
		]);

		await using var session = (await _provider.CreateSessionAsync(new UiSessionRequest
			{
				Surface = CalendarWidgetHarness.ConfigSurface(JiraWidgetType.QualifiedId,
					new { instance = WorkId, view = "sprint" }),
				UiModelVersion = 1
			},
			CancellationToken.None))!;
		var json = JsonSerializer.Serialize(session.BuildTree().Root);

		Assert.Multiple(() =>
		{
			Assert.That(json, Does.Contain("Team board").And.Contain("Mobile"));
			Assert.That(json, Does.Not.Contain("Garden"));
		});
	}

	[TestCase(-5, "2026-12-04T15:00:00Z", "2026-12-05T02:00:00Z")]
	[TestCase(9, "2026-12-04T23:00:00Z", "2026-12-05T11:00:00Z")]
	public async Task A_sprint_ending_later_on_the_users_own_day_ends_today(int offsetHours, string now, string end)
	{
		_time.Zone = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(offsetHours), "test", "test");
		_time.Now = DateTimeOffset.Parse(now, CultureInfo.InvariantCulture);
		var demand = JiraWidgetSettings.BoardDemand(7);
		var active = new JiraSprint(12, "Sprint 24", DateTimeOffset.Parse(end, CultureInfo.InvariantCulture));
		var sprint = new JiraSprintState(7, active, 10, 4, false);
		_hub.Replace([Connected(WorkId, "Work", (demand, new JiraDemandResult { Sprint = sprint }))]);

		await using var session = await OpenAsync(new { instance = WorkId, view = "sprint", board = "7" });
		var texts = CalendarTree.Texts(session.BuildTree().Root);

		Assert.That(texts, Does.Contain("Ends today"));
	}

	[Test]
	public async Task A_site_that_drops_offline_shows_no_stale_issues()
	{
		_hub.Replace([Connected(WorkId, "Work", Result(JiraDemand.Assigned, 2, Issue("PROJ-1", "Fix login", "new")))]);
		await using var session = await OpenAsync(new { instance = WorkId });

		_hub.Update(new JiraSnapshot(WorkId, "Work", "work", _site, JiraConnection.Unreachable));
		var texts = CalendarTree.Texts(session.BuildTree().Root);

		Assert.Multiple(() =>
		{
			Assert.That(texts, Has.None.EqualTo("Fix login"));
			Assert.That(texts, Has.Some.Contains("cannot be reached"));
		});
	}

	[Test]
	public async Task Pressing_an_issue_opens_it_on_the_macro_deck_computer()
	{
		_hub.Replace([Connected(WorkId, "Work", Result(JiraDemand.Assigned, 1, Issue("PROJ-1", "Fix login", "new")))]);
		await using var session = await OpenAsync(new { instance = WorkId });

		CalendarTree.Press(session, Pressable(session, "PROJ-1"));
		await CalendarTree.WaitForAsync(() => !_browser.Opened.IsEmpty, "nothing was opened");

		Assert.That(_browser.Opened.Single().AbsoluteUri, Is.EqualTo("https://work.atlassian.net/browse/PROJ-1"));
	}

	[Test]
	public async Task A_page_the_host_refuses_to_open_is_reported_to_the_pressing_client()
	{
		_browser.Result = HostBrowserOpenResult.HostLocked;
		_hub.Replace([Connected(WorkId, "Work", Result(JiraDemand.Assigned, 1, Issue("PROJ-1", "Fix login", "new")))]);
		await using var session = await OpenAsync(new { instance = WorkId });
		var origin = new RecordingOrigin();

		session.Dispatch(new UiEvent { NodeId = Pressable(session, "PROJ-1").Id, Name = UiComponentEvents.Press },
			origin);
		await CalendarTree.WaitForAsync(() => origin.Failures.Count == 1, "the failure was not reported");

		Assert.That(CalendarTree.Resolve(origin.Failures.Single()), Does.Contain("Unlock"));
	}

	[TestCase("large")]
	[TestCase("tall")]
	public async Task A_list_longer_than_its_tile_pages_through_its_issues(string layout)
	{
		var issues = Enumerable.Range(1, 10).Select(n => Issue($"PROJ-{n}", $"Issue {n}", "new")).ToArray();
		_hub.Replace([Connected(WorkId, "Work", Result(JiraDemand.Assigned, issues.Length, issues))]);

		await using var session = await OpenAsync(new { instance = WorkId });
		var pages = new List<(string? Label, string[] Keys)> { Page(session, layout, issues) };
		for (var press = 0; press < 3; press++)
		{
			CalendarTree.Press(session, CalendarTree.Get(Shape(session, layout), "page"));
			pages.Add(Page(session, layout, issues));
		}

		Assert.That(pages,
			Is.EqualTo(new (string?, string[])[]
			{
				("1/3", ["PROJ-1", "PROJ-2", "PROJ-3", "PROJ-4"]),
				("2/3", ["PROJ-5", "PROJ-6", "PROJ-7", "PROJ-8"]),
				("3/3", ["PROJ-9", "PROJ-10"]),
				("1/3", ["PROJ-1", "PROJ-2", "PROJ-3", "PROJ-4"])
			}));
	}

	[TestCase("wide", 2)]
	[TestCase("tall", 4)]
	[TestCase("large", 4)]
	public async Task Every_issue_in_a_list_shows_its_summary_at_the_same_size(string layout, int rows)
	{
		string[] summaries =
		[
			"ZITADEL",
			"Secret Management for every environment and every team",
			"New OPS dashboard for the on-call rotation",
			"Exporting reports as PDF fails for large projects",
			"Hi",
			"A rather long summary of an issue with a lot of text in it",
			"Docs",
			"Another long summary that will not fit into a single row"
		];
		var issues = summaries.Select((summary, n) => Issue($"PROJ-{n + 1}", summary, "new")).ToArray();
		_hub.Replace([Connected(WorkId, "Work", Result(JiraDemand.Assigned, issues.Length, issues))]);

		await using var session = await OpenAsync(new { instance = WorkId });
		var first = ListRowText.Runs(CalendarTree.Get(Shape(session, layout), "rows"), "summary");
		CalendarTree.Press(session, CalendarTree.Get(Shape(session, layout), "page"));
		var second = ListRowText.Runs(CalendarTree.Get(Shape(session, layout), "rows"), "summary");

		ListRowText.AssertOneSize([.. first, .. second], rows * 2);
	}

	[TestCase("large")]
	[TestCase("tall")]
	public async Task A_list_that_fits_its_tile_offers_no_paging(string layout)
	{
		var issues = Enumerable.Range(1, 4).Select(n => Issue($"PROJ-{n}", $"Issue {n}", "new")).ToArray();
		_hub.Replace([Connected(WorkId, "Work", Result(JiraDemand.Assigned, issues.Length, issues))]);

		await using var session = await OpenAsync(new { instance = WorkId });

		Assert.That(CalendarTree.Find(Shape(session, layout), "page"), Is.Null);
	}

	[TestCase(2, 1, 2)]
	[TestCase(1, 2, 4)]
	[TestCase(1, 3, 7)]
	[TestCase(1, 4, 10)]
	[TestCase(1, 5, 13)]
	[TestCase(2, 2, 4)]
	[TestCase(3, 3, 4)]
	[TestCase(2, 3, 6)]
	[TestCase(3, 4, 5)]
	[TestCase(3, 5, 7)]
	[TestCase(2, 4, 9)]
	[TestCase(2, 5, 12)]
	public async Task Each_tile_shape_lists_as_many_issues_as_fill_it(int columns, int rows, int listed)
	{
		var issues = Enumerable.Range(1, JiraInstance.ListSize)
			.Select(n => Issue($"PROJ-{n}", $"Issue {n}", "new"))
			.ToArray();
		_hub.Replace([Connected(WorkId, "Work", Result(JiraDemand.Assigned, issues.Length, issues))]);
		var keys = issues.Select(issue => issue.Key).ToHashSet(StringComparer.Ordinal);

		await using var session = await OpenAsync(new { instance = WorkId });
		var root = session.BuildTree().Root;

		Assert.Multiple(() =>
		{
			foreach (var gap in _tileGaps)
			{
				var shown = Drawn(root, Cells(columns, gap), Cells(rows, gap));
				Assert.That(CalendarTree.Flatten(shown)
						.Count(node => keys.Contains(node.Id[(node.Id.LastIndexOf('.') + 1)..])),
					Is.EqualTo(listed),
					$"gap {gap}");
			}
		});
	}

	[TestCase(2, 1, 2)]
	[TestCase(2, 2, 3)]
	[TestCase(1, 3, 5)]
	public async Task A_deck_key_press_on_a_list_that_fits_opens_nothing(int columns, int rows, int count)
	{
		var issues = Enumerable.Range(1, count).Select(n => Issue($"PROJ-{n}", $"Issue {n}", "new")).ToArray();
		_hub.Replace([Connected(WorkId, "Work", Result(JiraDemand.Assigned, count, issues))]);

		await using var session = await OpenAsync(new { instance = WorkId });
		var tree = JsonSerializer.SerializeToElement(session.BuildTree(), JsonSerializerOptions.Web);
		var claimant = UiActivationClaim.Of(tree, Cells(columns, 0.1), Cells(rows, 0.1)).Claimant;
		Assert.That(claimant, Is.Not.Null);
		session.Dispatch(new UiEvent
			{ NodeId = claimant!.Value.GetProperty("id").GetString()!, Name = UiComponentEvents.Press });

		Assert.That(_browser.Opened, Is.Empty);
	}

	[TestCase(10, false)]
	[TestCase(4, true)]
	public async Task A_one_cell_wide_list_trades_its_title_for_the_page_button_while_it_pages(
		int count,
		bool titled)
	{
		var issues = Enumerable.Range(1, count).Select(n => Issue($"PROJ-{n}", $"Issue {n}", "new")).ToArray();
		_hub.Replace([Connected(WorkId, "Work", Result(JiraDemand.Assigned, count, issues))]);

		await using var session = await OpenAsync(new { instance = WorkId });
		var header = CalendarTree.Get(Shape(session, "tall"), "header");

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Find(header, "title"), titled ? Is.Not.Null : Is.Null);
			Assert.That(CalendarTree.Find(header, "page"), titled ? Is.Null : Is.Not.Null);
		});
	}

	[TestCase(2, 1)]
	[TestCase(2, 2)]
	[TestCase(1, 3)]
	public async Task A_deck_key_press_on_a_list_with_more_pages_turns_the_page(int columns, int rows)
	{
		var issues = Enumerable.Range(1, JiraInstance.ListSize)
			.Select(n => Issue($"PROJ-{n}", $"Issue {n}", "new"))
			.ToArray();
		_hub.Replace([Connected(WorkId, "Work", Result(JiraDemand.Assigned, issues.Length, issues))]);

		await using var session = await OpenAsync(new { instance = WorkId });
		var tree = JsonSerializer.SerializeToElement(session.BuildTree(), JsonSerializerOptions.Web);
		var claim = UiActivationClaim.Of(tree, Cells(columns, 0.1), Cells(rows, 0.1));

		Assert.That(claim.Claimant?.GetProperty("id").GetString(), Does.EndWith(".page"));
	}

	[TestCase("wide")]
	[TestCase("tall")]
	[TestCase("large")]
	public async Task A_list_names_how_many_issues_match_in_its_header(string layout)
	{
		var issues = Enumerable.Range(1, 12).Select(n => Issue($"PROJ-{n}", $"Issue {n}", "new")).ToArray();
		_hub.Replace([Connected(WorkId, "Work", Result(JiraDemand.Assigned, 37, issues))]);

		await using var session = await OpenAsync(new { instance = WorkId });
		var header = CalendarTree.Get(CalendarTree.Get(session.BuildTree().Root, layout), "header");

		Assert.That(HeaderTexts(header), Does.Contain("37"));
	}

	[Test]
	public async Task A_one_cell_list_shows_its_count_once()
	{
		var issues = Enumerable.Range(1, 3).Select(n => Issue($"PROJ-{n}", $"Issue {n}", "new")).ToArray();
		_hub.Replace([Connected(WorkId, "Work", Result(JiraDemand.Assigned, 37, issues))]);

		await using var session = await OpenAsync(new { instance = WorkId });
		var compact = CalendarTree.Get(session.BuildTree().Root, "compact");

		Assert.That(CalendarTree.Flatten(compact).Count(node => CalendarTree.Text(node) == "37"), Is.EqualTo(1));
	}

	[Test]
	public async Task The_widget_configuration_offers_the_sites_and_their_saved_searches()
	{
		_hub.Replace([
			Connected(WorkId, "Work") with { Queries = [new JiraQueryState("Open bugs", "type = Bug", "open_bugs", 3)] }
		]);

		await using var session = (await _provider.CreateSessionAsync(new UiSessionRequest
			{
				Surface = CalendarWidgetHarness.ConfigSurface(JiraWidgetType.QualifiedId, new { instance = WorkId }),
				UiModelVersion = 1
			},
			CancellationToken.None))!;
		var json = JsonSerializer.Serialize(session.BuildTree().Root);

		Assert.Multiple(() =>
		{
			Assert.That(json, Does.Contain(WorkId));
			Assert.That(json, Does.Contain("Open bugs"));
		});
	}

	private static double Cells(int count, double gap)
	{
		return count + (count - 1) * gap;
	}

	private static UiNode Drawn(UiNode responsive, double widthCells, double heightCells)
	{
		var index = UiResponsiveSelection.SelectChild(responsive.Properties[UiComponentProperties.Variants],
			responsive.Children.Count,
			widthCells,
			heightCells);

		return responsive.Children[index];
	}

	private static UiNode Shape(IUiSession session, string layout)
	{
		return CalendarTree.Get(session.BuildTree().Root, layout);
	}

	private static (string? Label, string[] Keys) Page(IUiSession session, string layout, JiraIssue[] issues)
	{
		var shape = Shape(session, layout);
		var keys = issues.Select(issue => issue.Key).ToHashSet(StringComparer.Ordinal);
		var shown = CalendarTree.Flatten(CalendarTree.Get(shape, "rows"))
			.Select(node => node.Id[(node.Id.LastIndexOf('.') + 1)..])
			.Where(keys.Contains)
			.ToArray();

		return (CalendarTree.Text(CalendarTree.Get(shape, "pageLabel")), shown);
	}

	private static List<string?> HeaderTexts(UiNode header)
	{
		return CalendarTree.Flatten(header).Select(node => CalendarTree.Text(node)).ToList();
	}

	private static JiraSnapshot Connected(
		string entryId,
		string title,
		params (JiraDemand Demand, JiraDemandResult Result)[] demands)
	{
		return new JiraSnapshot(entryId, title, title.ToLowerInvariant(), _site, JiraConnection.Connected)
		{
			AccountId = "account-1",
			AssignedCount = 0,
			Demands = demands.ToDictionary(pair => pair.Demand, pair => pair.Result)
		};
	}

	private JiraBoardState Board(long id, string name, string? sprintName)
	{
		var sprint = sprintName is null
			? new JiraSprintState(id, null, 0, 0, false)
			: new JiraSprintState(id, new JiraSprint(id * 10, sprintName, _time.GetUtcNow().AddDays(2)), 10, 4, false);
		return new JiraBoardState(id, name, name.ToLowerInvariant().Replace(' ', '_'), sprint);
	}

	private static (JiraDemand, JiraDemandResult) Result(JiraDemand demand, long count, params JiraIssue[] issues)
	{
		return (demand, new JiraDemandResult { Count = count, Issues = issues });
	}

	private static JiraIssue Issue(string key, string summary, string category, string? assignee = null)
	{
		return new JiraIssue(key, summary, "Status " + category, category, assignee);
	}

	private async Task<IUiSession> OpenAsync(object data, bool sample = false)
	{
		return (await _provider.CreateSessionAsync(new UiSessionRequest
			{
				Surface = CalendarWidgetHarness.WidgetSurface(JiraWidgetType.QualifiedId, data, sample),
				UiModelVersion = 1
			},
			CancellationToken.None))!;
	}

	private static UiNode Pressable(IUiSession session, string key)
	{
		return CalendarTree.Flatten(session.BuildTree().Root)
			.First(node => node.Id.EndsWith("." + key, StringComparison.Ordinal) && CalendarTree.IsPressable(node));
	}

	private sealed class RecordingOrigin : IUiEventOrigin
	{
		private readonly Lock _gate = new();
		private readonly List<LocalizedText> _failures = [];

		public string? ClientId => "client-1";

		public IReadOnlyList<LocalizedText> Failures
		{
			get
			{
				lock (_gate)
				{
					return [.. _failures];
				}
			}
		}

		public Task<bool> ReportFailureAsync(LocalizedText message, CancellationToken cancellationToken = default)
		{
			lock (_gate)
			{
				_failures.Add(message);
			}

			return Task.FromResult(true);
		}

		public Task<bool> ShowModalAsync(ModalDefinition modal, CancellationToken cancellationToken = default)
		{
			return Task.FromResult(false);
		}

		public Task<ModalResult<T>> ShowModalAsync<T>(
			ModalDefinition modal,
			CancellationToken cancellationToken = default)
		{
			return Task.FromResult(ModalResult.FromCancellation<T>());
		}
	}
}
