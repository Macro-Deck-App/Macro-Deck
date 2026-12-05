using System.Text.Json;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.Jira;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.Connections;
using MacroDeckHost.Integrations.Jira.Protocol;
using MacroDeckHost.Integrations.Jira.State;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.Delegation;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Jira;

[TestFixture]
internal sealed class JiraIntegrationTests
{
	private FakeJiraContext _context = null!;
	private FakeJiraClient _client = null!;
	private FakeTimeProvider _time = null!;
	private JiraIntegration _integration = null!;
	private IJiraInstances _hub = null!;

	[SetUp]
	public void SetUp()
	{
		_context = new FakeJiraContext();
		_client = new FakeJiraClient();
		_client.Counts[JiraInstance.AssignedJql] = 3;
		_time = new FakeTimeProvider();
		_integration = new JiraIntegration(_ => _client, _time);
		_hub = _integration.Instances;
	}

	[TearDown]
	public Task TearDown()
	{
		return _integration.ShutdownAsync();
	}

	[Test]
	public async Task Each_saved_search_tracked_issue_and_sprint_board_get_their_own_variables()
	{
		_client.Counts["type = Bug"] = 5;
		_client.Issues["PROJ-1"] = new JiraIssue("PROJ-1", "Fix login", "In Progress", "indeterminate", null);
		_client.Sprints[7] = [new JiraSprint(12, "Sprint 24", _time.GetUtcNow().AddDays(2.5))];
		_client.Counts["sprint = 12"] = 8;
		_client.Counts["sprint = 12 AND statusCategory = Done"] = 2;
		_context.AddEntry("Work",
			"work",
			Watch("""{"Open bugs":"type = Bug"}""", """["PROJ-1"]""", """["7"]""", """{"7":"Team board"}"""));
		await StartAsync();

		var names = _integration.Variables.Select(variable => variable.Name).ToList();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(names,
				Is.SupersetOf(new[]
				{
					"jira_work_is_reachable",
					"jira_work_assigned_count",
					"jira_work_query_open_bugs_count",
					"jira_work_issue_proj_1_status",
					"jira_work_issue_proj_1_status_category",
					"jira_work_issue_proj_1_summary",
					"jira_work_issue_proj_1_assignee",
					"jira_work_sprint_team_board_name",
					"jira_work_sprint_team_board_end",
					"jira_work_sprint_team_board_total",
					"jira_work_sprint_team_board_done",
					"jira_work_sprint_team_board_progress",
					"jira_work_sprint_team_board_days_left"
				}));
			Assert.That((await Read("jira-work-is-reachable")).Value, Is.EqualTo(true));
			Assert.That((await Read("jira-work-assigned-count")).Value, Is.EqualTo(3L));
			Assert.That((await Read("jira-work-query-open-bugs-count")).Value, Is.EqualTo(5L));
			Assert.That((await Read("jira-work-issue-proj-1-status")).Value, Is.EqualTo("In Progress"));
			Assert.That((await Read("jira-work-issue-proj-1-assignee")).Value, Is.EqualTo(string.Empty));
			Assert.That((await Read("jira-work-sprint-team-board-name")).Value, Is.EqualTo("Sprint 24"));
			Assert.That((await Read("jira-work-sprint-team-board-progress")).Value, Is.EqualTo(25d));
			Assert.That((await Read("jira-work-sprint-team-board-days-left")).Value, Is.EqualTo(3L));
		});
	}

	[Test]
	public async Task Searches_with_the_same_or_no_usable_name_still_get_distinct_variables()
	{
		_context.AddEntry("Work",
			"work",
			Watch("""
				  [
				  	{"key":"Bugs!","value":"type = Bug"},
				  	{"key":"bugs","value":"type = Bug AND priority = High"},
				  	{"key":"???","value":"project = X"}
				  ]
				  """));
		await StartAsync();

		var names = _integration.Variables.Select(variable => variable.Name).Where(name => name!.Contains("_query_"));

		Assert.That(names,
			Is.EquivalentTo(new[]
			{
				"jira_work_query_bugs_count", "jira_work_query_bugs_2_count", "jira_work_query_3_count"
			}));
	}

	[Test]
	public async Task The_sprint_ending_first_is_the_active_one()
	{
		var now = _time.GetUtcNow();
		_client.Sprints[7] =
		[
			new JiraSprint(30, "Later", now.AddDays(9)),
			new JiraSprint(20, "Sooner", now.AddDays(2)),
			new JiraSprint(10, "Open ended", null)
		];
		_context.AddEntry("Work", "work", Watch(boards: "7", boardNames: """{"7":"Team"}"""));
		await StartAsync();

		Assert.That((await Read("jira-work-sprint-team-name")).Value, Is.EqualTo("Sooner"));
	}

	[Test]
	public async Task Every_board_set_up_gets_its_own_sprint_variables_named_after_the_board()
	{
		var now = _time.GetUtcNow();
		_client.Sprints[7] = [new JiraSprint(12, "Web sprint", now.AddDays(3))];
		_client.Sprints[8] = [new JiraSprint(13, "API sprint", now.AddDays(5))];
		_client.Sprints[9] = [new JiraSprint(14, "App sprint", now.AddDays(1))];
		_context.AddEntry("Work",
			"work",
			Watch(boards: """["7","8","9"]""", boardNames: """{"7":"Team board","8":"Team-Board!","9":"Mobile"}"""));
		await StartAsync();

		var names = _integration.Variables.Select(variable => variable.Name)
			.Where(name => name!.EndsWith("_name", StringComparison.Ordinal));
		var labels = _integration.Variables.Where(variable => variable.Name == "jira_work_sprint_mobile_name")
			.Select(variable => TestLocalization.Resolve(variable.DisplayName));

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(names,
				Is.EquivalentTo(new[]
				{
					"jira_work_sprint_team_board_name",
					"jira_work_sprint_team_board_2_name",
					"jira_work_sprint_mobile_name"
				}));
			Assert.That(labels.Single(), Does.Contain("Mobile"));
			Assert.That((await Read("jira-work-sprint-team-board-name")).Value, Is.EqualTo("Web sprint"));
			Assert.That((await Read("jira-work-sprint-team-board-2-name")).Value, Is.EqualTo("API sprint"));
			Assert.That((await Read("jira-work-sprint-mobile-days-left")).Value, Is.EqualTo(1L));
		});
	}

	[TestCase("""["7","8"]""", new long[] { 7, 8 })]
	[TestCase("[7,8,7]", new long[] { 7, 8 })]
	[TestCase("7", new long[] { 7 })]
	[TestCase("none", new long[0])]
	[TestCase(null, new long[0])]
	public void A_stored_board_selection_is_read_back_in_every_shape_it_was_saved_in(
		string? stored,
		long[] expected)
	{
		var watch = JiraWatchSettings.Read(null, null, stored, null, null);

		Assert.That(watch.BoardIds, Is.EqualTo(expected));
	}

	[Test]
	public async Task Variables_of_a_board_removed_from_setup_are_cleaned_up()
	{
		_context.AddEntry("Work", "work");
		await StartAsync();
		var kept = Handle("jira-work-sprint-team-board-name");
		var removed = Handle("jira-work-sprint-mobile-name");
		_context.OwnVariables.Add(kept);
		_context.OwnVariables.Add(removed);

		await _integration.SynchronizeEntriesAsync([
			Stored("work",
				new Dictionary<string, JsonElement>
				{
					[JiraConfigKeys.Board] = JsonSerializer.SerializeToElement("""["7"]"""),
					[JiraConfigKeys.BoardNames] = JsonSerializer.SerializeToElement("""{"7":"Team board"}""")
				})
		]);
		var remaining = (await _context.OwnVariables.GetAllAsync()).Select(variable => variable.Id);

		Assert.That(remaining, Is.EqualTo(new[] { kept.Id }));
	}

	[Test]
	public async Task Open_in_browser_offers_the_boards_set_up_for_the_chosen_site()
	{
		_client.Sprints[7] = [];
		_client.Sprints[9] = [];
		var entry = _context.AddEntry("Work",
			"work",
			Watch(boards: """["7","9"]""", boardNames: """{"7":"Team board","9":"Mobile"}"""));
		_context.AddEntry("Home", "home", Watch(boards: """["3"]""", boardNames: """{"3":"Garden"}"""));
		_client.Sprints[3] = [];
		await StartAsync();
		var action
			= (IDynamicOptionsActionDefinition)_integration.Actions.Single(action => action.Id == "open-in-browser");

		var options = await action.GetDynamicOptionsAsync(new DynamicOptionsContext
			{
				ParameterName = "board",
				CurrentParameters = new Dictionary<string, object?> { ["instance"] = Id(entry), ["target"] = "board" }
			},
			CancellationToken.None);

		Assert.That(options.Options.Select(option => (option.Value, TestLocalization.Resolve(option.Label))),
			Is.EqualTo(new[] { ("7", "Team board"), ("9", "Mobile") }));
	}

	[Test]
	public async Task A_disconnected_site_reports_unreachable_and_no_stale_values()
	{
		_client.Failure = JiraFailure.Unreachable;
		_context.AddEntry("Work", "work");
		await _integration.InitializeAsync(_context);
		await CalendarTree.WaitForAsync(() => _hub.Instances.Single().Connection == JiraConnection.Unreachable,
			"the failure never reached the hub");

		await Assert.MultipleAsync(async () =>
		{
			Assert.That((await Read("jira-work-is-reachable")).Value, Is.EqualTo(false));
			Assert.That((await Read("jira-work-assigned-count")).Value, Is.Null);
		});
	}

	[Test]
	public async Task Variables_of_removed_searches_and_entries_are_cleaned_up_but_current_ones_stay()
	{
		_context.AddEntry("Work", "work");
		await StartAsync();
		var kept = Handle("jira-work-assigned-count");
		var removedQuery = Handle("jira-work-query-old-count");
		var removedEntry = Handle("jira-home-assigned-count");
		var foreign = Handle("adguard-home-home-dns-queries");
		_context.OwnVariables.Add(kept);
		_context.OwnVariables.Add(removedQuery);
		_context.OwnVariables.Add(removedEntry);
		_context.OwnVariables.Add(foreign);

		await _integration.SynchronizeEntriesAsync([
			Stored("work",
				new Dictionary<string, JsonElement>
				{
					[JiraConfigKeys.Queries] = JsonSerializer.SerializeToElement(new { New = "type = Bug" })
				})
		]);
		var remaining = (await _context.OwnVariables.GetAllAsync()).Select(variable => variable.Id);

		Assert.That(remaining, Is.EquivalentTo(new[] { kept.Id, foreign.Id }));
	}

	[Test]
	public async Task Nothing_is_cleaned_up_while_an_entry_has_no_key_yet()
	{
		_context.AddEntry("Work", "work");
		await StartAsync();
		_context.OwnVariables.Add(Handle("jira-home-assigned-count"));

		await _integration.SynchronizeEntriesAsync([Stored(null)]);

		Assert.That(await _context.OwnVariables.GetAllAsync(), Has.Count.EqualTo(1));
	}

	[TestCase("issue", "issueKey", "proj-7", "https://work.atlassian.net/browse/PROJ-7")]
	[TestCase("project", "project", "PROJ", "https://work.atlassian.net/browse/PROJ")]
	[TestCase("board", "board", "7", "https://work.atlassian.net/secure/RapidBoard.jspa?rapidView=7")]
	[TestCase("filter",
		"jql",
		"status = \"In Progress\"",
		"https://work.atlassian.net/issues/?jql=status%20%3D%20%22In%20Progress%22")]
	public async Task Open_in_browser_opens_the_page_on_the_macro_deck_computer(
		string target,
		string parameter,
		string value,
		string expected)
	{
		var entry = _context.AddEntry("Work", "work");
		await StartAsync();

		var result = await Execute("open-in-browser",
			new Dictionary<string, object> { ["instance"] = Id(entry), ["target"] = target, [parameter] = value });

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(_context.OwnBrowser.Opened.Select(url => url.AbsoluteUri), Is.EqualTo(new[] { expected }));
		});
	}

	[TestCase(HostBrowserOpenResult.HostLocked)]
	[TestCase(HostBrowserOpenResult.OutsideInteraction)]
	[TestCase(HostBrowserOpenResult.Unsupported)]
	[TestCase(HostBrowserOpenResult.Throttled)]
	public async Task A_page_the_host_refuses_to_open_fails_the_action_with_a_message(HostBrowserOpenResult refusal)
	{
		var entry = _context.AddEntry("Work", "work");
		_context.OwnBrowser.Result = refusal;
		await StartAsync();

		var result = await Execute("open-in-browser",
			new Dictionary<string, object> { ["instance"] = Id(entry), ["target"] = "issue", ["issueKey"] = "PROJ-7" });

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Failed));
			Assert.That(TestLocalization.Resolve(result.ErrorMessage), Is.Not.Empty);
		});
	}

	[Test]
	public async Task Create_issue_sends_the_form_and_assigns_the_signed_in_account()
	{
		var entry = _context.AddEntry("Work", "work");
		await StartAsync();

		var result = await Execute("create-issue",
			new Dictionary<string, object>
			{
				["instance"] = Id(entry),
				["project"] = "PROJ",
				["issueType"] = "10001",
				["summary"] = "Broken build",
				["description"] = "It fails.",
				["labels"] = "ci, urgent",
				["assignToMe"] = true,
				["additionalFields"] = """{"customfield_10020":5}"""
			});
		_client.Created.TryPeek(out var created);

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(created!.Project, Is.EqualTo("PROJ"));
			Assert.That(created.Summary, Is.EqualTo("Broken build"));
			Assert.That(created.Labels, Is.EqualTo(new[] { "ci", "urgent" }));
			Assert.That(created.AssigneeAccountId, Is.EqualTo("account-1"));
			Assert.That(created.AdditionalFields!["customfield_10020"]!.GetValue<int>(), Is.EqualTo(5));
		});
	}

	[Test]
	public async Task Create_issue_accepts_labels_and_additional_fields_given_as_json_values()
	{
		var entry = _context.AddEntry("Work", "work");
		await StartAsync();

		var result = await Execute("create-issue",
			new Dictionary<string, object>
			{
				["instance"] = Id(entry),
				["project"] = "PROJ",
				["issueType"] = "10001",
				["summary"] = "Broken build",
				["labels"] = new List<object?> { "ci", "urgent" },
				["additionalFields"] = new Dictionary<string, object?>
				{
					["customfield_10020"] = 5L,
					["components"] = new List<object?> { new Dictionary<string, object?> { ["name"] = "API" } }
				}
			});
		_client.Created.TryPeek(out var created);

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(created!.Labels, Is.EqualTo(new[] { "ci", "urgent" }));
			Assert.That(created.AdditionalFields!["customfield_10020"]!.GetValue<long>(), Is.EqualTo(5));
			Assert.That(created.AdditionalFields["components"]![0]!["name"]!.GetValue<string>(), Is.EqualTo("API"));
		});
	}

	[Test]
	public async Task Create_issue_rejects_additional_fields_that_are_not_a_json_object()
	{
		var entry = _context.AddEntry("Work", "work");
		await StartAsync();

		var result = await Execute("create-issue",
			new Dictionary<string, object>
			{
				["instance"] = Id(entry),
				["project"] = "PROJ",
				["issueType"] = "10001",
				["summary"] = "Broken build",
				["additionalFields"] = "[1, 2]"
			});

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(_client.Created, Is.Empty);
		});
	}

	[Test]
	public async Task The_issue_types_offered_depend_on_the_chosen_project()
	{
		var entry = _context.AddEntry("Work", "work");
		await StartAsync();
		var action
			= (IDynamicOptionsActionDefinition)_integration.Actions.Single(action => action.Id == "create-issue");

		var options = await action.GetDynamicOptionsAsync(new DynamicOptionsContext
			{
				ParameterName = "issueType",
				CurrentParameters = new Dictionary<string, object?> { ["instance"] = Id(entry), ["project"] = "PROJ" }
			},
			CancellationToken.None);

		Assert.That(options.Options.Select(option => option.Value), Is.EquivalentTo(new[] { "10001", "10002" }));
	}

	[TestCase("start progress", "21")]
	[TestCase("IN PROGRESS", "21")]
	[TestCase("Done", "31")]
	public async Task A_transition_is_found_by_its_name_or_its_target_status(string wanted, string expectedId)
	{
		var entry = _context.AddEntry("Work", "work");
		_client.Transitions["PROJ-7"] =
		[
			new JiraTransition("21", "Start progress", "In Progress"),
			new JiraTransition("31", "Resolve", "Done")
		];
		await StartAsync();

		var result = await Execute("transition-issue",
			new Dictionary<string, object>
			{
				["instance"] = Id(entry),
				["issueKey"] = "PROJ-7",
				["transition"] = wanted
			});

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(_client.Transitioned, Is.EqualTo(new[] { ("PROJ-7", expectedId) }));
		});
	}

	[Test]
	public async Task An_unknown_transition_fails_without_moving_the_issue()
	{
		var entry = _context.AddEntry("Work", "work");
		_client.Transitions["PROJ-7"] = [new JiraTransition("21", "Start progress", "In Progress")];
		await StartAsync();

		var result = await Execute("transition-issue",
			new Dictionary<string, object>
			{
				["instance"] = Id(entry),
				["issueKey"] = "PROJ-7",
				["transition"] = "Ship"
			});

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.NotFound));
			Assert.That(_client.Transitioned, Is.Empty);
		});
	}

	[Test]
	public async Task Assign_to_me_uses_the_signed_in_account_and_reports_a_missing_issue()
	{
		var entry = _context.AddEntry("Work", "work");
		_client.Issues["PROJ-7"] = new JiraIssue("PROJ-7", "Fix", "To Do", "new", null);
		await StartAsync();

		var assigned = await Execute("assign-to-me",
			new Dictionary<string, object> { ["instance"] = Id(entry), ["issueKey"] = "PROJ-7" });
		var missing = await Execute("assign-to-me",
			new Dictionary<string, object> { ["instance"] = Id(entry), ["issueKey"] = "PROJ-8" });

		Assert.Multiple(() =>
		{
			Assert.That(assigned.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(_client.Assigned, Is.EqualTo(new[] { ("PROJ-7", "account-1") }));
			Assert.That(missing.ErrorCode, Is.EqualTo(ActionErrorCodes.NotFound));
		});
	}

	[TestCase(JiraFailure.Unauthorized, ActionErrorCodes.ProviderRejected)]
	[TestCase(JiraFailure.Forbidden, ActionErrorCodes.PermissionDenied)]
	[TestCase(JiraFailure.Unreachable, ActionErrorCodes.NotConnected)]
	[TestCase(JiraFailure.Timeout, ActionErrorCodes.Timeout)]
	public async Task A_failing_site_maps_to_an_action_error(JiraFailure failure, string expected)
	{
		var entry = _context.AddEntry("Work", "work");
		await StartAsync();
		_client.Failure = failure;

		var result = await Execute("assign-to-me",
			new Dictionary<string, object> { ["instance"] = Id(entry), ["issueKey"] = "PROJ-7" });

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(expected));
			Assert.That(TestLocalization.Resolve(result.ErrorMessage), Is.Not.Empty);
		});
	}

	private static Dictionary<string, string?> Watch(
		string queries = "{}",
		string issues = "[]",
		string boards = "none",
		string? boardNames = null)
	{
		return new Dictionary<string, string?>
		{
			[JiraConfigKeys.Queries] = queries,
			[JiraConfigKeys.Issues] = issues,
			[JiraConfigKeys.Board] = boards,
			[JiraConfigKeys.BoardNames] = boardNames
		};
	}

	private static string Id(Guid entry)
	{
		return entry.ToString("D");
	}

	private static VariableHandle Handle(string definitionId)
	{
		return new VariableHandle(Guid.NewGuid(), definitionId.Replace('-', '_'), VariableType.Numeric, null, null)
		{
			DefinitionId = definitionId
		};
	}

	private static StoredConfigEntry Stored(string? key, Dictionary<string, JsonElement>? values = null)
	{
		var all = new Dictionary<string, JsonElement>(values ?? [], StringComparer.Ordinal);
		if (key is not null)
		{
			all[JiraConfigKeys.VariableKey] = JsonSerializer.SerializeToElement(key);
		}

		return new StoredConfigEntry { Id = Guid.NewGuid(), Title = key ?? "pending", Values = all };
	}

	private async Task StartAsync()
	{
		await _integration.InitializeAsync(_context);
		await CalendarTree.WaitForAsync(() => _hub.Instances.All(instance => instance.IsConnected),
			"the sites never connected");
	}

	private ValueTask<VariableReading> Read(string localId)
	{
		return _integration.ReadAsync(localId);
	}

	private Task<ActionResult> Execute(string actionId, Dictionary<string, object> parameters)
	{
		return _integration.Actions.Single(action => action.Id == actionId)
			.CreateExecutor()
			.ExecuteAsync(new ActionExecutionContext { Parameters = parameters });
	}
}
