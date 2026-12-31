using System.Text.Json;
using MacroDeck.Sdk.AiAgents;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Testing;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Infrastructure.Integrations;
using MacroDeckHost.Infrastructure.SystemIntegrations.AiAgents;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using MacroDeckHost.Widgets.AiAgents;
using static MacroDeckHost.Tests.UnitTests.AiAgents.AiAgentTesting;
using static MacroDeckHost.Tests.UnitTests.Calendar.CalendarTree;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.AiAgents;

namespace MacroDeckHost.Tests.UnitTests.AiAgents;

[TestFixture]
public class AiAgentWidgetTests
{
	private static readonly string[] _widgetTypes =
	[
		AiAgentWidgetTypes.Overview, AiAgentWidgetTypes.Session, AiAgentWidgetTypes.Usage,
		AiAgentWidgetTypes.UsageLimit
	];

	private FakeAiAgents _agent = null!;
	private AiAgentWorld _world = null!;

	[SetUp]
	public async Task SetUp()
	{
		_agent = new FakeAiAgents("app.a")
		{
			ProviderName = "Agent A",
			Sessions =
			[
				Session("busy") with { Activity = "Editing files", LastActivityAt = Noon, Project = "Website" },
				Session("waiting") with { LastActivityAt = Noon.AddHours(-1), Project = "Backend" },
				Session("done", AiAgentSessionStatus.Completed) with { LastActivityAt = Noon.AddMinutes(-1) }
			],
			Requests = [Request("r1") with { SessionId = "waiting" }],
			Accounts =
			[
				Account("personal",
					new AiAgentUsageLimit
					{
						Id = "week", Name = "Weekly limit", Used = 30, Limit = 120, ResetsAt = Noon.AddHours(2)
					},
					new AiAgentUsageLimit { Id = "tokens", Name = "Tokens", Used = 1500, Unit = "tokens" })
			]
		};
		_world = new AiAgentWorld(_agent);
		await _world.SyncAsync();
	}

	[TearDown]
	public void TearDown()
	{
		_world.Dispose();
	}

