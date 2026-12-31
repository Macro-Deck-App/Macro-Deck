using MacroDeck.Localization;
using MacroDeck.Plugin.Protocol.Capabilities.AiAgents;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.AiAgents;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Ui.Handlers;
using MacroDeckHost.Application.Ui.Sessions;
using MacroDeckHost.Application.Ui.Transport.Messages.Widgets;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Infrastructure.Integrations;
using MacroDeckHost.Infrastructure.SystemIntegrations.AiAgents;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.Delegation;
using MacroDeckHost.Tests.UnitTests.Integrations;
using MacroDeckHost.Tests.UnitTests.Plugins;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using MacroDeckHost.Tests.UnitTests.Ui.Sessions;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Tests.UnitTests.Widgets;

[TestFixture]
internal sealed class WidgetTypeRequirementsTests
{
	private const string Overview = AiAgentWidgetTypes.Overview;
	private const string Session = AiAgentWidgetTypes.Session;
	private const string Usage = AiAgentWidgetTypes.Usage;
	private const string UsageLimit = AiAgentWidgetTypes.UsageLimit;

	private static readonly string[] _aiAgentTypes = [Overview, Session, Usage, UsageLimit];

	private IntegrationRegistry _integrations = null!;
	private RecordingMediator _publisher = null!;
	private WidgetTypeRegistry _widgetTypes = null!;
	private IWidgetTypeRequirements _requirements = null!;

	[SetUp]
	public async Task SetUp()
	{
		var scopeFactory = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
		_integrations = new IntegrationRegistry(scopeFactory,
			new IntegrationLifecycleTests.FakeIntegrationStateStore(),
			Serilog.Core.Logger.None);
		_publisher = new RecordingMediator();
		_widgetTypes = new WidgetTypeRegistry(_publisher);
		_requirements = TestWidgetTypeProviders.Requirements(_integrations);

		var aiAgents = new AiAgentsIntegration();
		await _integrations.RegisterAsync(aiAgents);
		await new WidgetTypeProviderHost(_widgetTypes, TimeProvider.System, Serilog.Core.Logger.None)
			.StartAsync(aiAgents);
	}

	[Test]
	public async Task Without_an_ai_agent_provider_the_picker_offers_no_ai_agent_widget()
	{
		var listed = await ListedAsync();

		Assert.Multiple(() =>
		{
			Assert.That(listed, Has.None.StartsWith(AiAgentWidgetTypes.OwnerId));
			Assert.That(listed, Does.Contain(WidgetTypeIds.Clock), "types without a requirement stay");
		});
	}

	[Test]
	public async Task A_usage_only_provider_brings_only_the_usage_widgets()
	{
		await _integrations.RegisterAsync(new UsageAgents("com.example.usage"));

		Assert.That((await ListedAsync()).Where(_aiAgentTypes.Contains), Is.EquivalentTo(new[] { Usage, UsageLimit }));
	}

	[Test]
	public async Task A_provider_with_sessions_brings_the_overview_and_the_session_widget()
	{
		await _integrations.RegisterAsync(new SessionAgents("com.example.sessions"));

		Assert.That((await ListedAsync()).Where(_aiAgentTypes.Contains), Is.EquivalentTo(new[] { Overview, Session }));
	}

	[Test]
	public async Task A_disabled_provider_provides_nothing()
	{
		await _integrations.RegisterAsync(new UsageAgents("com.example.usage"));
		_integrations.SetEnabled("com.example.usage", false);

		Assert.That(await ListedAsync(), Has.None.StartsWith(AiAgentWidgetTypes.OwnerId));
	}

