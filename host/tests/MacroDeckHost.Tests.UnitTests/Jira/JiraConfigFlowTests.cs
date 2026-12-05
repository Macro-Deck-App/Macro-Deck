using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.Protocol;
using MacroDeckHost.Integrations.Jira.State;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Jira;

[TestFixture]
internal sealed class JiraConfigFlowTests
{
	private FakeJiraClient _client = null!;
	private JiraConnectionSettings? _settings;
	private JiraConfigFlow _flow = null!;

	[SetUp]
	public void SetUp()
	{
		_client = new FakeJiraClient();
		_settings = null;
		_flow = new JiraConfigFlow(settings =>
		{
			_settings = settings;
			return _client;
		});
	}

	[TestCase("http://your-team.atlassian.net", JiraConfigKeys.Site)]
	[TestCase("not a site", JiraConfigKeys.Site)]
	public async Task An_invalid_site_is_reported_on_its_field_before_anything_is_contacted(string site, string field)
	{
		var result = await Connect(Connection(site: site));

		Assert.Multiple(() =>
		{
			Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Error));
			Assert.That(result.FieldErrors!.Keys, Does.Contain(field));
			Assert.That(_client.MyselfCalls, Is.Zero);
		});
	}

	[Test]
	public async Task An_invalid_email_is_reported_on_the_email_field()
	{
		var result = await Connect(Connection(email: "not-an-email"));

		Assert.That(result.FieldErrors!.Keys, Does.Contain(JiraConfigKeys.Email));
	}

	[Test]
	public async Task A_rejected_token_is_reported_on_the_token_field()
	{
		_client.Failure = JiraFailure.Unauthorized;

		var result = await Connect(Connection());

		Assert.Multiple(() =>
		{
			Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Error));
			Assert.That(result.FieldErrors!.Keys, Is.EqualTo(new[] { JiraConfigKeys.ApiToken }));
		});
	}

	[TestCase(JiraFailure.Unreachable)]
	[TestCase(JiraFailure.Timeout)]
	[TestCase(JiraFailure.Forbidden)]
	public async Task Any_other_failed_connection_test_keeps_the_user_on_the_step(JiraFailure failure)
	{
		_client.Failure = failure;

		var result = await Connect(Connection());

		Assert.Multiple(() =>
		{
			Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Error));
			Assert.That(result.NextStep!.StepId, Is.EqualTo("connection"));
			Assert.That(TestLocalization.Resolve(result.ErrorMessage), Is.Not.Empty);
		});
	}

	[Test]
	public async Task A_working_connection_offers_the_scrum_boards_with_none_chosen()
	{
		_client.Boards =
		[
			new JiraBoard(7, "Team board", "scrum"),
			new JiraBoard(8, "Support", "kanban")
		];

		var result = await Connect(Connection(site: "your-team"));
		var board = result.NextStep!.Fields.Single(field => field.Name == JiraConfigKeys.Board);

		Assert.Multiple(() =>
		{
			Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Step));
			Assert.That(result.NextStep.StepId, Is.EqualTo("watch"));
			Assert.That(board.Type, Is.EqualTo(ActionParameterType.MultiSelect));
			Assert.That(board.Options!.Select(option => option.Value), Is.EqualTo(new[] { "7" }));
			Assert.That(board.DefaultValue as IEnumerable<string>, Is.Empty);
			Assert.That(_settings!.Site.ToString(), Is.EqualTo("https://your-team.atlassian.net/"));
			Assert.That(_settings.ApiToken, Is.EqualTo("token"));
		});
	}

	[Test]
	public async Task A_site_without_jira_software_gets_no_board_field()
	{
		_client.BoardsFailure = JiraFailure.NotFound;

		var result = await Connect(Connection());

		Assert.Multiple(() =>
		{
			Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Step));
			Assert.That(result.NextStep!.Fields.Select(field => field.Name), Does.Not.Contain(JiraConfigKeys.Board));
		});
	}

	[Test]
	public async Task Several_boards_are_stored_with_their_names()
	{
		_client.Boards = [new JiraBoard(7, "Team board", "scrum"), new JiraBoard(9, "Mobile", "scrum")];
		await Connect(Connection());

		var result = await _flow.SubmitAsync("watch",
			new Dictionary<string, object?>(Watch(Connection(), "{}")) { [JiraConfigKeys.Board] = """["9","7"]""" },
			new EntryContext(null),
			CancellationToken.None);
		var stored = JiraWatchSettings.Read(null,
			null,
			result.Values![JiraConfigKeys.Board].Value,
			result.Values[JiraConfigKeys.BoardNames].Value,
			null);

		Assert.Multiple(() =>
		{
			Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Complete));
			Assert.That(stored.Boards,
				Is.EquivalentTo(new[]
				{
					new JiraBoardDefinition(7, "Team board"), new JiraBoardDefinition(9, "Mobile")
				}));
		});
	}

	[Test]
	public async Task A_board_that_is_not_a_listed_scrum_board_is_a_field_error()
	{
		_client.Boards = [new JiraBoard(7, "Team board", "scrum"), new JiraBoard(8, "Support", "kanban")];
		await Connect(Connection());

		var result = await _flow.SubmitAsync("watch",
			new Dictionary<string, object?>(Watch(Connection(), "{}")) { [JiraConfigKeys.Board] = """["7","8"]""" },
			new EntryContext(null),
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Error));
			Assert.That(TestLocalization.Resolve(result.FieldErrors![JiraConfigKeys.Board]), Does.Contain("8"));
		});
	}

	[TestCase("""["9"]""")]
	[TestCase("9")]
	public async Task Reconfiguring_preselects_the_boards_set_up_before(string stored)
	{
		_client.Boards = [new JiraBoard(7, "Team board", "scrum"), new JiraBoard(9, "Mobile", "scrum")];
		var context = new EntryContext("Office");
		await _flow.StartAsync(context, CancellationToken.None);

		var result = await _flow.SubmitAsync("connection",
			new Dictionary<string, object?>(Connection(null)) { [JiraConfigKeys.Board] = stored },
			context,
			CancellationToken.None);
		var board = result.NextStep!.Fields.Single(field => field.Name == JiraConfigKeys.Board);

		Assert.That(board.DefaultValue as IEnumerable<string>, Is.EqualTo(new[] { "9" }));
	}

	[Test]
	public async Task Reconfiguring_shows_the_saved_searches_and_tracked_issues_set_up_before()
	{
		var context = new EntryContext("Office");
		await _flow.StartAsync(context, CancellationToken.None);

		var result = await _flow.SubmitAsync("connection",
			Watch(Connection(null),
				"""{"Open bugs":"type = Bug","My reviews":"reviewer = currentUser()"}""",
				"""["PROJ-1","PROJ-2"]"""),
			context,
			CancellationToken.None);
		var fields = result.NextStep!.Fields;

		Assert.Multiple(() =>
		{
			Assert.That(fields.Single(field => field.Name == JiraConfigKeys.Queries).DefaultValue,
				Is.EquivalentTo(new Dictionary<string, string>
				{
					["Open bugs"] = "type = Bug",
					["My reviews"] = "reviewer = currentUser()"
				}));
			Assert.That(fields.Single(field => field.Name == JiraConfigKeys.Issues).DefaultValue,
				Is.EqualTo(new[] { "PROJ-1", "PROJ-2" }));
		});
	}

	[Test]
	public async Task A_rejected_watch_step_shows_what_was_entered_again()
	{
		var context = new EntryContext("Office");
		await _flow.StartAsync(context, CancellationToken.None);
		await _flow.SubmitAsync("connection", Connection(), context, CancellationToken.None);

		var result = await _flow.SubmitAsync("watch",
			Watch(Connection(), """{"Open bugs":"type = Bug"}""", """["PROJ-1","not a key"]"""),
			context,
			CancellationToken.None);
		var fields = result.NextStep!.Fields;

		Assert.Multiple(() =>
		{
			Assert.That(result.FieldErrors, Contains.Key(JiraConfigKeys.Issues));
			Assert.That(fields.Single(field => field.Name == JiraConfigKeys.Queries).DefaultValue,
				Is.EquivalentTo(new Dictionary<string, string> { ["Open bugs"] = "type = Bug" }));
			Assert.That(fields.Single(field => field.Name == JiraConfigKeys.Issues).DefaultValue,
				Is.EqualTo(new[] { "PROJ-1", "not a key" }));
		});
	}

	[Test]
	public async Task A_board_renamed_in_jira_keeps_the_name_it_was_set_up_with()
	{
		_client.Boards = [new JiraBoard(7, "Renamed board", "scrum")];
		var context = new EntryContext("Office");
		await _flow.StartAsync(context, CancellationToken.None);
		var stored = new Dictionary<string, object?>(Connection(null))
		{
			[JiraConfigKeys.Board] = """["7"]""",
			[JiraConfigKeys.BoardNames] = """{"7":"Team board"}"""
		};
		await _flow.SubmitAsync("connection", stored, context, CancellationToken.None);

		var result = await _flow.SubmitAsync("watch",
			new Dictionary<string, object?>(Watch(stored, "{}")) { [JiraConfigKeys.Board] = """["7"]""" },
			context,
			CancellationToken.None);

		Assert.That(JiraWatchSettings.ParseBoardNames(result.Values![JiraConfigKeys.BoardNames].Value)[7],
			Is.EqualTo("Team board"));
	}

	[Test]
	public async Task Every_saved_search_is_validated_and_a_rejected_one_is_named()
	{
		_client.RejectedQueries["colour = red"]
			= new JiraException(JiraFailure.Rejected, "bad", detail: "Field 'colour' does not exist.");
		await Connect(Connection());

		var result = await Watch("""{"Bugs":"type = Bug","Red":"colour = red"}""");

		Assert.Multiple(() =>
		{
			Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Error));
			Assert.That(TestLocalization.Resolve(result.FieldErrors![JiraConfigKeys.Queries]),
				Does.Contain("Red").And.Contain("Field 'colour' does not exist."));
			Assert.That(_client.CountedJql, Is.EqualTo(new[] { "type = Bug", "colour = red" }));
		});
	}

	[Test]
	public async Task A_malformed_issue_key_and_a_too_short_interval_are_field_errors()
	{
		await Connect(Connection());

		var result = await Watch("{}", """["PROJ-1","not a key"]""", "10");

		Assert.Multiple(() =>
		{
			Assert.That(result.FieldErrors!.Keys,
				Is.EquivalentTo(new[] { JiraConfigKeys.Issues, JiraConfigKeys.RefreshInterval }));
			Assert.That(TestLocalization.Resolve(result.FieldErrors[JiraConfigKeys.Issues]), Does.Contain("not a key"));
		});
	}

	[Test]
	public async Task A_valid_watch_step_completes_with_the_site_origin_and_without_the_token()
	{
		await Connect(Connection(site: "https://your-team.atlassian.net/jira/your-work"));

		var result = await Watch("""{"Bugs":"type = Bug"}""", """["proj-1"]""");

		Assert.Multiple(() =>
		{
			Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Complete));
			Assert.That(result.EntryTitle, Is.EqualTo("Work"));
			Assert.That(result.Values![JiraConfigKeys.Site].Value, Is.EqualTo("https://your-team.atlassian.net"));
			Assert.That(result.Values.ContainsKey(JiraConfigKeys.ApiToken), Is.False);
		});
	}

	[Test]
	public async Task Reconfiguring_keeps_the_name_and_asks_for_no_new_one()
	{
		var context = new EntryContext("Office");

		var start = await _flow.StartAsync(context, CancellationToken.None);
		await _flow.SubmitAsync("connection", Connection(null), context, CancellationToken.None);
		var result = await _flow.SubmitAsync("watch",
			Watch(Connection(null), "{}"),
			context,
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(start.NextStep!.Fields.Select(field => field.Name), Does.Not.Contain(JiraConfigKeys.Name));
			Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Complete));
			Assert.That(result.EntryTitle, Is.EqualTo("Office"));
		});
	}

	private Task<ConfigFlowResult> Connect(Dictionary<string, object?> input)
	{
		return _flow.SubmitAsync("connection", input, new EntryContext(null), CancellationToken.None);
	}

	private Task<ConfigFlowResult> Watch(string queries, string issues = "[]", string? interval = null)
	{
		return _flow.SubmitAsync("watch",
			Watch(Connection(), queries, issues, interval),
			new EntryContext(null),
			CancellationToken.None);
	}

	private static Dictionary<string, object?> Watch(
		Dictionary<string, object?> connection,
		string queries,
		string issues = "[]",
		string? interval = null)
	{
		return new Dictionary<string, object?>(connection)
		{
			[JiraConfigKeys.Queries] = queries,
			[JiraConfigKeys.Issues] = issues,
			[JiraConfigKeys.RefreshInterval] = interval
		};
	}

	private static Dictionary<string, object?> Connection(
		string? name = "Work",
		string site = "https://your-team.atlassian.net",
		string email = "me@example.com")
	{
		return new Dictionary<string, object?>
		{
			[JiraConfigKeys.Name] = name,
			[JiraConfigKeys.Site] = site,
			[JiraConfigKeys.Email] = email,
			[JiraConfigKeys.ApiToken] = "token"
		};
	}

	private sealed class EntryContext(string? entryTitle) : IConfigFlowEntryContext
	{
		public IOAuthSession OAuth => throw new NotSupportedException();

		public string? EntryTitle { get; } = entryTitle;
	}
}