	[Test]
	public async Task The_overview_puts_the_session_that_waits_for_the_user_first_and_hides_finished_ones()
	{
		await using var widget = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview, new { });
		await using var all = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview, new { showFinished = true });

		var texts = Texts(Narrow(widget));
		Assert.Multiple(() =>
		{
			Assert.That(texts.Where(text => text.StartsWith("Session ", StringComparison.Ordinal)).Distinct(),
				Is.EqualTo(new[] { "Session waiting", "Session busy" }));
			Assert.That(texts, Does.Contain("Request r1"), "the waiting session says what it asks");
			Assert.That(texts, Does.Contain("Editing files"));
			Assert.That(Text(Get(Narrow(widget), "count")), Is.EqualTo("1"));
			Assert.That(Texts(Narrow(all)), Does.Contain("Session done"));
		});
	}

	[Test]
	public async Task The_overview_shows_only_the_chosen_providers()
	{
		await _world.Integrations.RegisterAsync(new FakeAiAgents("app.b") { Sessions = [Session("other")] });
		await _world.SyncAsync();

		await using var widget
			= await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview, new { providers = new[] { "app.b" } });

		var texts = Texts(Narrow(widget));
		Assert.That(texts, Does.Contain("Session other"));
		Assert.That(texts, Does.Not.Contain("Session busy"));
	}

	[Test]
	public async Task Pressing_a_waiting_session_opens_its_request_on_the_client_that_pressed()
	{
		await using var widget = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview, new { });

		PressAs(widget, RowOf(widget, "app.a::waiting").Id, "tablet");
		PressAs(widget, RowOf(widget, "app.a::busy").Id, "phone");
		await _world.PumpUntilAsync(() => _world.Interactions.Opened.Count == 2, "No dialog was opened.");

		var opened = _world.Interactions.Opened;
		Assert.Multiple(() =>
		{
			Assert.That(opened.Select(entry => (entry.ClientId, entry.Modal.ViewId)),
				Is.EqualTo(new (string?, string)[]
				{
					("tablet", AiAgentDialogs.RequestViewId), ("phone", AiAgentDialogs.SessionViewId)
				}));
			Assert.That(opened[0].Modal.Data!["ref"].GetString(), Is.EqualTo("app.a::r1"));
			Assert.That(opened[1].Modal.Data!["ref"].GetString(), Is.EqualTo("app.a::busy"));
		});
	}

	[Test]
	public async Task The_widgets_follow_the_data_while_they_are_open()
	{
		await using var widget = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview, new { });
		var changes = 0;
		widget.Changed += (_, _) => Interlocked.Increment(ref changes);

		_agent.Requests = [];
		_agent.Sessions = [Session("later")];
		await _world.SyncAsync();

		Assert.That(Texts(Narrow(widget)), Does.Contain("Session later"));
		Assert.That(Texts(Narrow(widget)), Does.Not.Contain("Request r1"));
		Assert.That(changes, Is.Positive);
	}

	[Test]
	public async Task The_session_widget_steps_through_the_sessions_its_filter_matches()
	{
		await using var widget = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Session, new { });
		await using var backend
			= await _world.OpenWidgetAsync(AiAgentWidgetTypes.Session, new { project = "backend" });

		var first = Title(widget);
		PressAs(widget, Get(widget.BuildTree().Root, "next").Id);
		var second = Title(widget);

		Assert.Multiple(() =>
		{
			Assert.That(first, Is.EqualTo("Session waiting"));
			Assert.That(second, Is.EqualTo("Session busy"));
			Assert.That(Text(Get(widget.BuildTree().Root, "position")), Is.EqualTo("2/3"));
			Assert.That(Title(backend), Is.EqualTo("Session waiting"));
			Assert.That(Find(backend.BuildTree().Root, "next"), Is.Null, "nothing to step through");
		});
	}

	[Test]
	public async Task A_chosen_session_that_is_gone_is_not_replaced_by_another_one()
	{
		await using var widget = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Session,
			new { sessionMode = "chosen", session = "app.a::removed" });

		var root = widget.BuildTree().Root;
		Assert.That(Find(root, "title"), Is.Null);
		Assert.That(Texts(root), Does.Contain(Resolve(Strings.Dialog.SessionGone())));
	}

	[Test]
	public async Task The_usage_widget_derives_the_share_and_leaves_out_what_a_limit_does_not_know()
	{
		await using var widget = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Usage, new { });
		await using var remaining
			= await _world.OpenWidgetAsync(AiAgentWidgetTypes.Usage, new { value = "remaining" });

		Assert.Multiple(() =>
		{
			Assert.That(Texts(Narrow(widget)), Has.Some.Contains("25"), "30 of 120");
			Assert.That(Texts(Narrow(remaining)), Has.Some.Contains("75"));
			Assert.That(Texts(Narrow(widget)), Does.Contain("Tokens"));
			Assert.That(Texts(Narrow(widget)), Has.None.Contains("NaN"));
		});
	}

	[TestCaseSource(nameof(_widgetTypes))]
	public async Task A_provider_that_could_not_be_read_is_not_connected_rather_than_empty(string widgetType)
	{
		using var world = new AiAgentWorld(new FakeAiAgents("app.a")
		{
			BeforeSessions = () => throw new HttpRequestException("offline"),
			BeforeUsage = () => throw new HttpRequestException("offline")
		});
		await using var widget = await world.OpenWidgetAsync(widgetType, new { });

		await world.SyncAsync();

		Assert.That(Texts(widget.BuildTree().Root), Is.EqualTo(new[] { Resolve(Strings.Disconnected()) }));
	}

	[Test]
	public async Task A_provider_that_is_gone_before_its_first_read_is_not_connected()
	{
		using var world = new AiAgentWorld(new FakeAiAgents("app.a"));
		await using var widget = await world.OpenWidgetAsync(AiAgentWidgetTypes.Overview, new { });

		world.Hub.Withdraw("app.a");

		Assert.That(Texts(widget.BuildTree().Root), Is.EqualTo(new[] { Resolve(Strings.Disconnected()) }));
	}

	[Test]
	public async Task Sessions_whose_requests_cannot_be_read_are_marked_instead_of_looking_free_of_requests()
	{
		_agent.BeforeRequests = () => throw new HttpRequestException("offline");
		await _world.SyncAsync();

		await using var widget = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview, new { });

		Assert.That(Texts(Narrow(widget)), Does.Contain(Resolve(Strings.Disconnected())));
	}

	[Test]
	public async Task A_session_with_an_open_request_counts_as_waiting_whatever_its_provider_reports()
	{
		await using var waiting = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Session,
			new { statuses = new[] { "WaitingForUser" } });
		await using var running = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Session,
			new { statuses = new[] { "Running" } });
		await using var dialog = await _world.OpenDialogAsync(AiAgentDialogs.SessionViewId, "app.a::waiting");

		Assert.Multiple(() =>
		{
			Assert.That(Title(waiting), Is.EqualTo("Session waiting"));
			Assert.That(Title(running), Is.EqualTo("Session busy"));
			Assert.That(Find(running.BuildTree().Root, "next"), Is.Null, "the waiting session does not match");
			Assert.That(Texts(dialog.BuildTree().Root), Does.Contain(Resolve(Strings.Status.WaitingForUser())));
			Assert.That(Texts(dialog.BuildTree().Root), Does.Not.Contain(Resolve(Strings.Status.Running())));
		});
	}

	[Test]
	public async Task Limits_of_the_same_name_say_which_model_or_session_they_apply_to()
	{
		_agent.Accounts =
		[
			Account("personal",
				new AiAgentUsageLimit { Id = "a", Name = "Weekly", UsedPercent = 10, Model = "Large" },
				new AiAgentUsageLimit { Id = "b", Name = "Weekly", UsedPercent = 20, SessionId = "busy" })
		];
		await _world.SyncAsync();

		await using var usage = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Usage, new { });
		await using var limit
			= await _world.OpenWidgetAsync(AiAgentWidgetTypes.UsageLimit, new { limit = "app.a::personal::b" });

		Assert.Multiple(() =>
		{
			Assert.That(Texts(Narrow(usage)), Is.SupersetOf(new[] { "Large", "Session busy" }));
			Assert.That(Texts(Wide(usage)), Is.SupersetOf(new[] { "Large", "Session busy" }));
			Assert.That(Texts(limit.BuildTree().Root), Does.Contain("Session busy"));
		});
	}

	[Test]
	public async Task Limits_of_the_same_name_name_their_account_in_a_narrow_usage_widget()
	{
		_agent.Accounts =
		[
			Account("personal", new AiAgentUsageLimit { Id = "week", Name = "Weekly", UsedPercent = 25 }),
			Account("work", new AiAgentUsageLimit { Id = "week", Name = "Weekly", UsedPercent = 75 })
		];
		await _world.SyncAsync();

		await using var usage = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Usage, new { });

		Assert.That(Texts(Narrow(usage)), Is.SupersetOf(new[] { "Account personal", "Account work" }));
	}

	[TestCase("ring")]
	[TestCase("bar")]
	public async Task A_single_limit_says_whether_its_percentage_is_used_or_left(string style)
	{
		_agent.Accounts =
			[Account("personal", new AiAgentUsageLimit { Id = "week", Name = "Weekly", UsedPercent = 10 })];
		await _world.SyncAsync();

		await using var used = await _world.OpenWidgetAsync(AiAgentWidgetTypes.UsageLimit, new { style });
		await using var left
			= await _world.OpenWidgetAsync(AiAgentWidgetTypes.UsageLimit, new { style, value = "remaining" });

		Assert.Multiple(() =>
		{
			Assert.That(Texts(used.BuildTree().Root), Is.SupersetOf(new[] { "10%", Resolve(Strings.UsedLabel()) }));
			Assert.That(Texts(left.BuildTree().Root), Is.SupersetOf(new[] { "90%", Resolve(Strings.LeftLabel()) }));
		});
	}

	[Test]
	public async Task Only_outdated_usage_says_when_it_was_last_updated()
	{
		_agent.Accounts =
		[
			Account("personal", new AiAgentUsageLimit { Id = "week", Name = "Weekly", UsedPercent = 10 }) with
			{
				UpdatedAt = Noon.AddMinutes(-5)
			}
		];
		await _world.SyncAsync();
		await using var widget = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Usage, new { });
		var current = Texts(Wide(widget));

		_agent.BeforeUsage = () => throw new HttpRequestException("offline");
		await _world.SyncAsync();

		Assert.That(current, Has.None.Contains("11:55"));
		Assert.That(Texts(Wide(widget)), Has.Some.Contains("11:55"));
		Assert.That(Texts(Wide(widget)), Does.Contain(Resolve(Strings.Disconnected())));
	}

	[Test]
	public async Task An_amount_names_its_unit_and_the_total_follows_from_used_and_remaining()
	{
		_agent.Accounts =
		[
			Account("personal",
				new AiAgentUsageLimit { Id = "pages", Name = "Pages", Used = 30, Remaining = 90, Unit = "pages" },
				new AiAgentUsageLimit { Id = "open", Name = "Open", Used = 1500, Unit = "pages" })
		];
		await _world.SyncAsync();

		await using var widget = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Usage, new { });

		Assert.Multiple(() =>
		{
			Assert.That(Texts(Wide(widget)), Does.Contain("30 / 120 pages"));
			Assert.That(Texts(Wide(widget)), Has.Some.Contains("25"));
			Assert.That(Texts(Narrow(widget)),
				Has.Some.Matches<string>(text
					=> text!.StartsWith('1') && text.EndsWith(" pages", StringComparison.Ordinal)));
		});
	}

	[TestCase("ring", "ringLayout")]
	[TestCase("bar", "barLayout")]
	public async Task The_usage_limit_widget_shows_the_chosen_limit_in_the_chosen_style(string style, string layout)
	{
		await using var widget = await _world.OpenWidgetAsync(AiAgentWidgetTypes.UsageLimit,
			new { limit = "app.a::personal::week", style, value = "used" });

		var root = widget.BuildTree().Root;
		Assert.That(Find(root, layout), Is.Not.Null);
		Assert.That(Texts(root), Has.Some.Contains("25"));
	}

	[Test]
	public async Task A_provider_with_usage_only_shows_no_session_or_request_controls_anywhere()
	{
		using var world = new AiAgentWorld(new FakeRemoteAiAgents("com.example.usage", "usage")
		{
			Sessions = [Session("hidden")], Requests = [Request("hidden")], Accounts = [Account("team")]
		});
		await world.SyncAsync();

		await using var overview = await world.OpenWidgetAsync(AiAgentWidgetTypes.Overview, new { });
		await using var session = await world.OpenWidgetAsync(AiAgentWidgetTypes.Session, new { });

		Assert.That(Flatten(overview.BuildTree().Root).Where(IsInteractive), Is.Empty);
		Assert.That(Flatten(session.BuildTree().Root).Where(IsInteractive), Is.Empty);
	}

	[TestCaseSource(nameof(_widgetTypes))]
	public async Task A_gallery_sample_draws_example_data_and_reacts_to_nothing(string widgetType)
	{
		await using var sample = await _world.OpenWidgetAsync(widgetType, new { }, true);

		var root = sample.BuildTree().Root;
		Assert.Multiple(() =>
		{
			Assert.That(Flatten(root).Where(IsInteractive), Is.Empty);
			Assert.That(Texts(root), Is.Not.Empty);
			Assert.That(Texts(root), Has.None.StartsWith("Session waiting"), "no real data in a sample");
		});
	}

	[TestCaseSource(nameof(_widgetTypes))]
	public async Task The_editor_preview_reacts_to_nothing(string widgetType)
	{
		var surface = Calendar.CalendarWidgetHarness.WidgetSurface(widgetType, new { }) with
		{
			Kind = MacroDeck.Ui.Model.Surfaces.UiSurfaceKinds.Preview
		};
		await using var preview = (await _world.Provider.CreateSessionAsync(
			new UiSessionRequest { Surface = surface, UiModelVersion = 1 },
			CancellationToken.None))!;

		Assert.That(Flatten(preview.BuildTree().Root).Where(IsInteractive), Is.Empty);
	}

	[Test]
	public async Task Every_widget_type_is_registered_with_defaults_its_own_schema_accepts()
	{
		var registry = TestWidgetTypeProviders.Registry();
		await new WidgetTypeProviderHost(registry, TimeProvider.System, Serilog.Core.Logger.None)
			.StartAsync(new AiAgentsIntegration());
		var schemas = new WidgetDataSchemaProvider(registry);

		Assert.Multiple(() =>
		{
			foreach (var widgetType in _widgetTypes)
			{
				Assert.That(registry.TryResolve(widgetType, out var registered), Is.True, widgetType);
				Assert.That(schemas.TryGet(widgetType, out var schema), Is.True, widgetType);
				Assert.That(WidgetDataSchema.Validate(schema!,
						JsonElement.Parse(registered.Descriptor.DefaultData!)),
					Is.Empty,
					widgetType);
			}
		});
	}

	[Test]
	public async Task Answering_is_allowed_until_the_configuration_turns_it_off()
	{
		var empty = JsonSerializer.SerializeToElement(new { });
		var overview = UiTestHost.Render(AiAgentWidgetConfigViews.Overview(empty, _world.Hub.Snapshot));
		var session = UiTestHost.Render(AiAgentWidgetConfigViews.Session(empty, _world.Hub.Snapshot));
		await overview.SettleAsync();
		await session.SettleAsync();

		Assert.Multiple(() =>
		{
			Assert.That(overview.ById(AiAgentWidgetTypes.AllowAnswersKey).Flag(UiConfigProperties.Value), Is.True);
			Assert.That(session.ById(AiAgentWidgetTypes.AllowAnswersKey).Flag(UiConfigProperties.Value), Is.True);
		});
	}

	[Test]
	public async Task The_limit_picker_offers_every_limit_of_every_account()
	{
		var host = UiTestHost.Render(AiAgentWidgetConfigViews.UsageLimit(JsonSerializer.SerializeToElement(new { }),
			_world.Hub.Snapshot));
		await host.SettleAsync();

		var values = host.ById(AiAgentWidgetTypes.LimitKey)
			.Property(UiConfigProperties.Options)!.Value.EnumerateArray()
			.Select(option => option.GetProperty("value").GetString())
			.ToList();

		Assert.That(values, Is.SupersetOf(new[] { "app.a::personal::week", "app.a::personal::tokens" }));
	}

	[Test]
	public async Task A_session_shows_the_icon_of_its_integration_unless_it_names_one_of_its_own()
	{
		var brand = new UiResource { ResourceId = "plugin-icons.app.i.brand.codex" };
		_world.PluginIcons.Icons[("app.i", "brand", "codex")] = brand;
		await _world.Integrations.RegisterAsync(new FakeIconAgents("app.i")
		{
			Sessions =
			[
				Session("plain"),
				Session("own") with { Icon = AiAgentIcon.PluginIcon("brand", "codex") },
				Session("unknown") with { Icon = AiAgentIcon.PluginIcon("brand", "missing") }
			]
		});
		await _world.SyncAsync();

		await using var widget = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview,
			new { providers = new[] { "app.i" } });
		await _world.PumpUntilAsync(() => IconOf(widget, "app.i::own") == brand.ResourceId,
			"The session's own icon never replaced the integration's.");

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(IconOf(widget, "app.i::plain"), Does.StartWith(AiAgentWidgetTypes.OwnerId + ".integration."));
			Assert.That(IconOf(widget, "app.i::unknown"), Is.EqualTo(IconOf(widget, "app.i::plain")));
			await using var plain = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview,
				new { providers = new[] { "app.a" } });
			Assert.That(Find(RowOf(plain, "app.a::busy"), "icon"),
				Is.Null,
				"an integration without an icon shows none");

			await using var session = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Session,
				new { providers = new[] { "app.i" }, agents = Array.Empty<string>() });
			Assert.That(Find(session.BuildTree().Root, "icon"), Is.Not.Null, "the session widget shows it too");
		});
	}

	[Test]
	public async Task A_plugin_registered_again_with_a_new_icon_shows_the_new_one()
	{
		await _world.Integrations.RegisterAsync(new FakeIconAgents("app.i") { Sessions = [Session("plain")] });
		await _world.SyncAsync();
		await using var before = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview,
			new { providers = new[] { "app.i" } });
		var old = IconHashOf(before, "app.i::plain");

		await _world.Integrations.UnregisterAsync("app.i");
		await _world.Integrations.RegisterAsync(new FakeIconAgents("app.i")
		{
			Sessions = [Session("plain")],
			Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><circle r=\"4\"/></svg>"
		});
		await _world.SyncAsync();
		await using var after = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview,
			new { providers = new[] { "app.i" } });

		Assert.That(IconHashOf(after, "app.i::plain"), Is.Not.Null.And.Not.EqualTo(old));
	}

	[Test]
	public async Task The_overview_and_the_session_widget_can_show_only_the_chosen_agents()
	{
		_agent.Sessions =
		[
			Session("claude") with { AgentName = "Claude" },
			Session("codex") with { AgentName = "Codex", LastActivityAt = Noon }
		];
		_agent.Requests = [Request("r1") with { SessionId = "codex" }];
		await _world.SyncAsync();

		await using var overview
			= await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview, new { agents = new[] { "Claude" } });
		await using var session
			= await _world.OpenWidgetAsync(AiAgentWidgetTypes.Session, new { agents = new[] { "Claude" } });

		var texts = Texts(Narrow(overview));
		Assert.Multiple(() =>
		{
			Assert.That(texts, Does.Contain("Session claude"));
			Assert.That(texts, Does.Not.Contain("Session codex"));
			Assert.That(texts, Does.Not.Contain("Request r1"), "a request of another agent is not shown");
			Assert.That(Find(Narrow(overview), "count"), Is.Null, "nor counted");
			Assert.That(Title(session), Is.EqualTo("Session claude"));
			Assert.That(Find(session.BuildTree().Root, "next"), Is.Null, "only one session matches");
		});
	}

	[Test]
	public async Task The_widgets_take_the_colour_of_the_provider_unless_the_widget_sets_one()
	{
		var tinted = new FakeAiAgents("app.t")
		{
			AccentColor = "#d97757",
			Sessions = [Session("busy")],
			Accounts = [Account("team", new AiAgentUsageLimit { Id = "week", Name = "Weekly", Used = 10, Limit = 100 })]
		};
		await _world.Integrations.RegisterAsync(tinted);
		await _world.SyncAsync();

		await using var overview
			= await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview, new { providers = new[] { "app.t" } });
		await using var custom = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview,
			new { providers = new[] { "app.t" }, accentColor = "#00ff00" });
		await using var limit = await _world.OpenWidgetAsync(AiAgentWidgetTypes.UsageLimit,
			new { limit = "app.t::team::week" });
		await using var ours = await _world.OpenWidgetAsync(AiAgentWidgetTypes.Overview,
			new { providers = new[] { "app.a" } });

		Assert.Multiple(() =>
		{
			Assert.That(Prop(Get(RowOf(overview, "app.t::busy"), "dot"), UiComponentProperties.Color),
				Is.EqualTo("#d97757"));
			Assert.That(Prop(Get(RowOf(custom, "app.t::busy"), "dot"), UiComponentProperties.Color),
				Is.EqualTo("#00ff00"));
			Assert.That(Prop(Get(limit.BuildTree().Root, "ring"), UiComponentProperties.LevelColor),
				Is.EqualTo("#d97757"));
			Assert.That(Prop(Get(RowOf(ours, "app.a::busy"), "dot"), UiComponentProperties.Color),
				Is.EqualTo(AiAgentText.AccentColor),
				"a provider without a colour keeps the default");
		});
	}

	private static string? IconOf(IUiSession session, string sessionRef)
	{
		return Find(RowOf(session, sessionRef), "icon") is { } icon
			&& icon.Properties.TryGetValue(UiComponentProperties.Source, out var source)
			&& source.TryGetProperty("resourceId", out var id)
				? id.GetString()
				: null;
	}

	private static string? IconHashOf(IUiSession session, string sessionRef)
	{
		return Find(RowOf(session, sessionRef), "icon") is { } icon
			&& icon.Properties.TryGetValue(UiComponentProperties.Source, out var source)
			&& source.TryGetProperty("contentHash", out var hash)
				? hash.GetString()
				: null;
	}

	private static string? Prop(UiNode node, string name)
	{
		return node.Properties.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.String
			? value.GetString()
			: null;
	}

	private static UiNode Narrow(IUiSession session)
	{
		return Get(session.BuildTree().Root, "narrow");
	}

	private static UiNode Wide(IUiSession session)
	{
		return Get(session.BuildTree().Root, "wide");
	}

	private static UiNode RowOf(IUiSession session, string sessionRef)
	{
		return Get(Narrow(session), AiAgentWidgetStates.KeyOf(sessionRef));
	}

	private static string? Title(IUiSession session)
	{
		return Text(Get(session.BuildTree().Root, "title"));
	}
}
