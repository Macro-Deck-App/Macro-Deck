using System.Net;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeckHost.Integrations.GitHub.Auth;
using MacroDeckHost.Integrations.GitHub.Configuration;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubConfigFlowTests
{
	private GitHubHttpHandler _http = null!;
	private FakeDeviceFlowClient _device = null!;
	private List<TimeSpan> _delays = null!;
	private List<GitHubConnectionSettings> _connections = null!;
	private GitHubConfigFlow _flow = null!;

	[SetUp]
	public void SetUp()
	{
		_http = new GitHubHttpHandler
		{
			Respond = request => request.Authorization == "Bearer rejected"
				? GitHubHttpHandler.Json(HttpStatusCode.Unauthorized, """{"message":"Bad credentials"}""")
				: GitHubHttpHandler.Json(HttpStatusCode.OK, GitHubTestClients.ViewerJson, ("X-OAuth-Scopes", "repo"))
		};
		_device = new FakeDeviceFlowClient();
		_delays = [];
		_connections = [];
		_flow = new GitHubConfigFlow(settings =>
			{
				_connections.Add(settings);
				return GitHubTestClients.Client(_http, endpoints: settings.Endpoints, token: settings.Token);
			},
			() => _device,
			(delay, _) =>
			{
				_delays.Add(delay);
				return Task.CompletedTask;
			});
	}

	[TearDown]
	public void TearDown()
	{
		_http.Dispose();
	}

	[TestCase(false, false, false, false, "read:user read:org notifications")]
	[TestCase(true, false, false, false, "read:user read:org notifications repo")]
	[TestCase(false, true, false, false, "read:user read:org notifications repo")]
	[TestCase(false, false, true, false, "read:user read:org notifications security_events")]
	[TestCase(true, false, true, false, "read:user read:org notifications repo")]
	[TestCase(false, false, false, true, "read:user read:org notifications read:project")]
	[TestCase(false, true, false, true, "read:user read:org notifications repo read:project")]
	public async Task The_device_login_requests_only_the_scopes_the_toggles_need(
		bool privateRepositories,
		bool writeActions,
		bool securityAlerts,
		bool projects,
		string expected)
	{
		var result = await SubmitAccountAsync(Account(privateRepositories: privateRepositories,
			writeActions: writeActions,
			securityAlerts: securityAlerts,
			projects: projects));

		Assert.Multiple(() =>
		{
			Assert.That(result.NextStep?.StepId, Is.EqualTo("link"));
			Assert.That(_device.RequestedScopes.Single(), Is.EqualTo(expected));
			Assert.That(_device.RequestedClientIds.Single(), Is.EqualTo(GitHubDeviceFlowClient.BuiltInClientId));
		});
	}

	[Test]
	public void A_scope_covers_the_scopes_github_documents_it_implies()
	{
		Assert.Multiple(() =>
		{
			Assert.That(GitHubScopes.Covers(["repo"], "public_repo"), Is.True);
			Assert.That(GitHubScopes.Covers(["repo"], "security_events"), Is.True);
			Assert.That(GitHubScopes.Covers(["project"], "read:project"), Is.True);
			Assert.That(GitHubScopes.Covers(["admin:org"], "read:org"), Is.True);
			Assert.That(GitHubScopes.Covers(["public_repo"], "repo"), Is.False);
			Assert.That(GitHubScopes.Covers(["read:project"], "project"), Is.False);
		});
	}

	[Test]
	public async Task A_pending_then_slowed_down_login_waits_longer_and_finishes_with_the_granted_token()
	{
		_device.Polls.Enqueue(new GitHubDevicePoll(GitHubDevicePollStatus.Pending));
		_device.Polls.Enqueue(new GitHubDevicePoll(GitHubDevicePollStatus.SlowDown));
		_device.Polls.Enqueue(new GitHubDevicePoll(GitHubDevicePollStatus.Success)
		{
			AccessToken = "gho_granted",
			Scopes = "read:user,read:org,notifications"
		});
		var context = new GitHubConfigContext(null);
		await _flow.StartAsync(context, CancellationToken.None);
		await _flow.SubmitAsync("account", Account(), context, CancellationToken.None);

		var linked = await LinkAsync(context);
		var done = await _flow.SubmitAsync("watch",
			new Dictionary<string, object?>
			{
				[GitHubConfigKeys.Repositories] = """["octocat/hello-world"]""",
				[GitHubConfigKeys.Workflows] = """[{"repository":"octocat/hello-world","workflow":"ci.yml"}]"""
			},
			context,
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(linked.NextStep?.StepId, Is.EqualTo("watch"));
			Assert.That(_delays, Is.EqualTo(new[] { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10) }));
			Assert.That(_connections[^1].Token, Is.EqualTo("gho_granted"));
			Assert.That(done.Kind, Is.EqualTo(ConfigFlowResultKind.Complete));
			Assert.That(done.Values![GitHubConfigKeys.Token].IsSecret, Is.True);
			Assert.That(done.Values[GitHubConfigKeys.Token].Value, Is.EqualTo("gho_granted"));
			Assert.That(done.Values[GitHubConfigKeys.Login].Value, Is.EqualTo("octocat"));
			Assert.That(done.Values[GitHubConfigKeys.TokenKind].Value, Is.EqualTo("oauth"));
			Assert.That(done.Values[GitHubConfigKeys.Scopes].Value, Does.Contain("repo"));
		});
	}

	[Test]
	public async Task An_expired_code_is_replaced_by_a_new_one()
	{
		_device.Polls.Enqueue(new GitHubDevicePoll(GitHubDevicePollStatus.Expired));
		var context = new GitHubConfigContext(null);
		await _flow.SubmitAsync("account", Account(), context, CancellationToken.None);

		var result = await LinkAsync(context);

		Assert.Multiple(() =>
		{
			Assert.That(result.NextStep?.StepId, Is.EqualTo("link"));
			Assert.That(_device.RequestedScopes, Has.Count.EqualTo(2));
			Assert.That(result.NextStep!.Instructions!.SelectMany(instruction => instruction.Values ?? [])
					.Select(value => value.Value),
				Does.Contain("ABCD-0002"));
		});
	}

	[Test]
	public async Task A_declined_login_returns_to_the_account_step_with_an_error()
	{
		_device.Polls.Enqueue(new GitHubDevicePoll(GitHubDevicePollStatus.Denied));
		var context = new GitHubConfigContext(null);
		await _flow.SubmitAsync("account", Account(), context, CancellationToken.None);

		var result = await LinkAsync(context);

		Assert.Multiple(() =>
		{
			Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Error));
			Assert.That(result.NextStep?.StepId, Is.EqualTo("account"));
			Assert.That(_connections, Is.Empty);
		});
	}

	[Test]
	public async Task A_personal_access_token_is_verified_against_the_user_endpoint()
	{
		var result = await SubmitAccountAsync(Account(GitHubConfigKeys.TokenMethod, "github_pat_example"));

		Assert.Multiple(() =>
		{
			Assert.That(result.NextStep?.StepId, Is.EqualTo("watch"));
			Assert.That(_http.To("/user").Single().Authorization, Is.EqualTo("Bearer github_pat_example"));
			Assert.That(_device.RequestedScopes, Is.Empty);
		});
	}

	[Test]
	public async Task A_rejected_personal_access_token_is_reported_on_the_token_field()
	{
		var result = await SubmitAccountAsync(Account(GitHubConfigKeys.TokenMethod, "rejected"));

		Assert.Multiple(() =>
		{
			Assert.That(result.Kind, Is.EqualTo(ConfigFlowResultKind.Error));
			Assert.That(result.FieldErrors!.Keys, Is.EqualTo(new[] { GitHubConfigKeys.Token }));
		});
	}

	[TestCase("http://ghe.example.com", true)]
	[TestCase("not a url", true)]
	[TestCase("http://localhost:8080", false)]
	[TestCase("https://ghe.example.com", false)]
	public async Task An_enterprise_address_must_be_https_unless_it_is_loopback(string url, bool rejected)
	{
		var result = await SubmitAccountAsync(Account(GitHubConfigKeys.TokenMethod,
			"ghp_example",
			enterpriseUrl: url));

		Assert.That(result.FieldErrors?.ContainsKey(GitHubConfigKeys.EnterpriseUrl) ?? false, Is.EqualTo(rejected));
	}

	[Test]
	public async Task A_device_login_on_an_enterprise_server_needs_its_own_client_id()
	{
		var without = await SubmitAccountAsync(Account(enterpriseUrl: "https://ghe.example.com"));
		var with = await SubmitAccountAsync(Account(enterpriseUrl: "https://ghe.example.com", clientId: "Iv1.own"));

		Assert.Multiple(() =>
		{
			Assert.That(without.FieldErrors!.Keys, Does.Contain(GitHubConfigKeys.ClientId));
			Assert.That(with.NextStep?.StepId, Is.EqualTo("link"));
			Assert.That(_device.RequestedClientIds, Is.EqualTo(new[] { "Iv1.own" }));
		});
	}

	private Task<ConfigFlowResult> LinkAsync(GitHubConfigContext context)
	{
		return _flow.SubmitAsync("link", new Dictionary<string, object?>(), context, CancellationToken.None);
	}

	private async Task<ConfigFlowResult> SubmitAccountAsync(Dictionary<string, object?> input)
	{
		var context = new GitHubConfigContext(null);
		await _flow.StartAsync(context, CancellationToken.None);
		return await _flow.SubmitAsync("account", input, context, CancellationToken.None);
	}

	private static Dictionary<string, object?> Account(
		string method = GitHubConfigKeys.DeviceMethod,
		string? token = null,
		bool privateRepositories = false,
		bool writeActions = false,
		bool securityAlerts = false,
		bool projects = false,
		string? enterpriseUrl = null,
		string? clientId = null)
	{
		return new Dictionary<string, object?>
		{
			[GitHubConfigKeys.Name] = "Work",
			[GitHubConfigKeys.Method] = method,
			[GitHubConfigKeys.Token] = token,
			[GitHubConfigKeys.PrivateRepositories] = privateRepositories,
			[GitHubConfigKeys.WriteActions] = writeActions,
			[GitHubConfigKeys.SecurityAlerts] = securityAlerts,
			[GitHubConfigKeys.Projects] = projects,
			[GitHubConfigKeys.EnterpriseUrl] = enterpriseUrl,
			[GitHubConfigKeys.ClientId] = clientId
		};
	}
}
