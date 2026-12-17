using MacroDeck.Plugin.Protocol.Capabilities.AiAgents;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Sdk.AiAgents;
using MacroDeckHost.Application.AiAgents;
using static MacroDeckHost.Tests.UnitTests.AiAgents.AiAgentTesting;

namespace MacroDeckHost.Tests.UnitTests.AiAgents;

[TestFixture]
public class AiAgentHubTests
{
	private FakeAiAgents _a = null!;
	private FakeAiAgents _b = null!;
	private AiAgentWorld _world = null!;

	[SetUp]
	public void SetUp()
	{
		_a = new FakeAiAgents("app.a")
		{
			Sessions = [Session("main")],
			Requests = [Request("r1") with { SessionId = "main" }],
			Accounts = [Account("personal", new AiAgentUsageLimit { Id = "week", Name = "Week", UsedPercent = 40 })]
		};
		_b = new FakeAiAgents("app.b") { Sessions = [Session("main")], Requests = [Request("r1")] };
		_world = new AiAgentWorld(_a, _b);
	}

	[TearDown]
	public void TearDown()
	{
		_world.Dispose();
	}

	[Test]
	public async Task Equal_ids_of_two_providers_stay_apart_and_a_request_belongs_to_the_session_of_its_provider()
	{
		await _world.SyncAsync();

		var snapshot = _world.Hub.Snapshot;
		Assert.Multiple(() =>
		{
			Assert.That(snapshot.Sessions.Select(session => session.Ref),
				Is.EqualTo(new[] { "app.a::main", "app.b::main" }));
			Assert.That(snapshot.Requests.Select(request => (request.Ref, request.SessionRef)),
				Is.EqualTo(new (string, string?)[] { ("app.a::r1", "app.a::main"), ("app.b::r1", null) }));
			Assert.That(snapshot.Accounts.Single().Limits.Single().Ref, Is.EqualTo("app.a::personal::week"));
		});
	}

	[Test]
	public async Task A_plugin_contributes_only_the_features_it_described()
	{
		var plugin = new FakeRemoteAiAgents("com.example.usage", AiAgentFeatures.Usage)
		{
			Sessions = [Session("hidden") with { AcceptsPrompts = true }],
			Requests = [Request("hidden")],
			Accounts = [Account("team")]
		};
		using var world = new AiAgentWorld(plugin);

		await world.SyncAsync();

		var provider = world.Hub.Snapshot.Providers.Single();
		Assert.Multiple(() =>
		{
			Assert.That((provider.HasSessions, provider.HasInteractions, provider.HasUsage),
				Is.EqualTo((false, false, true)));
			Assert.That(world.Hub.Snapshot.Sessions, Is.Empty);
			Assert.That(world.Hub.Snapshot.Requests, Is.Empty);
			Assert.That(world.Hub.Snapshot.Accounts.Single().Ref, Is.EqualTo("com.example.usage::team"));
			Assert.That(plugin.RequestReads, Is.Zero);
		});
	}

	[Test]
	public async Task Sessions_of_a_plugin_without_session_control_take_no_prompts_and_offer_no_controls()
	{
		var plugin = new FakeRemoteAiAgents("com.example.agent", AiAgentFeatures.Sessions)
		{
			Sessions =
			[
				Session("s1") with { AcceptsPrompts = true, SupportedControls = [AiAgentSessionControl.Stop] }
			]
		};
		using var world = new AiAgentWorld(plugin);

		await world.SyncAsync();

		var session = world.Hub.Snapshot.Sessions.Single();
		Assert.That(session.AcceptsPrompts, Is.False);
		Assert.That(session.Controls, Is.Empty);
	}

	[Test]
	public async Task A_provider_that_never_answers_holds_up_neither_the_other_one_nor_the_expiry_of_its_requests()
	{
		var never = new TaskCompletionSource();
		_a.BeforeRequests = () => never.Task;
		_b.Requests = [Request("r1") with { ExpiresAt = Noon.AddMinutes(1) }];

		var hanging = _world.Hub.RefreshAsync("app.a", AiAgentDataSection.Requests);
		await _world.SyncAsync("app.b");
		var listed = _world.Hub.Snapshot.Requests.Select(request => request.Ref).ToList();
		_world.Time.Now = Noon.AddMinutes(1);
		_world.Time.Advance(TimeSpan.FromMilliseconds(1));

		Assert.Multiple(() =>
		{
			Assert.That(listed, Is.EqualTo(new[] { "app.b::r1" }));
			Assert.That(_world.Hub.Snapshot.Requests, Is.Empty, "expired without another read");
			Assert.That(_b.RequestReads, Is.EqualTo(1));
		});

		never.SetResult();
		await _world.PumpAsync(hanging);
	}

