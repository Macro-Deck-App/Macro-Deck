using System.Net;
using System.Text.Json;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.GitHub.Actions;
using MacroDeckHost.Integrations.GitHub.Auth;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Tests.UnitTests.Jira;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
public sealed class GitHubActionsTests
{
	private const string EntryId = "account-1";

	private const string RunJson = """
								   {"id":4242,"name":"CI","status":"completed","conclusion":"failure","run_attempt":2,
								   "html_url":"https://github.com/octo/app/actions/runs/4242"}
								   """;

	[TestCase(false, "https://github.com/")]
	[TestCase(true, "https://ghe.example.test/")]
	public async Task Open_actions_open_the_matching_GitHub_pages(bool enterprise, string web)
	{
		var fixture = new Fixture(enterprise);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(await fixture.OpenAsync(OpenRepositoryAction.ActionId,
					new Dictionary<string, object> { ["repository"] = "https://github.com/octo/app.git" }),
				Is.EqualTo(web + "octo/app"));
			Assert.That(await fixture.OpenAsync(OpenIssueListAction.ActionId,
					new Dictionary<string, object>
					{
						["scope"] = "repository",
						["repository"] = "octo/app",
						["state"] = "closed",
						["assignee"] = "@me",
						["author"] = "@hubot",
						["labels"] = "bug, good first issue",
						["milestone"] = "v2 launch"
					}),
				Is.EqualTo(web
					+ "octo/app/issues?q=is:issue state:closed assignee:@me author:hubot milestone:\"v2 launch\""
					+ " label:bug label:\"good first issue\""));
			Assert.That(await fixture.OpenAsync(OpenPullRequestListAction.ActionId,
					new Dictionary<string, object>
					{
						["scope"] = "organization",
						["organization"] = "octo-org",
						["reviewer"] = "@me",
						["draft"] = "ready"
					}),
				Is.EqualTo(web + "pulls?q=is:pr org:octo-org is:open review-requested:@me draft:false"));
			Assert.That(await fixture.OpenAsync(OpenReviewQueueAction.ActionId, new Dictionary<string, object>()),
				Is.EqualTo(web + "pulls?q=is:open is:pr review-requested:@me archived:false"));
			Assert.That(await fixture.OpenAsync(OpenNotificationsAction.ActionId,
					new Dictionary<string, object> { ["repository"] = "octo/app" }),
				Is.EqualTo(web + "notifications?query=repo:octo/app"));
			Assert.That(await fixture.OpenAsync(OpenNotificationsAction.ActionId, new Dictionary<string, object>()),
				Is.EqualTo(web + "notifications"));
			Assert.That(await fixture.OpenAsync(OpenLatestReleaseAction.ActionId,
					new Dictionary<string, object> { ["repository"] = "octo/app" }),
				Is.EqualTo(web + "octo/app/releases/latest"));
			Assert.That(await fixture.OpenAsync(OpenProjectAction.ActionId,
					new Dictionary<string, object>
					{
						["ownerType"] = "organization",
						["owner"] = "octo-org",
						["number"] = 5d
					}),
				Is.EqualTo(web + "orgs/octo-org/projects/5"));
			Assert.That(await fixture.OpenAsync(OpenProjectAction.ActionId,
					new Dictionary<string, object> { ["ownerType"] = "user", ["owner"] = "octocat", ["number"] = "3" }),
				Is.EqualTo(web + "users/octocat/projects/3"));
			Assert.That(fixture.Http.Requests, Is.Empty);
		});
	}

	[TestCase(false, "/repos/octo/app/actions/workflows/ci.yml/runs")]
	[TestCase(true, "/api/v3/repos/octo/app/actions/workflows/ci.yml/runs")]
	public async Task Open_latest_workflow_run_opens_the_newest_run_GitHub_reports(bool enterprise, string apiPath)
	{
		var fixture = new Fixture(enterprise);
		fixture.Http.Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.OK,
			$$"""{"total_count":1,"workflow_runs":[{{RunJson}}]}""");

		var opened = await fixture.OpenAsync(OpenLatestWorkflowRunAction.ActionId,
			new Dictionary<string, object>
			{
				["repository"] = "octo/app",
				["workflow"] = ".github/workflows/ci.yml",
				["branch"] = "main"
			});

		Assert.Multiple(() =>
		{
			Assert.That(opened, Is.EqualTo("https://github.com/octo/app/actions/runs/4242"));
			Assert.That(fixture.Http.Requests.Single().Path, Is.EqualTo(apiPath));
			Assert.That(fixture.Http.Requests.Single().Query, Does.Contain("branch=main"));
		});
	}

	[Test]
	public async Task A_browser_that_refuses_the_link_fails_with_a_localized_message()
	{
		var fixture = new Fixture();
		fixture.Browser.Result = HostBrowserOpenResult.OutsideInteraction;

		var result = await fixture.RunAsync(OpenReviewQueueAction.ActionId, new Dictionary<string, object>());

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Failed));
			Assert.That(result.ErrorMessage.Localized?.Key.ToString(),
				Does.EndWith("Integrations.GitHub.Errors.BrowserOutsideInteraction"));
		});
	}

	[Test]
	public async Task Create_issue_posts_the_issue_and_stores_its_link_in_the_result_variable()
	{
		var fixture = new Fixture();
		fixture.Http.Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.Created,
			"""{"number":17,"html_url":"https://github.com/octo/app/issues/17"}""");

		var result = await fixture.RunAsync(CreateIssueAction.ActionId,
			new Dictionary<string, object>
			{
				["repository"] = "octo/app",
				["title"] = "Deck button broke",
				["body"] = "Line one\nLine two",
				["labels"] = "bug, ui",
				["assignees"] = "@octocat, hubot",
				["resultVariable"] = "new_issue"
			});

		var request = fixture.Http.Requests.Single();
		using var body = JsonDocument.Parse(request.Body!);
		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That((request.Method, request.Path), Is.EqualTo((HttpMethod.Post, "/repos/octo/app/issues")));
			Assert.That(body.RootElement.GetProperty("title").GetString(), Is.EqualTo("Deck button broke"));
			Assert.That(body.RootElement.GetProperty("body").GetString(), Is.EqualTo("Line one\nLine two"));
			Assert.That(Strings(body.RootElement.GetProperty("labels")), Is.EqualTo(new[] { "bug", "ui" }));
			Assert.That(Strings(body.RootElement.GetProperty("assignees")), Is.EqualTo(new[] { "octocat", "hubot" }));
			Assert.That(fixture.UserVariables.Writes,
				Is.EqualTo(new[] { ("new_issue", "https://github.com/octo/app/issues/17") }));
		});
	}

	[Test]
	public async Task Create_issue_can_store_the_issue_number_instead()
	{
		var fixture = new Fixture();
		fixture.Http.Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.Created,
			"""{"number":17,"html_url":"https://github.com/octo/app/issues/17"}""");

		await fixture.RunAsync(CreateIssueAction.ActionId,
			new Dictionary<string, object>
			{
				["repository"] = "octo/app",
				["title"] = "Deck button broke",
				["resultVariable"] = "issue_number",
				["resultValue"] = "number"
			});

		Assert.That(fixture.UserVariables.Writes, Is.EqualTo(new[] { ("issue_number", "17") }));
	}

	[Test]
	public async Task Create_issue_without_permission_explains_that_the_repo_scope_is_needed()
	{
		var fixture = new Fixture();
		fixture.Http.Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.Forbidden,
			"""{"message":"Resource not accessible by integration"}""");

		var result = await fixture.RunAsync(CreateIssueAction.ActionId,
			new Dictionary<string, object> { ["repository"] = "octo/app", ["title"] = "Hi" });

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.PermissionDenied));
			Assert.That(TestLocalization.Resolve(result.ErrorMessage), Does.Contain("repo"));
			Assert.That(fixture.UserVariables.Writes, Is.Empty);
		});
	}

	[Test]
	public async Task Trigger_workflow_dispatches_on_the_ref_with_the_inputs_as_strings()
	{
		var fixture = new Fixture();
		fixture.Http.Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.NoContent, string.Empty);

		var result = await fixture.RunAsync(TriggerWorkflowAction.ActionId,
			new Dictionary<string, object>
			{
				["repository"] = "octo/app",
				["workflow"] = "deploy.yml",
				["ref"] = "v1.2.0",
				["inputs"] = """{"environment":"staging","dryRun":true,"replicas":3}"""
			});

		var request = fixture.Http.Requests.Single();
		using var body = JsonDocument.Parse(request.Body!);
		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That((request.Method, request.Path),
				Is.EqualTo((HttpMethod.Post, "/repos/octo/app/actions/workflows/deploy.yml/dispatches")));
			Assert.That(body.RootElement.GetProperty("ref").GetString(), Is.EqualTo("v1.2.0"));
			Assert.That(body.RootElement.GetProperty("inputs").GetRawText(),
				Is.EqualTo("""{"environment":"staging","dryRun":"true","replicas":"3"}"""));
		});
	}

	[Test]
	public async Task Trigger_workflow_without_a_ref_uses_the_default_branch()
	{
		var fixture = new Fixture();
		fixture.Http.Respond = request => request.Path switch
		{
			"/repos/octo/app" => GitHubHttpHandler.Json(HttpStatusCode.OK,
				"""{"full_name":"octo/app","default_branch":"trunk"}"""),
			"/graphql" => GitHubHttpHandler.Json(HttpStatusCode.OK,
				"""{"data":{"repository":{"issues":{"totalCount":0},"pullRequests":{"totalCount":0}}}}"""),
			_ => GitHubHttpHandler.Json(HttpStatusCode.NoContent, string.Empty)
		};

		await fixture.RunAsync(TriggerWorkflowAction.ActionId,
			new Dictionary<string, object> { ["repository"] = "octo/app", ["workflow"] = "ci.yml" });

		var dispatch = fixture.Http.Requests
			.Single(request => request.Path.EndsWith("/dispatches", StringComparison.Ordinal));
		using var body = JsonDocument.Parse(dispatch.Body!);
		Assert.That(body.RootElement.GetProperty("ref").GetString(), Is.EqualTo("trunk"));
	}

	[TestCase("{not json")]
	[TestCase("[1,2]")]
	[TestCase("""{"nested":{"a":1}}""")]
	public async Task Trigger_workflow_with_invalid_inputs_fails_without_calling_GitHub(string inputs)
	{
		var fixture = new Fixture();

		var result = await fixture.RunAsync(TriggerWorkflowAction.ActionId,
			new Dictionary<string, object>
			{
				["repository"] = "octo/app",
				["workflow"] = "ci.yml",
				["ref"] = "main",
				["inputs"] = inputs
			});

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(result.ErrorMessage.Localized?.Key.ToString(),
				Does.EndWith("Integrations.GitHub.Actions.Errors.InvalidInputs"));
			Assert.That(fixture.Http.Requests, Is.Empty);
		});
	}

	[Test]
	public async Task Rerun_by_id_posts_to_the_run_and_asks_for_it_to_be_watched()
	{
		var fixture = new Fixture();
		fixture.Http.Respond = request => request.Method == HttpMethod.Get
			? GitHubHttpHandler.Json(HttpStatusCode.OK, RunJson)
			: GitHubHttpHandler.Json(HttpStatusCode.Created, "{}");

		var result = await fixture.RunAsync("rerun-workflow-run",
			new Dictionary<string, object> { ["repository"] = "octo/app", ["run"] = "id", ["runId"] = "4242" });

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(fixture.Http.Requests.Single(request => request.Method == HttpMethod.Post).Path,
				Is.EqualTo("/repos/octo/app/actions/runs/4242/rerun"));
			Assert.That(fixture.Target.Watched, Is.EqualTo(new[] { (EntryId, "octo/app", 4242L) }));
			Assert.That(fixture.Target.Refreshed.Any(predicate => predicate(GitHubDemand.ForRepository(
					GitHubDemandKind.WorkflowRuns,
					"octo/app"))),
				Is.True);
		});
	}

	[Test]
	public async Task Rerun_failed_jobs_of_the_latest_run_of_a_workflow_reruns_the_newest_run()
	{
		var fixture = new Fixture();
		fixture.Http.Respond = request => request.Method == HttpMethod.Get
			? GitHubHttpHandler.Json(HttpStatusCode.OK,
				$$"""
				  {"total_count":2,"workflow_runs":[{{RunJson}},
				  {"id":4200,"status":"completed","conclusion":"failure"}]}
				  """)
			: GitHubHttpHandler.Json(HttpStatusCode.Created, "{}");

		await fixture.RunAsync("rerun-failed-jobs",
			new Dictionary<string, object>
			{
				["repository"] = "octo/app",
				["run"] = "latest",
				["workflow"] = "ci.yml"
			});

		Assert.That(fixture.Http.Requests.Select(request => (request.Method, request.Path)),
			Is.EqualTo(new[]
			{
				(HttpMethod.Get, "/repos/octo/app/actions/workflows/ci.yml/runs"),
				(HttpMethod.Post, "/repos/octo/app/actions/runs/4242/rerun-failed-jobs")
			}));
	}

	[TestCase("rerun-workflow-run", "queued", null, "RunNotFinished")]
	[TestCase("rerun-failed-jobs", "in_progress", null, "RunNotFinished")]
	[TestCase("rerun-failed-jobs", "completed", "success", "RunNotFailed")]
	public async Task A_latest_run_that_cannot_be_rerun_is_reported_and_no_older_run_is_rerun_instead(
		string action,
		string status,
		string? conclusion,
		string message)
	{
		var fixture = new Fixture();
		var newest = JsonSerializer.Serialize(new { id = 4300, status, conclusion });
		fixture.Http.Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.OK,
			$$"""{"total_count":2,"workflow_runs":[{{newest}},{{RunJson}}]}""");

		var result = await fixture.RunAsync(action,
			new Dictionary<string, object> { ["repository"] = "octo/app", ["run"] = "latest" });

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.Unavailable));
			Assert.That(result.ErrorMessage.Localized?.Key.ToString(),
				Does.EndWith("Integrations.GitHub.Actions.Errors." + message));
			Assert.That(fixture.Http.Requests.Select(request => request.Method), Has.None.EqualTo(HttpMethod.Post));
		});
	}

	[Test]
	public async Task Rerun_by_id_of_a_run_that_is_still_running_says_so_instead_of_blaming_permissions()
	{
		var fixture = new Fixture();
		fixture.Http.Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.OK,
			"""{"id":4242,"status":"in_progress","conclusion":null}""");

		var result = await fixture.RunAsync("rerun-workflow-run",
			new Dictionary<string, object> { ["repository"] = "octo/app", ["run"] = "id", ["runId"] = "4242" });

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorMessage.Localized?.Key.ToString(),
				Does.EndWith("Integrations.GitHub.Actions.Errors.RunNotFinished"));
			Assert.That(fixture.Http.Requests.Select(request => request.Method), Has.None.EqualTo(HttpMethod.Post));
		});
	}

	[Test]
	public async Task Cancel_latest_run_cancels_the_newest_run_that_has_not_finished()
	{
		var fixture = new Fixture();
		fixture.Http.Respond = request => request.Method == HttpMethod.Get
			? GitHubHttpHandler.Json(HttpStatusCode.OK,
				"""
				{"total_count":2,"workflow_runs":[
				{"id":9,"name":"CI","status":"completed","conclusion":"success"},
				{"id":8,"name":"CI","status":"in_progress"}]}
				""")
			: GitHubHttpHandler.Json(HttpStatusCode.Accepted, "{}");

		await fixture.RunAsync("cancel-workflow-run",
			new Dictionary<string, object> { ["repository"] = "octo/app", ["run"] = "latest" });

		Assert.Multiple(() =>
		{
			Assert.That(fixture.Http.Requests[^1].Path, Is.EqualTo("/repos/octo/app/actions/runs/8/cancel"));
			Assert.That(fixture.Target.Watched, Is.Empty);
		});
	}

	[TestCase("all", null, "PUT", "/notifications")]
	[TestCase("repository", "octo/app", "PUT", "/repos/octo/app/notifications")]
	[TestCase("thread", "1234567", "PATCH", "/notifications/threads/1234567")]
	public async Task Mark_notifications_read_calls_the_endpoint_for_the_chosen_scope(
		string scope,
		string? value,
		string method,
		string path)
	{
		var fixture = new Fixture();
		fixture.Http.Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.ResetContent, string.Empty);
		var parameters = new Dictionary<string, object> { ["scope"] = scope };
		if (value is not null)
		{
			parameters[scope == "thread" ? "threadId" : "repository"] = value;
		}

		var result = await fixture.RunAsync(MarkNotificationsReadAction.ActionId, parameters);

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(fixture.Http.Requests.Select(request => (request.Method.Method, request.Path)),
				Is.EqualTo(new[] { (method, path) }));
		});
	}

	[Test]
	public async Task Mark_notifications_read_with_a_fine_grained_token_says_it_is_not_available()
	{
		var fixture = new Fixture(tokenKind: GitHubTokenKind.FineGrained);

		var result = await fixture.RunAsync(MarkNotificationsReadAction.ActionId, new Dictionary<string, object>());

		Assert.Multiple(() =>
		{
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.Unavailable));
			Assert.That(fixture.Http.Requests, Is.Empty);
		});
	}

	[Test]
	public async Task Parameters_bound_to_variables_arrive_in_the_shapes_the_host_resolves_them_to()
	{
		var fixture = new Fixture();
		fixture.Http.Respond = request => request.Method == HttpMethod.Get
			? GitHubHttpHandler.Json(HttpStatusCode.OK, RunJson)
			: GitHubHttpHandler.Json(HttpStatusCode.NoContent, string.Empty);

		await fixture.RunAsync("rerun-workflow-run",
			new Dictionary<string, object> { ["repository"] = " octo/app ", ["run"] = "id", ["runId"] = 4242d });
		await fixture.RunAsync(MarkNotificationsReadAction.ActionId,
			new Dictionary<string, object> { ["scope"] = "thread", ["threadId"] = 77L });
		using var workflow = JsonDocument.Parse("\"ci.yml\"");
		await fixture.RunAsync(TriggerWorkflowAction.ActionId,
			new Dictionary<string, object>
			{
				["repository"] = "octo/app",
				["workflow"] = workflow.RootElement,
				["ref"] = "main",
				["inputs"] = new Dictionary<string, object?> { ["count"] = 3L, ["flag"] = true, ["name"] = "x" }
			});
		var opened = await fixture.OpenAsync(OpenLatestReleaseAction.ActionId,
			new Dictionary<string, object> { ["repository"] = "octo/app", ["includePrereleases"] = "false" });

		var dispatch = fixture.Http.Requests
			.Single(request => request.Path.EndsWith("/dispatches", StringComparison.Ordinal));
		using var body = JsonDocument.Parse(dispatch.Body!);
		Assert.Multiple(() =>
		{
			Assert.That(fixture.Http.Requests.Select(request => request.Path),
				Does.Contain("/repos/octo/app/actions/runs/4242/rerun"));
			Assert.That(fixture.Http.Requests.Select(request => request.Path),
				Does.Contain("/notifications/threads/77"));
			Assert.That(dispatch.Path, Is.EqualTo("/repos/octo/app/actions/workflows/ci.yml/dispatches"));
			Assert.That(body.RootElement.GetProperty("inputs").GetRawText(),
				Is.EqualTo("""{"count":"3","flag":"true","name":"x"}"""));
			Assert.That(opened, Is.EqualTo("https://github.com/octo/app/releases/latest"));
		});
	}

	[Test]
	public async Task An_unset_account_uses_the_first_account_and_an_unknown_one_fails()
	{
		var fixture = new Fixture();
		fixture.Http.Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.ResetContent, string.Empty);

		var first = await fixture.RunAsync(MarkNotificationsReadAction.ActionId, new Dictionary<string, object>());
		var unknown = await fixture.RunAsync(MarkNotificationsReadAction.ActionId,
			new Dictionary<string, object> { ["account"] = "missing" });
		var options = await fixture.Action(MarkNotificationsReadAction.ActionId)
			.GetDynamicOptionsAsync(new DynamicOptionsContext
				{
					ParameterName = GitHubAction.AccountParameter,
					CurrentParameters = new Dictionary<string, object?>()
				},
				CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(first.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(unknown.ErrorCode, Is.EqualTo(ActionErrorCodes.NotFound));
			Assert.That(fixture.Http.Requests, Has.Count.EqualTo(1));
			Assert.That(options.Options.Select(option => option.Value), Is.EqualTo(new[] { EntryId }));
		});
	}

	private static string[] Strings(JsonElement array)
	{
		return [.. array.EnumerateArray().Select(item => item.GetString()!)];
	}

	private sealed class Fixture
	{
		public Fixture(bool enterprise = false, GitHubTokenKind tokenKind = GitHubTokenKind.Classic)
		{
			var endpoints = enterprise
				? GitHubEndpoints.ForEnterprise(new Uri("https://ghe.example.test"))
				: GitHubEndpoints.GitHubCom;
			Target = new FakeActionTarget(GitHubTestClients.Client(Http, endpoints: endpoints), Browser, UserVariables)
			{
				Accounts =
				[
					new GitHubAccountSnapshot
					{
						EntryId = EntryId,
						Title = "Work",
						VariableKey = "work",
						Endpoints = endpoints,
						Login = "octocat",
						TokenKind = tokenKind,
						Connection = GitHubConnection.Connected
					}
				]
			};
			Actions = GitHubActions.Create(Target);
		}

		public GitHubHttpHandler Http { get; } = new();

		public FakeHostBrowser Browser { get; } = new();

		public RecordingUserVariables UserVariables { get; } = new();

		public FakeActionTarget Target { get; }

		public IReadOnlyList<IActionDefinition> Actions { get; }

		public IDynamicOptionsActionDefinition Action(string id)
		{
			return (IDynamicOptionsActionDefinition)Actions.Single(action => action.Id == id);
		}

		public Task<ActionResult> RunAsync(string id, Dictionary<string, object> parameters)
		{
			return Action(id).CreateExecutor().ExecuteAsync(new ActionExecutionContext { Parameters = parameters });
		}

		public async Task<string?> OpenAsync(string id, Dictionary<string, object> parameters)
		{
			var before = Browser.Opened.Count;
			var result = await RunAsync(id, parameters);
			if (result.Status != ActionResultStatus.Succeeded || Browser.Opened.Count == before)
			{
				return $"failed: {result.ErrorCode}";
			}

			return Uri.UnescapeDataString(Browser.Opened.Last().AbsoluteUri);
		}
	}

	private sealed class FakeActionTarget(IGitHubClient client, IHostBrowser browser, IUserVariableApi userVariables)
		: IGitHubActionTarget
	{
		public List<Func<GitHubDemand, bool>> Refreshed { get; } = [];

		public List<(string EntryId, string Repository, long RunId)> Watched { get; } = [];

		public IReadOnlyList<GitHubAccountSnapshot> Accounts { get; init; } = [];

		public IHostBrowser Browser => browser;

		public IUserVariableApi UserVariables => userVariables;

		public IVariableApi? Variables => null;

		public IGitHubClient? ClientFor(string entryId)
		{
			return entryId == EntryId ? client : null;
		}

		public void Refresh(string entryId, GitHubDemand? demand = null)
		{
		}

		public void RefreshWhere(string entryId, Func<GitHubDemand, bool> predicate)
		{
			Refreshed.Add(predicate);
		}

		public void WatchRun(string entryId, string repository, long runId)
		{
			Watched.Add((entryId, repository, runId));
		}
	}

	private sealed class RecordingUserVariables : IUserVariableApi
	{
		public List<(string Name, string? Value)> Writes { get; } = [];

		public Task<UserVariableWriteResult> ApplyAsync(
			string name,
			string? ownerWidgetId,
			UserVariableOperation operation,
			string? value,
			CancellationToken cancellationToken = default)
		{
			Writes.Add((name, value));
			return Task.FromResult(UserVariableWriteResult.Applied());
		}
	}
}