	[Test]
	public async Task A_provider_whose_plugin_is_not_connected_still_counts()
	{
		await _integrations.RegisterAsync(new RemoteUsageAgents("com.example.remote"), IntegrationOrigin.Plugin);
		var availability = Availability();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That((await ListedAsync()).Where(_aiAgentTypes.Contains),
				Is.EquivalentTo(new[] { Usage, UsageLimit }));
			Assert.That(availability.Check(Usage), Is.Null);
		});
	}

	[Test]
	public async Task A_placed_widget_whose_requirement_is_unmet_is_unavailable_until_a_provider_arrives()
	{
		var availability = Availability();

		var before = availability.Check(Usage);
		await _integrations.RegisterAsync(new UsageAgents("com.example.usage"));

		Assert.Multiple(() =>
		{
			Assert.That(before?.OwnerId, Is.EqualTo(AiAgentWidgetTypes.OwnerId));
			Assert.That(availability.Check(Usage), Is.Null);
			Assert.That(availability.Check(Session), Is.Not.Null);
		});
	}

	[Test]
	public async Task A_plugin_declares_what_it_provides_rather_than_what_its_adapter_implements()
	{
		await RegisterTypeAsync("weather-card", new WidgetTypeRequirement(WidgetTypeCapabilities.Weather));
		await _integrations.RegisterAsync(new DeclaredKinds("com.example.agents", CapabilityKinds.AiAgentProvider),
			IntegrationOrigin.Plugin);

		var withoutWeather = await ListedAsync();
		await _integrations.RegisterAsync(new DeclaredKinds("com.example.weather", CapabilityKinds.Weather),
			IntegrationOrigin.Plugin);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(withoutWeather, Does.Not.Contain("com.example.cards::weather-card"));
			Assert.That(await ListedAsync(), Does.Contain("com.example.cards::weather-card"));
		});
	}

	[Test]
	public async Task A_capability_or_feature_this_host_does_not_know_is_never_met()
	{
		await _integrations.RegisterAsync(new DeclaredKinds("com.example.weather", CapabilityKinds.Weather),
			IntegrationOrigin.Plugin);
		await _integrations.RegisterAsync(new SessionAgents("com.example.sessions"));
		await RegisterTypeAsync("unknown", new WidgetTypeRequirement("teleporter"));
		await RegisterTypeAsync("feature-on-weather",
			new WidgetTypeRequirement(WidgetTypeCapabilities.Weather, "rain"));
		await RegisterTypeAsync("unknown-agent-feature",
			new WidgetTypeRequirement(WidgetTypeCapabilities.AiAgentProvider, "telepathy"));

		Assert.That(await ListedAsync(),
			Has.None.EqualTo("com.example.cards::unknown")
				.And.None.EqualTo("com.example.cards::feature-on-weather")
				.And.None.EqualTo("com.example.cards::unknown-agent-feature"));
	}

	[Test]
	public async Task A_type_without_requirements_is_always_offered()
	{
		await _widgetTypes.Register("com.example.cards",
			new WidgetTypeDescriptor("plain", LocalizedText.FromLiteral("Plain")));
		await _widgetTypes.Register("com.example.cards",
			new WidgetTypeDescriptor("empty", LocalizedText.FromLiteral("Empty")) { RequiresAnyOf = [] });

		Assert.That(await ListedAsync(),
			Does.Contain("com.example.cards::plain").And.Contain("com.example.cards::empty"));
	}

	[TestCaseSource(nameof(_invalidRequirements))]
	public async Task A_requirement_without_a_capability_or_with_a_blank_feature_is_rejected(
		WidgetTypeRequirement requirement)
	{
		var descriptor = new WidgetTypeDescriptor("broken", LocalizedText.FromLiteral("Broken"))
		{
			RequiresAnyOf = [requirement]
		};

		await Assert.ThrowsAsync<ArgumentException>(() => _widgetTypes.Register("com.example.cards", descriptor));
	}

	[Test]
	public void The_sdk_vocabulary_spells_every_value_the_way_the_protocol_does()
	{
		Assert.Multiple(() =>
		{
			Assert.That(WidgetTypeCapabilities.AiAgentProvider, Is.EqualTo(CapabilityKinds.AiAgentProvider));
			Assert.That(WidgetTypeCapabilities.MusicPlayer, Is.EqualTo(CapabilityKinds.MusicPlayer));
			Assert.That(WidgetTypeCapabilities.Weather, Is.EqualTo(CapabilityKinds.Weather));
			Assert.That(WidgetTypeCapabilities.Calendar, Is.EqualTo(CapabilityKinds.Calendar));
			Assert.That(WidgetTypeCapabilities.EmailInbox, Is.EqualTo(CapabilityKinds.EmailInbox));
			Assert.That(WidgetTypeCapabilities.BatteryProvider, Is.EqualTo(CapabilityKinds.BatteryProvider));
			Assert.That(WidgetTypeCapabilities.AiAgentFeatures.Sessions, Is.EqualTo(AiAgentFeatures.Sessions));
			Assert.That(WidgetTypeCapabilities.AiAgentFeatures.Interactions, Is.EqualTo(AiAgentFeatures.Interactions));
			Assert.That(WidgetTypeCapabilities.AiAgentFeatures.Usage, Is.EqualTo(AiAgentFeatures.Usage));
		});
	}

	[Test]
	public async Task When_the_last_provider_leaves_the_picker_is_refreshed_and_open_widgets_switch_to_the_placeholder()
	{
		await _integrations.RegisterAsync(new FullAgents("com.example.agents"));
		await using var world = MonitorWorld();
		var usage = world.Open(Usage);
		var session = world.Open(Session);

		await _integrations.UnregisterAsync("com.example.agents");
		await world.SettleAsync();

		Assert.Multiple(() =>
		{
			Assert.That(world.CatalogChanges, Is.EqualTo(1));
			Assert.That(world.Sessions.Find(usage), Is.Null, "the usage widget reopens as the placeholder");
			Assert.That(world.Sessions.Find(session), Is.Null);
		});
	}

	[Test]
	public async Task Only_the_widgets_whose_requirement_became_unmet_are_rebuilt()
	{
		await _integrations.RegisterAsync(new SessionAgents("com.example.sessions"));
		await _integrations.RegisterAsync(new UsageAgents("com.example.usage"));
		await using var world = MonitorWorld();
		var usage = world.Open(Usage);
		var session = world.Open(Session);

		await _integrations.UnregisterAsync("com.example.sessions");
		await world.SettleAsync();

		Assert.Multiple(() =>
		{
			Assert.That(world.Sessions.Find(session), Is.Null);
			Assert.That(world.Sessions.Find(usage), Is.Not.Null);
		});
	}

	[Test]
	public async Task A_provider_that_registers_again_right_away_changes_nothing()
	{
		var agents = new FullAgents("com.example.agents");
		await _integrations.RegisterAsync(agents);
		await using var world = MonitorWorld();
		var usage = world.Open(Usage);

		await _integrations.UnregisterAsync(agents.Id);
		await _integrations.RegisterAsync(agents);
		world.Monitor.Schedule();
		await world.SettleAsync();

		Assert.Multiple(() =>
		{
			Assert.That(world.CatalogChanges, Is.Zero);
			Assert.That(world.Sessions.Find(usage), Is.Not.Null);
		});
	}

	[Test]
	public async Task A_provider_that_comes_back_late_brings_its_widgets_back()
	{
		var agents = new FullAgents("com.example.agents");
		await _integrations.RegisterAsync(agents);
		await using var world = MonitorWorld();

		await _integrations.UnregisterAsync(agents.Id);
		await world.SettleAsync();
		await _integrations.RegisterAsync(agents);
		world.Monitor.Schedule();
		await world.SettleAsync();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(world.CatalogChanges, Is.EqualTo(2));
			Assert.That((await ListedAsync()).Where(_aiAgentTypes.Contains), Is.EquivalentTo(_aiAgentTypes));
		});
	}

	[Test]
	public async Task A_type_registered_before_its_provider_arrives_is_pushed_once_the_provider_is_there()
	{
		await using var world = MonitorWorld();
		await RegisterTypeAsync("forecast", new WidgetTypeRequirement(WidgetTypeCapabilities.Weather));
		var listedBefore = await ListedAsync();

		await _integrations.RegisterAsync(new DeclaredKinds("com.example.weather", CapabilityKinds.Weather),
			IntegrationOrigin.Plugin);
		world.Monitor.Schedule();
		await world.SettleAsync();

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(listedBefore, Does.Not.Contain("com.example.cards::forecast"));
			Assert.That(await ListedAsync(), Does.Contain("com.example.cards::forecast"));
			Assert.That(world.CatalogChanges, Is.EqualTo(2), "the registration's own push, then the provider's");
		});
	}

	[Test]
	public async Task A_placeholder_opened_while_the_provider_was_gone_is_released_when_it_is_back()
	{
		var agents = new FullAgents("com.example.agents");
		await _integrations.RegisterAsync(agents);
		await using var world = MonitorWorld();

		await _integrations.UnregisterAsync(agents.Id);
		var placeholder = world.OpenPlaceholder(Usage);
		await _integrations.RegisterAsync(agents);
		world.Monitor.Schedule();
		await world.SettleAsync();

		Assert.Multiple(() =>
		{
			Assert.That(world.CatalogChanges, Is.Zero);
			Assert.That(world.Sessions.Find(placeholder), Is.Null, "the placeholder is ended so the widget reopens");
		});
	}

	private static readonly WidgetTypeRequirement[] _invalidRequirements =
	[
		null!,
		new(""),
		new("  "),
		new(WidgetTypeCapabilities.AiAgentProvider, " ")
	];

	private async Task<List<string>> ListedAsync()
	{
		var response = await new GetWidgetTypesRequestMessageHandler(_widgetTypes, _integrations, _requirements)
			.Handle(new GetWidgetTypesRequest(), CancellationToken.None);
		return [.. response.Types.Select(type => type.Id)];
	}

	private Task<WidgetTypeRegistration> RegisterTypeAsync(string localId, WidgetTypeRequirement requirement)
	{
		return _widgetTypes.Register("com.example.cards",
			new WidgetTypeDescriptor(localId, LocalizedText.FromLiteral(localId)) { RequiresAnyOf = [requirement] });
	}

	private WidgetProviderAvailability Availability()
	{
		return new WidgetProviderAvailability(_widgetTypes,
			_integrations,
			new NoPluginConnections(),
			new FakePluginInstallationCatalog(),
			new FakePluginManifestReader(),
			_requirements);
	}

	private MonitorHarness MonitorWorld()
	{
		return new MonitorHarness(this);
	}

	private sealed class MonitorHarness : IAsyncDisposable
	{
		private readonly FakeTimeProvider _time = new();
		private readonly UnavailableWidgetSessionRecovery _recovery;
		private readonly RecordingMediator _publisher;
		private readonly int _publishedBefore;

		public MonitorHarness(WidgetTypeRequirementsTests owner)
		{
			_publisher = owner._publisher;
			_publishedBefore = Count();
			Sessions = new UiSessionRegistry(_time);
			_recovery = new UnavailableWidgetSessionRecovery(Sessions, owner.Availability(), owner._integrations);
			Monitor = new WidgetTypeRequirementMonitor(owner._widgetTypes,
				owner._requirements,
				owner._integrations,
				Sessions,
				_recovery,
				_publisher,
				_time,
				Serilog.Core.Logger.None);
		}

		public UiSessionRegistry Sessions { get; }

		public WidgetTypeRequirementMonitor Monitor { get; }

		public int CatalogChanges => Count() - _publishedBefore;

		public string Open(string widgetType)
		{
			var sessionId = Guid.NewGuid().ToString();
			Sessions.Create(sessionId,
				AiAgentWidgetTypes.OwnerId,
				CalendarWidgetHarness.WidgetSurface(widgetType, new { }),
				"principal");
			return sessionId;
		}

		public string OpenPlaceholder(string widgetType)
		{
			var sessionId = Guid.NewGuid().ToString();
			var ticket = new UiSessionOpenTicket { Accepted = true, SessionId = sessionId, Ready = null! };
			Sessions.Create(sessionId,
				"placeholder",
				CalendarWidgetHarness.WidgetSurface(widgetType, new { }),
				"principal");
			_recovery.Track(ticket, widgetType);
			return sessionId;
		}

		public Task SettleAsync()
		{
			_time.Advance(WidgetTypeRequirementMonitor.SettleDelay);
			return Task.CompletedTask;
		}

		public ValueTask DisposeAsync()
		{
			Monitor.Dispose();
			_recovery.Dispose();
			Sessions.Dispose();
			return ValueTask.CompletedTask;
		}

		private int Count()
		{
			lock (_publisher.Published)
			{
				return _publisher.Published.Count(notification => notification is WidgetTypeCatalogChangedNotification);
			}
		}
	}

	private abstract class AgentsBase(string id) : IIntegration, IAiAgentProvider
	{
		public string Id { get; } = id;
		public LocalizedText Name => Id;
		public string Version => "1.0.0";
		public IReadOnlyList<IActionDefinition> Actions => [];
		public bool IsInitialized => true;

		public event EventHandler<AiAgentChangedEventArgs>? Changed
		{
			add { }
			remove { }
		}

		public Task InitializeAsync(IIntegrationContext context)
		{
			return Task.CompletedTask;
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}
	}

	private sealed class UsageAgents(string id) : AgentsBase(id), IAiAgentUsageProvider
	{
		public Task<IReadOnlyList<AiAgentUsageAccount>> GetUsageAsync(CancellationToken cancellationToken)
		{
			return Task.FromResult<IReadOnlyList<AiAgentUsageAccount>>([]);
		}
	}

	private sealed class SessionAgents(string id) : AgentsBase(id), IAiAgentSessionProvider
	{
		public Task<IReadOnlyList<AiAgentSession>> GetSessionsAsync(CancellationToken cancellationToken)
		{
			return Task.FromResult<IReadOnlyList<AiAgentSession>>([]);
		}
	}

	private sealed class FullAgents(string id) : AgentsBase(id), IAiAgentSessionProvider, IAiAgentUsageProvider
	{
		public Task<IReadOnlyList<AiAgentSession>> GetSessionsAsync(CancellationToken cancellationToken)
		{
			return Task.FromResult<IReadOnlyList<AiAgentSession>>([]);
		}

		public Task<IReadOnlyList<AiAgentUsageAccount>> GetUsageAsync(CancellationToken cancellationToken)
		{
			return Task.FromResult<IReadOnlyList<AiAgentUsageAccount>>([]);
		}
	}

	private sealed class RemoteUsageAgents(string id) : AgentsBase(id), IRemoteAiAgentSource
	{
		public IReadOnlyList<string> AiAgentFeatures
			=> [MacroDeck.Plugin.Protocol.Capabilities.AiAgents.AiAgentFeatures.Usage];

		public Task<AiAgentRequestPage> ReadRequestsAsync(CancellationToken cancellationToken)
		{
			throw new NotSupportedException();
		}
	}

	private sealed class DeclaredKinds(string id, params string[] kinds) : IIntegration, IDeclaredCapabilityKinds
	{
		public string Id { get; } = id;
		public LocalizedText Name => Id;
		public string Version => "1.0.0";
		public IReadOnlyList<IActionDefinition> Actions => [];
		public bool IsInitialized => true;
		public IReadOnlyList<string> DeclaredCapabilityKinds { get; } = kinds;

		public Task InitializeAsync(IIntegrationContext context)
		{
			return Task.CompletedTask;
		}

		public Task ShutdownAsync()
		{
			return Task.CompletedTask;
		}
	}
}