	[Test]
	public async Task A_read_that_ignores_its_timeout_is_given_up_and_not_started_again_until_it_returned()
	{
		var never = new TaskCompletionSource();
		_a.BeforeRequests = () => never.Task;
		var hanging = _world.Hub.RefreshAsync("app.a", AiAgentDataSection.Requests);
		await _world.PumpUntilAsync(() => _a.RequestReads == 1, "The requests were never read.");

		_world.Time.Advance(AiAgentHub.ReadTimeout);
		await _world.PumpAsync(hanging);
		await _world.SyncAsync("app.a", AiAgentDataSection.Requests);
		var readsWhileHanging = _a.RequestReads;

		never.SetResult();
		await _world.PumpUntilAsync(() => _world.Hub.Snapshot.Requests.Count == 1,
			"The requests never came back after the hanging read returned.");

		Assert.That(readsWhileHanging, Is.EqualTo(1));
	}

	[Test]
	public async Task A_failed_session_read_keeps_the_last_sessions_marked_and_recovers_on_its_own()
	{
		await _world.SyncAsync();
		_a.BeforeSessions = () => throw new HttpRequestException("offline");

		await _world.SyncAsync("app.a");
		var failed = _world.Hub.Snapshot;
		_a.BeforeSessions = null;
		_world.Time.Advance(AiAgentHub.RetryDelay);
		await _world.PumpUntilAsync(() => !_world.Hub.Snapshot.FindSession("app.a::main")!.IsStale,
			"The sessions were never read again.");

		Assert.Multiple(() =>
		{
			Assert.That(failed.FindSession("app.a::main")!.IsStale, Is.True);
			Assert.That(failed.FindSession("app.b::main")!.IsStale, Is.False);
			Assert.That(failed.FindRequest("app.a::r1"), Is.Not.Null, "requests are a section of their own");
			Assert.That(failed.Accounts.Single().IsStale, Is.False);
		});
	}

	[Test]
	public async Task A_provider_that_stays_unreachable_is_retried_once_and_then_left_to_the_next_refresh()
	{
		_a.BeforeRequests = () => throw new HttpRequestException("offline");
		await _world.SyncAsync("app.a", AiAgentDataSection.Requests);

		_world.Time.Advance(AiAgentHub.RetryDelay);
		await _world.PumpUntilAsync(() => _a.RequestReads == 2, "The failed read was never retried.");
		await _world.PumpUntilAsync(() => _world.Time.ActiveDueTimes.Count == 0, "Another retry is planned.");

		await _world.SyncAsync("app.a", AiAgentDataSection.Requests);
		Assert.That(_a.RequestReads, Is.EqualTo(3));
		Assert.That(_world.Time.ActiveDueTimes, Is.Not.Empty, "a new failure gets its own retry");
	}

	[TestCase(AiAgentRequestKind.Approval)]
	[TestCase(AiAgentRequestKind.Confirmation)]
	public async Task A_request_that_lost_all_of_its_own_options_cannot_be_answered(AiAgentRequestKind kind)
	{
		_a.Requests = [Request("own", kind, "allow once", "deny it"), Request("plain", kind)];

		await _world.SyncAsync("app.a");
		var report = await _world.RespondAsync("app.a::own", AiAgentResponseKind.Approve);

		Assert.Multiple(() =>
		{
			Assert.That(_world.Hub.Snapshot.FindRequest("app.a::own")!.IsAnswerable, Is.False);
			Assert.That(_world.Hub.Snapshot.FindRequest("app.a::plain")!.IsAnswerable, Is.True);
			Assert.That(report.Outcome, Is.Not.EqualTo(AiAgentCommandOutcome.Accepted));
			Assert.That(_a.Responses, Is.Empty);
		});
	}

	[Test]
	public async Task Requests_that_can_no_longer_be_read_are_withdrawn()
	{
		await _world.SyncAsync();
		_a.BeforeRequests = () => throw new HttpRequestException("offline");

		await _world.SyncAsync("app.a");

		Assert.That(_world.Hub.Snapshot.Requests.Select(request => request.Ref), Is.EqualTo(new[] { "app.b::r1" }));
	}

	[Test]
	public async Task A_read_from_before_the_connection_was_lost_restores_no_request()
	{
		var release = new TaskCompletionSource();
		await _world.SyncAsync();
		_a.BeforeRequests = () => release.Task;
		var late = _world.Hub.RefreshAsync("app.a", AiAgentDataSection.Requests);
		await _world.PumpUntilAsync(() => _a.RequestReads == 2, "The requests were never read.");

		_world.Hub.Withdraw("app.a");
		var lost = _world.Hub.Snapshot;
		release.SetResult();
		await _world.PumpAsync(late);

		Assert.Multiple(() =>
		{
			Assert.That(lost.FindRequest("app.a::r1"), Is.Null);
			Assert.That(lost.FindSession("app.a::main")!.IsStale, Is.True, "the session stays, marked");
			Assert.That(_world.Hub.Snapshot.FindRequest("app.a::r1"), Is.Null);
		});
	}

	[Test]
	public async Task A_disabled_provider_disappears_and_comes_back_once_it_is_enabled_again()
	{
		await _world.SyncAsync();

		_world.Integrations.SetEnabled("app.a", false);
		_world.Hub.Withdraw("app.a");
		var disabled = _world.Hub.Snapshot;
		_world.Integrations.SetEnabled("app.a", true);
		await _world.SyncAsync("app.a");

		Assert.Multiple(() =>
		{
			Assert.That(disabled.Providers.Select(provider => provider.IntegrationId),
				Is.EqualTo(new[] { "app.b" }));
			Assert.That(disabled.Sessions.Select(session => session.Ref), Is.EqualTo(new[] { "app.b::main" }));
			Assert.That(_world.Hub.Snapshot.FindRequest("app.a::r1"), Is.Not.Null);
		});
	}

	[Test]
	public async Task A_request_without_a_message_or_option_descriptions_is_not_marked_shortened()
	{
		string? missing = null;
		_a.Requests =
		[
			Request("r1", AiAgentRequestKind.SingleChoice, "a", "b") with { Message = missing }
		];
		_a.Requests =
		[
			_a.Requests[0] with
			{
				Options = [.. _a.Requests[0].Options.Select(option => option with { Description = missing })]
			}
		];

		await _world.SyncAsync("app.a");

		Assert.That(_world.Hub.Snapshot.Requests.Single().Request.IsTruncated, Is.False);
	}

	[Test]
	public async Task A_session_icon_is_kept_only_when_it_names_a_bundled_plugin_icon()
	{
		_a.Sessions =
		[
			Session("pack") with { Icon = AiAgentIcon.PluginIcon("brand", "codex") },
			Session("url") with { Icon = new AiAgentIcon("url", "https://example.com/icon.png") },
			Session("broken") with { Icon = new AiAgentIcon(AiAgentIcon.PluginIconType, "../../etc") }
		];

		await _world.SyncAsync("app.a");

		var icons = _world.Hub.Snapshot.Sessions.ToDictionary(entry => entry.Session.Id, entry => entry.Session.Icon);
		Assert.That(icons,
			Is.EqualTo(new Dictionary<string, AiAgentIcon?>
			{
				["pack"] = AiAgentIcon.PluginIcon("brand", "codex"),
				["url"] = null,
				["broken"] = null
			}));
	}

	[Test]
	public async Task Invalid_and_repeated_ids_are_left_out_and_shortened_requests_are_marked()
	{
		_a.Requests =
		[
			Request("same") with { Title = "first" },
			Request("same") with { Title = "second" },
			Request("not::valid"),
			Request("long") with { Message = new string('m', ProtocolLimits.MaxAiAgentRequestMessageLength + 1) }
		];

		await _world.SyncAsync("app.a");

		var requests = _world.Hub.Snapshot.Requests;
		Assert.Multiple(() =>
		{
			Assert.That(requests.Select(request => request.Request.Id), Is.EqualTo(new[] { "same", "long" }));
			Assert.That(requests[0].Request.Title.Literal, Is.EqualTo("first"));
			Assert.That(requests[0].Request.IsTruncated, Is.False);
			Assert.That(requests[0].Request.Message, Is.Null);
			Assert.That(requests[1].Request.IsTruncated, Is.True);
		});
	}

	[Test]
	public async Task More_requests_than_the_host_lists_are_reported()
	{
		_a.Requests =
		[
			.. Enumerable.Range(0, ProtocolLimits.MaxAiAgentRequests + 1).Select(index => Request($"r{index}"))
		];

		await _world.SyncAsync();

		var providers = _world.Hub.Snapshot.Providers;
		Assert.That(providers.Select(provider => provider.HasMoreRequests), Is.EqualTo(new[] { true, false }));
	}

	[Test]
	public async Task Usage_is_read_again_when_a_limit_resets()
	{
		_a.Accounts =
		[
			Account("personal", new AiAgentUsageLimit { Id = "week", Name = "Week", ResetsAt = Noon.AddHours(1) })
		];
		await _world.SyncAsync();

		_world.Time.Now = Noon.AddHours(1);
		_world.Time.Advance(TimeSpan.FromMilliseconds(1));

		await _world.PumpUntilAsync(() => _a.UsageReads == 2, "The usage was not read again after the reset.");
	}

	[Test]
	public async Task A_change_is_followed_on_the_instance_that_is_registered_now()
	{
		_world.Registry.ReconcileSubscriptions();
		var replacement = new FakeAiAgents("app.a") { Sessions = [Session("new")] };
		await _world.Integrations.UnregisterAsync("app.a");
		await _world.Integrations.RegisterAsync(replacement);
		_world.Registry.ReconcileSubscriptions();

		_a.RaiseChanged();
		replacement.RaiseChanged(AiAgentDataSection.Sessions);

		await _world.PumpUntilAsync(() => _world.Hub.Snapshot.FindSession("app.a::new") is not null,
			"The change of the new instance was not followed.");
		Assert.That(replacement.RequestReads, Is.Zero, "only the changed section is read");
	}
}
