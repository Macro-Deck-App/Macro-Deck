using System.Globalization;
using MacroDeck.Sdk.Locale;
using MacroDeckHost.Application.Variables;
using System.Text.Json;
using MacroDeck.Plugin.Hosting.Integrations;
using MacroDeck.Plugin.Hosting.Integrations.HostApis;
using MacroDeck.Plugin.Hosting.Transport;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Callbacks.Ui;
using MacroDeckHost.Application.Applications;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Application.Integrations.ConfigFlow;
using MacroDeckHost.Application.Persistence;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Application.Secrets;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Plugins.Capabilities.Callbacks;
using MacroDeckHost.Tests.PluginContractTests.Harness;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Decks;
using MacroDeck.Sdk.Devices;
using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.MusicPlayer;
using MacroDeck.Sdk.Notifications;
using MacroDeck.Sdk.Scripts;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;
using Microsoft.Extensions.DependencyInjection;
using SdkVariableType = MacroDeck.Sdk.Variables.VariableType;
using MacroDeckHost.Application.Ui.Sessions;
using MacroDeckHost.Application.FolderViews;
using MacroDeckHost.Application.Ui.Modals;
using MacroDeckHost.Application.Layouts;
using MacroDeckHost.Application.ScreenSavers;
using MacroDeckHost.Application.Weather;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Integrations;

namespace MacroDeckHost.Tests.PluginContractTests;

[TestFixture]
internal sealed class CallbackContractTests
{
	private const string PluginId = "com.example.callback";

	private CallbackFakeVariableService _variableService = null!;
	private CallbackFakeUserVariableApi _userVariableApi = null!;
	private CallbackFakeDeckNavigator _deckNavigator = null!;
	private CallbackFakeScriptApi _scriptApi = null!;
	private CallbackFakeWidgetApi _widgetApi = null!;
	private CallbackFakeNotificationStore _notificationStore = null!;
	private CallbackFakeActionInteractions _actionInteractions = null!;
	private CallbackFakeCapabilityInvoker _invoker = null!;
	private CallbackFakeEventBus _eventBus = null!;
	private CallbackFakeConfigStore _configStore = null!;
	private CallbackFakeSecretService _secretService = null!;
	private RecordingUiSessionSink _uiSessions = null!;

	private RecordingDeviceRegistry DeviceRegistry { get; set; } = null!;

	private PluginConnectionState _state = null!;
	private HostInvoker _hostInvoker = null!;
	private HostStateCache _stateCache = null!;
	private CallbackHostLink _link = null!;
	private Task<ConnectionOutcome>? _run;

	private RemoteVariableApi _variables = null!;
	private RemoteUserVariableApi _userVariables = null!;
	private RemoteIntegrationConfig _config = null!;
	private RemoteDeckNavigator _deck = null!;
	private RemoteScriptApi _scripts = null!;
	private RemoteWidgetApi _widgets = null!;
	private RemoteEventPublisher _events = null!;
	private RemoteUserNotifier _notifications = null!;
	private RemoteIntegrationContext _context = null!;
	private RemoteDeviceProviderContext _devices = null!;
	private VariableRefreshSignal _refreshSignal = null!;
	private CallbackBindingStore _bindingStore = null!;
	private WeatherBroadcastTrigger _weatherTrigger = null!;
	private RecordingWidgetDataReader _widgetData = null!;
	private FixedVariableHistory _history = null!;
	private RecordingDesktopNotifier _desktop = null!;
	private SwitchableDesktopNotificationAccess _desktopAccess = null!;
	private HostBrowserGrants _browserGrants = null!;
	private RecordingUrlOpener _browserOpener = null!;
	private SwitchableBrowserAccess _browserAccess = null!;
	private WidgetTypeRegistry _widgetTypes = null!;

	[SetUp]
	public async Task SetUp()
	{
		_variableService = new CallbackFakeVariableService();
		_userVariableApi = new CallbackFakeUserVariableApi();
		_deckNavigator = new CallbackFakeDeckNavigator();
		_scriptApi = new CallbackFakeScriptApi();
		_widgetApi = new CallbackFakeWidgetApi();
		_notificationStore = new CallbackFakeNotificationStore();
		_actionInteractions = new CallbackFakeActionInteractions();
		_invoker = new CallbackFakeCapabilityInvoker();
		_eventBus = new CallbackFakeEventBus();
		_configStore = new CallbackFakeConfigStore();
		_secretService = new CallbackFakeSecretService();
		_uiSessions = new RecordingUiSessionSink();
		DeviceRegistry = new RecordingDeviceRegistry();
		_refreshSignal = new VariableRefreshSignal();
		_bindingStore = new CallbackBindingStore();
		_weatherTrigger = new WeatherBroadcastTrigger();
		_widgetData = new RecordingWidgetDataReader();
		_history = new FixedVariableHistory();
		_desktop = new RecordingDesktopNotifier();
		_desktopAccess = new SwitchableDesktopNotificationAccess();
		_browserGrants = new HostBrowserGrants(TimeProvider.System);
		_browserOpener = new RecordingUrlOpener();
		_browserAccess = new SwitchableBrowserAccess();
		_widgetTypes = new WidgetTypeRegistry(new RecordingMediator());

		var services = new ServiceCollection();
		services.AddSingleton<IIntegrationConfigStore>(_configStore);
		services.AddSingleton<ISecretService>(_secretService);
		services.AddSingleton<IVariableService>(_variableService);
		services.AddSingleton<IVariableBindingStore>(_bindingStore);
		var scopeFactory = services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

		var sessions = new PluginSessionRegistry(TimeProvider.System, Serilog.Core.Logger.None);
		var router = new PluginCallbackRouter(sessions,
			_invoker,
			scopeFactory,
			_notificationStore,
			_deckNavigator,
			_scriptApi,
			_widgetApi,
			new CallbackFakeWidgetIconInvalidator(),
			_userVariableApi,
			_actionInteractions,
			_uiSessions,
			DeviceRegistry,
			new LayoutRegistry(new RecordingMediator()),
			new FolderViewRegistry(new RecordingMediator()),
			_widgetTypes,
			new ScreenSaverRegistry(new RecordingMediator()),
			new ModalInteractionCoordinator(TimeProvider.System),
			new NullUiTransport(),
			new HostCallbackThrottle(TimeProvider.System, 1000, 1000),
			new CallbackFakeHostLockState(),
			Serilog.Core.Logger.None,
			variableRefresh: _refreshSignal,
			weatherTrigger: _weatherTrigger,
			widgetData: _widgetData,
			widgetDataWriter: _widgetData,
			variableHistory: new PluginVariableHistoryWindows(
				new OwnedVariableHistory(_history, new VariableRegistry()),
				sessions),
			locale: new FixedLocale(new TimeOfDayFormat(CultureInfo.GetCultureInfo("de-DE"), HourCycles.H12)),
			desktopNotifications: new PluginDesktopNotificationCallbacks(_desktop, _desktopAccess),
			browser: new PluginBrowserCallbacks(new HostBrowserService(_browserGrants, _browserOpener),
				_browserAccess));

		_state = new PluginConnectionState();
		_hostInvoker = new HostInvoker(_state, TimeProvider.System, Serilog.Core.Logger.None);
		_stateCache = new HostStateCache(_state);
		_link = new CallbackHostLink(PluginId, "session-callback", router, _eventBus);

		var dispatcher = PluginTestSession.Dispatcher([], _state, TimeProvider.System);
		var session = PluginTestSession.Create("session-callback", 1, DateTimeOffset.UnixEpoch);
		var connection = new PluginSessionConnection(_link,
			session,
			dispatcher,
			_state,
			TimeProvider.System,
			Serilog.Core.Logger.None,
			_hostInvoker,
			_stateCache);

		_state.ActiveConnection = connection;
		_run = connection.RunAsync(null, "callback-fixture", CancellationToken.None);

		await WaitForAsync(() => _state.IsReady);

		_variables = new RemoteVariableApi(_hostInvoker);
		_userVariables = new RemoteUserVariableApi(_hostInvoker);
		_config = new RemoteIntegrationConfig(_hostInvoker);
		_deck = new RemoteDeckNavigator(_hostInvoker, _stateCache, _state, Serilog.Core.Logger.None);
		_scripts = new RemoteScriptApi(_hostInvoker, _stateCache);
		_widgets = new RemoteWidgetApi(_hostInvoker, _state, _stateCache);
		_events = new RemoteEventPublisher(_state, _stateCache, Serilog.Core.Logger.None);
		_notifications = new RemoteUserNotifier(_hostInvoker, Serilog.Core.Logger.None);
		_devices = new RemoteDeviceProviderContext(_hostInvoker);
		_context = new RemoteIntegrationContext(_variables,
			_userVariables,
			_config,
			_deck,
			_scripts,
			_widgets,
			_events,
			_notifications,
			new RemoteMessageChannel(_hostInvoker,
				_state,
				new MacroDeck.Plugin.Hosting.PluginMetadata
					{ Id = "com.example.callbacks", Name = "Callbacks", Version = "1.0.0" },
				TimeProvider.System,
				Serilog.Core.Logger.None),
			new RemoteUiResourceRegistry(_hostInvoker, new FakeAssetUploader()),
			new RemoteColorApi(_hostInvoker, _state, _stateCache, Serilog.Core.Logger.None),
			new RemoteNotificationService(_hostInvoker,
				_state,
				new MacroDeck.Plugin.Hosting.Capabilities.Ui.NotificationResultStore()),
			weatherProvider: new RemoteWeatherProviderApi(_hostInvoker),
			locale: new RemoteLocaleApi(_hostInvoker, _stateCache, Serilog.Core.Logger.None));
	}

	[Test]
	public async Task The_time_format_a_plugin_reads_over_the_wire_is_the_one_the_host_resolved()
	{
		var format = await _context.Locale.GetTimeOfDayFormatAsync();

		Assert.Multiple(() =>
		{
			Assert.That(format.Culture.Name, Is.EqualTo("de-DE"));
			Assert.That(format.HourCycle, Is.EqualTo(HourCycles.H12));
			Assert.That(format.Format(new TimeOnly(15, 5)), Does.Match(@"^3:05\s"));
		});
	}

	[Test]
	public async Task A_widget_type_requirement_a_plugin_declares_reaches_the_host_and_hides_the_type_until_met()
	{
		var integrations = new IntegrationRegistry(
			new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
			new InMemoryIntegrationStateStore(),
			Serilog.Core.Logger.None);
		var requirements = new WidgetTypeRequirements(integrations,
			new AiAgentRegistry(integrations, new AiAgentSyncSignal()));

		await new RemoteWidgetTypeProviderContext(_hostInvoker).RegisterWidgetTypeAsync(
			new WidgetTypeDescriptor("agents", "Agents")
			{
				RequiresAnyOf =
				[
					new WidgetTypeRequirement(WidgetTypeCapabilities.AiAgentProvider,
						WidgetTypeCapabilities.AiAgentFeatures.Usage)
				]
			});

		Assert.That(_widgetTypes.TryResolve(PluginId + "::agents", out var entry), Is.True);
		Assert.Multiple(() =>
		{
			Assert.That(entry.Descriptor.RequiresAnyOf,
				Is.EqualTo(new[]
				{
					new WidgetTypeRequirement(WidgetTypeCapabilities.AiAgentProvider,
						WidgetTypeCapabilities.AiAgentFeatures.Usage)
				}));
			Assert.That(requirements.IsMet(entry), Is.False);
		});
	}

	[Test]
	public async Task The_language_a_plugin_reads_over_the_wire_is_the_one_set_in_macro_deck()
	{
		var language = await _context.Locale.GetLanguageAsync();

		Assert.That(language.Name, Is.EqualTo("de-DE"));
	}

	private sealed class FixedLocale(TimeOfDayFormat format) : ILocaleApi
	{
		public Task<TimeOfDayFormat> GetTimeOfDayFormatAsync(CancellationToken cancellationToken = default)
		{
			return Task.FromResult(format);
		}

		public Task<CultureInfo> GetLanguageAsync(CancellationToken cancellationToken = default)
		{
			return Task.FromResult(format.Culture);
		}
	}

	[TearDown]
	public async Task TearDown()
	{
		_weatherTrigger.Dispose();
		_widgets.Dispose();

		if (_run is not null)
		{
			await _link.DisposeAsync();
			await _run;
			_run.Dispose();
		}
	}


	[Test]
	public async Task A_refresh_request_over_the_wire_makes_the_host_read_the_plugins_variables_again()
	{
		await _context.Variables.RequestRefreshAsync();

		Assert.Multiple(() =>
		{
			Assert.That(_refreshSignal.DrainEagerRefreshRequested(PluginId), Is.True);
			Assert.That(_refreshSignal.DrainEagerRefreshRequested("com.example.other"), Is.False);
		});
	}

	[Test]
	public async Task A_definition_refresh_over_the_wire_makes_the_host_read_only_the_named_variables_again()
	{
		await _context.Variables.RequestDefinitionRefreshAsync(["volume-percent", "muted"]);

		Assert.Multiple(() =>
		{
			Assert.That(_refreshSignal.DrainDefinitionsFor(PluginId, VariableRefreshLane.Eager),
				Is.EquivalentTo(new[] { "volume-percent", "muted" }));
			Assert.That(_refreshSignal.DrainEagerRefreshRequested(PluginId), Is.False);
		});
	}

	[Test]
	public async Task A_definition_refresh_over_the_wire_also_reaches_the_loop_that_reads_bound_catalog_resources()
	{
		await _context.Variables.RequestDefinitionRefreshAsync(["entity/light.kitchen/state", "muted"]);

		Assert.Multiple(() =>
		{
			Assert.That(_refreshSignal.DrainDefinitionsFor(PluginId, VariableRefreshLane.Catalog),
				Is.EquivalentTo(new[] { "entity/light.kitchen/state", "muted" }));
			Assert.That(_refreshSignal.DrainDefinitionsFor(PluginId, VariableRefreshLane.Eager),
				Is.EquivalentTo(new[] { "entity/light.kitchen/state", "muted" }));
		});
	}

	[Test]
	public async Task Bindings_recorded_over_the_wire_belong_to_the_calling_plugin()
	{
		var request = new VariableBindingRequest("entity/light.kitchen/state", "kitchen_light", SdkVariableType.Text);

		var first = await _context.Variables.BindAsync([request]);
		var second = await _context.Variables.BindAsync([request]);

		Assert.Multiple(() =>
		{
			Assert.That(first, Is.EqualTo(new[] { VariableBindingOutcome.Bound }));
			Assert.That(second, Is.EqualTo(new[] { VariableBindingOutcome.AlreadyBound }));
			Assert.That(_bindingStore.Bindings.Select(b => (b.IntegrationId, b.LocalResourceId, b.Name)),
				Is.EqualTo(new[] { (PluginId, "entity/light.kitchen/state", "kitchen_light") }));
		});
	}

	[Test]
	public async Task A_binding_the_host_refuses_over_the_wire_records_nothing()
	{
		var request = new VariableBindingRequest("entity/light.kitchen/state", "kitchen_light", SdkVariableType.Text);

		await Assert.MultipleAsync(async () =>
		{
			await Assert.ThrowsAsync<ArgumentException>(() =>
				_context.Variables.BindAsync([request, request with { LocalResourceId = string.Empty }]));
			Assert.That(_bindingStore.Bindings, Is.Empty);
		});
	}

	[Test]
	public async Task A_weather_notice_from_a_plugin_without_the_weather_capability_is_a_no_op_over_the_wire()
	{
		await Assert.DoesNotThrowAsync(() => _context.WeatherProvider.NotifySnapshotsChangedAsync());

		Assert.That(await _weatherTrigger.WaitAsync(TimeSpan.Zero, CancellationToken.None), Is.False);
	}

	[Test]
	public async Task A_plugin_reads_the_stored_data_of_its_own_widget_over_the_wire()
	{
		var widgetId = Guid.NewGuid().ToString();
		_widgetData.Store(PluginId, widgetId, PluginId + "::chat", """{"allowModeration":false}""");

		var own = await _context.Widgets.GetWidgetDataAsync(widgetId);
		var unknown = await _context.Widgets.GetWidgetDataAsync(Guid.NewGuid().ToString());

		Assert.Multiple(() =>
		{
			Assert.That(_widgetData.Owners, Is.All.EqualTo(PluginId), "the owner is the connection, never the payload");
			Assert.That(own?.WidgetTypeId, Is.EqualTo(PluginId + "::chat"));
			Assert.That(own?.Data.GetProperty("allowModeration").GetBoolean(), Is.False);
			Assert.That(unknown, Is.Null);
		});
	}

	[Test]
	public async Task A_plugin_lists_only_its_own_widgets_over_the_wire()
	{
		var own = Guid.NewGuid().ToString();
		_widgetData.Store(PluginId, own, PluginId + "::board", "{}");
		_widgetData.Store("com.example.other", Guid.NewGuid().ToString(), "com.example.other::board", "{}");

		var owned = await _context.Widgets.GetOwnedWidgetsAsync();

		Assert.Multiple(() =>
		{
			Assert.That(_widgetData.Owners, Is.All.EqualTo(PluginId), "the owner is the connection, never the payload");
			Assert.That(owned?.Widgets.Select(widget => (widget.WidgetId, widget.WidgetTypeId)),
				Is.EqualTo(new[] { (own, PluginId + "::board") }));
			Assert.That(owned?.IsTruncated, Is.False);
		});
	}

	[Test]
	public async Task A_plugin_reads_where_its_own_widget_is_placed_over_the_wire()
	{
		var widgetId = Guid.NewGuid().ToString();
		var placement = new WidgetGridPlacement
		{
			ProfileId = Guid.NewGuid().ToString(),
			FolderId = Guid.NewGuid().ToString(),
			Column = 4,
			Row = 2,
			ColumnSpan = 2,
			RowSpan = 1,
			FolderColumns = 6,
			FolderRows = 3,
			IsPinned = true
		};
		_widgetData.Store(PluginId, widgetId, PluginId + "::board", "{}", placement);

		var own = await _context.Widgets.GetWidgetDataAsync(widgetId);

		Assert.That(own?.Placement, Is.EqualTo(placement));
	}

	[Test]
	public async Task A_plugin_writes_the_data_of_its_own_widget_over_the_wire_and_reads_it_back()
	{
		var widgetId = Guid.NewGuid().ToString();
		_widgetData.Store(PluginId, widgetId, PluginId + "::counter", """{"count":1}""");

		var written = await _context.Widgets.SetWidgetDataAsync(widgetId, Json("""{"count":2}"""));
		var read = await _context.Widgets.GetWidgetDataAsync(widgetId);

		Assert.Multiple(() =>
		{
			Assert.That(written.Success, Is.True);
			Assert.That(read?.Data.GetProperty("count").GetInt32(), Is.EqualTo(2));
			Assert.That(_widgetData.Owners, Is.All.EqualTo(PluginId), "the owner is the connection, never the payload");
		});
	}

	[Test]
	public async Task A_plugin_is_refused_another_owners_widget_and_data_the_type_does_not_accept_over_the_wire()
	{
		var own = Guid.NewGuid().ToString();
		var builtIn = Guid.NewGuid().ToString();
		_widgetData.Store(PluginId, own, PluginId + "::counter", """{"count":1}""");
		_widgetData.Store("macrodeck", builtIn, "ActionButton", """{"label":"Mute"}""");

		var foreign = await _context.Widgets.SetWidgetDataAsync(builtIn, Json("""{"label":"x"}"""));
		var invalid = await _context.Widgets.SetWidgetDataAsync(own, Json("""{"count":"many"}"""));
		var unknown = await _context.Widgets.SetWidgetDataAsync(Guid.NewGuid().ToString(), Json("{}"));
		var stored = await _context.Widgets.GetWidgetDataAsync(own);

		Assert.Multiple(() =>
		{
			Assert.That(foreign.Error, Is.EqualTo(WidgetDataWriteError.NotOwned));
			Assert.That(invalid.Error, Is.EqualTo(WidgetDataWriteError.InvalidData));
			Assert.That(invalid.Message, Does.Contain("/count"));
			Assert.That(unknown.Error, Is.EqualTo(WidgetDataWriteError.NotFound));
			Assert.That(stored?.Data.GetProperty("count").GetInt32(), Is.EqualTo(1));
		});
	}

	private static JsonElement Json(string text)
	{
		using var document = JsonDocument.Parse(text);
		return document.RootElement.Clone();
	}

	[Test]
	public async Task A_plugin_reads_the_history_of_its_own_variable_and_closing_the_window_releases_it()
	{
		_history.Values = [3, 5, 8];

		var window = await _context.Variables.OpenHistoryAsync("viewer_count", 40);
		await WaitForAsync(() => window.Values.Count == 3);
		var values = window.Values;
		await window.DisposeAsync();
		await WaitForAsync(() => _history.OpenWindows == 0);

		Assert.Multiple(() =>
		{
			Assert.That(values, Is.EqualTo(new double?[] { 3, 5, 8 }));
			Assert.That(_history.Requested, Is.EqualTo(new[] { ("viewer_count", 40) }));
		});
	}

	[Test]
	public async Task A_plugin_cannot_open_the_history_of_a_name_that_is_not_a_variable_name()
	{
		var exception = await Assert.ThrowsAsync<VariableHistoryException>(()
			=> _context.Variables.OpenHistoryAsync("not a name!", 10));

		Assert.That(exception!.ErrorCode, Is.EqualTo(VariableHistoryErrorCode.NotOwned));
	}

	[Test]
	public async Task A_device_registered_over_the_wire_reaches_the_hosts_device_registry()
	{
		var registration = await _devices.RegisterDeviceAsync(new DeviceDescriptor("SERIAL-1",
			"Stream Deck XL",
			"Stream Deck XL",
			"Elgato",
			"com.example.contract::xl",
			new DeviceCapabilities { KeyCount = 32, SupportsImages = true }));

		var stored = DeviceRegistry.Devices[(PluginId, "SERIAL-1")];

		Assert.Multiple(() =>
		{
			Assert.That(registration.DeviceId, Is.EqualTo(DeviceRegistry.AssignedIdOf(PluginId, "SERIAL-1")));
			Assert.That(registration.ProviderDeviceId, Is.EqualTo("SERIAL-1"));
			Assert.That(stored.Name, Is.EqualTo("Stream Deck XL"));
			Assert.That(stored.LayoutReference, Is.EqualTo("com.example.contract::xl"));
			Assert.That(stored.Capabilities!.KeyCount, Is.EqualTo(32));
			Assert.That(DeviceRegistry.IsOnline(PluginId, "SERIAL-1"), Is.True);
		});
	}

	[Test]
	public async Task Presence_and_unregistration_over_the_wire_keep_the_devices_identity()
	{
		var first = await _devices.RegisterDeviceAsync(new DeviceDescriptor("SERIAL-1", "Deck"));

		await _devices.SetDevicePresenceAsync("SERIAL-1", DevicePresence.Offline);
		var afterOffline = DeviceRegistry.IsOnline(PluginId, "SERIAL-1");

		await _devices.UnregisterDeviceAsync("SERIAL-1");
		var afterUnregister = DeviceRegistry.IsOnline(PluginId, "SERIAL-1");

		var second = await _devices.RegisterDeviceAsync(new DeviceDescriptor("SERIAL-1", "Deck"));

		Assert.Multiple(() =>
		{
			Assert.That(afterOffline, Is.False);
			Assert.That(afterUnregister, Is.False);
			Assert.That(second.DeviceId, Is.EqualTo(first.DeviceId));
			Assert.That(DeviceRegistry.IsOnline(PluginId, "SERIAL-1"), Is.True);
		});
	}

	[Test]
	public async Task An_updated_device_keeps_its_registration_and_refreshes_its_metadata()
	{
		await _devices.RegisterDeviceAsync(new DeviceDescriptor("SERIAL-1", "Deck"));

		await _devices.UpdateDeviceAsync(new DeviceDescriptor("SERIAL-1", "Deck", "Stream Deck Mini"));

		Assert.That(DeviceRegistry.Devices[(PluginId, "SERIAL-1")].Model, Is.EqualTo("Stream Deck Mini"));
	}

	[Test]
	public async Task A_variable_written_through_IVariableApi_is_readable_from_the_hosts_variable_service_afterwards()
	{
		var handle = await _context.Variables.CreateAsync("counter", VariableType.Numeric, 1);
		await _context.Variables.SetValueAsync(handle.Id, 42);

		Assert.That(_variableService.ValueOf(handle.Id), Is.EqualTo("42"));
	}

	[Test]
	public async Task A_deleted_variable_is_gone_from_the_hosts_variable_service()
	{
		var handle = await _context.Variables.CreateAsync("temp", VariableType.Text);
		await _context.Variables.DeleteAsync(handle.Id);

		var stored = await _variableService.GetByOwnerIntegration(PluginId);
		Assert.That(stored, Is.Empty);
	}


	[Test]
	public async Task Applying_a_user_variable_reaches_the_hosts_user_variable_api()
	{
		await _context.UserVariables.ApplyAsync("brightness", null, UserVariableOperation.Set, "5");

		Assert.That(_userVariableApi.Applied,
			Has.Exactly(1)
				.Matches<(string Name, string? OwnerWidgetId, UserVariableOperation Operation, string? Value)>(call =>
					call.Name == "brightness" && call.Operation == UserVariableOperation.Set && call.Value == "5"));
	}


	[Test]
	public async Task Creating_a_user_variable_reaches_the_hosts_user_variable_api_with_every_argument()
	{
		var result = await _context.UserVariables.CreateAsync("track", "widget-1", SdkVariableType.Numeric, "1", 2);

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(UserVariableCreateStatus.Created));
			Assert.That(_userVariableApi.Created,
				Has.Exactly(1)
					.Matches<(string Name, string? OwnerWidgetId, SdkVariableType Type, string? InitialValue, int?
						DecimalPlaces)>(call =>
						call.Name == "track"
						&& call.OwnerWidgetId == "widget-1"
						&& call.Type == SdkVariableType.Numeric
						&& call.InitialValue == "1"
						&& call.DecimalPlaces == 2));
		});
	}


	[Test]
	public async Task A_refused_create_surfaces_the_hosts_own_status_across_the_socket()
	{
		_userVariableApi.CreateResultToReturn =
			UserVariableCreateResult.Failed(UserVariableCreateStatus.UnknownWidget, "No widget with id 'x' exists.");

		var result = await _context.UserVariables.CreateAsync("track", "x", SdkVariableType.Text);

		// Collapsing every refusal into one generic failure is the classic remote-proxy bug; the happy-path
		// test above passes with it.
		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(UserVariableCreateStatus.UnknownWidget));
			Assert.That(result.Message, Is.EqualTo("No widget with id 'x' exists."));
		});
	}


	[Test]
	public async Task Reading_a_user_variable_in_context_returns_the_hosts_typed_value_across_the_socket()
	{
		_userVariableApi.ReadResultToReturn = UserVariableReadResult.Found(SdkVariableType.Numeric, 1.5d, "1.50");
		var context = new UserVariableContext("widget-1", "script-1", "automation-1");

		var result = await _context.UserVariables.ReadInContextAsync("volume", context);

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(UserVariableReadStatus.Found));
			Assert.That(result.Type, Is.EqualTo(SdkVariableType.Numeric));
			Assert.That(result.Value, Is.EqualTo(1.5d));
			Assert.That(result.Text, Is.EqualTo("1.50"));
			Assert.That(_userVariableApi.Read, Is.EqualTo(new[] { ("volume", context) }));
		});
	}

	[Test]
	public async Task A_read_of_an_unknown_variable_surfaces_not_found_across_the_socket()
	{
		var result = await _context.UserVariables.ReadInContextAsync("missing", new UserVariableContext());

		Assert.That(result.Status, Is.EqualTo(UserVariableReadStatus.NotFound));
	}


	[Test]
	public async Task A_config_value_set_through_IIntegrationConfig_is_readable_back_through_it()
	{
		var entryId = _configStore.Seed(PluginId, "Account", new Dictionary<string, JsonElement>());

		await _context.Config.SetStringAsync(entryId, "username", "alice");
		var readBack = await _context.Config.GetStringAsync(entryId, "username");

		Assert.That(readBack, Is.EqualTo("alice"));
	}

	[Test]
	public async Task GetEntriesAsync_lists_only_this_plugins_config_entries()
	{
		_configStore.Seed(PluginId, "Mine", new Dictionary<string, JsonElement>());
		_configStore.Seed("some.other.plugin", "Theirs", new Dictionary<string, JsonElement>());

		var entries = await _context.Config.GetEntriesAsync();

		Assert.That(entries.Select(e => e.Title), Is.EqualTo(new[] { "Mine" }));
	}


	[Test]
	public async Task ChangeFolderAsync_reaches_the_hosts_deck_navigator()
	{
		await _context.Deck.ChangeFolderAsync("folder-1");

		Assert.That(_deckNavigator.ChangedFolders, Is.EqualTo(new[] { "folder-1" }));
	}

	[Test]
	public async Task RunAsync_reaches_the_hosts_script_api_and_returns_its_result()
	{
		_scriptApi.ResultToReturn = ActionResult.Failed("SOME_CODE", "nope");

		var result = await _context.Scripts.RunAsync("script-1");

		Assert.Multiple(() =>
		{
			Assert.That(_scriptApi.RanScripts, Is.EqualTo(new[] { "script-1" }));
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Failed));
		});
	}

	[Test]
	public async Task ApplyAsync_reaches_the_hosts_widget_api_and_returns_its_result()
	{
		_widgetApi.ResultToReturn = false;

		var applied = await _context.Widgets.ApplyAsync(new WidgetAppearanceRequest
		{
			WidgetId = "widget-1", Patch = new WidgetAppearancePatch()
		});

		Assert.Multiple(() =>
		{
			Assert.That(_widgetApi.AppliedWidgetIds, Is.EqualTo(new[] { "widget-1" }));
			Assert.That(applied, Is.False);
		});
	}

	[Test]
	public void GetFolders_and_GetProfiles_are_empty_before_the_first_host_state_push()
	{
		Assert.Multiple(() =>
		{
			Assert.That(_context.Deck.GetFolders(), Is.Empty);
			Assert.That(_context.Deck.GetProfiles(), Is.Empty);
		});
	}

	[Test]
	public void GetScripts_is_empty_before_the_first_host_state_push()
	{
		Assert.That(_context.Scripts.GetScripts(), Is.Empty);
	}

	[Test]
	public void GetWidgets_is_empty_and_Exists_is_false_before_the_first_host_state_push()
	{
		Assert.Multiple(() =>
		{
			Assert.That(_context.Widgets.GetWidgets(), Is.Empty);
			Assert.That(_context.Widgets.Exists("anything"), Is.False);
		});
	}

	[Test]
	public async Task A_host_state_push_fills_GetFolders_and_GetProfiles()
	{
		_link.PushHostState(HostApis.Deck,
			new DeckStateDto
			{
				Folders = [new DeckFolder { Id = "f1", Label = "Folder 1" }],
				Profiles = [new DeckProfile { Id = "p1", Label = "Profile 1" }]
			});

		await WaitForAsync(() => _context.Deck.GetFolders().Count > 0);

		Assert.Multiple(() =>
		{
			Assert.That(_context.Deck.GetFolders().Select(f => f.Id), Is.EqualTo(new[] { "f1" }));
			Assert.That(_context.Deck.GetProfiles().Select(p => p.Id), Is.EqualTo(new[] { "p1" }));
		});
	}

	[Test]
	public async Task A_host_state_push_fills_GetScripts()
	{
		_link.PushHostState(HostApis.Scripts, new List<Script> { new() { Id = "s1", Name = "Script 1" } });

		await WaitForAsync(() => _context.Scripts.GetScripts().Count > 0);

		Assert.That(_context.Scripts.GetScripts().Select(s => s.Id), Is.EqualTo(new[] { "s1" }));
	}

	[Test]
	public async Task A_host_state_push_fills_GetWidgets_and_Exists()
	{
		_link.PushHostState(HostApis.Widgets,
			new List<WidgetTargetInfo>
			{
				new() { Id = "w1", Label = "Widget 1", Location = "Profile / Folder", Type = "action-button" }
			});

		await WaitForAsync(() => _context.Widgets.GetWidgets().Count > 0);

		Assert.Multiple(() =>
		{
			Assert.That(_context.Widgets.Exists("w1"), Is.True);
			Assert.That(_context.Widgets.Exists("nope"), Is.False);
		});
	}

	[Test]
	public async Task A_plugin_that_never_uses_adb_keeps_working_after_the_host_pushes_adb_state()
	{
		_link.PushHostState(HostApis.Adb,
			new AdbStateDto
			{
				Access = AdbAccessStates.Available,
				Devices = [new AdbDeviceStateDto { Serial = "emulator-5554", State = AdbDeviceStates.Online }],
				Revision = 1
			});
		_link.PushHostState(HostApis.Deck,
			new DeckStateDto { Folders = [new DeckFolder { Id = "f1", Label = "Folder 1" }] });

		await WaitForAsync(() => _context.Deck.GetFolders().Count > 0);
		var result = await _context.Scripts.RunAsync("script-1");

		Assert.Multiple(() =>
		{
			Assert.That(_context.Deck.GetFolders().Select(f => f.Id), Is.EqualTo(new[] { "f1" }));
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(_scriptApi.RanScripts, Is.EqualTo(new[] { "script-1" }));
		});
	}


	[Test]
	public async Task The_adb_state_tells_the_plugin_the_default_device_and_which_device_lacks_usb_permission()
	{
		var devices = new RemoteAndroidDeviceManager(_hostInvoker, _stateCache, Serilog.Core.Logger.None);
		_link.PushHostState(HostApis.Adb,
			new AdbStateDto
			{
				Access = AdbAccessStates.Available,
				Devices =
				[
					new AdbDeviceStateDto { Serial = "emulator-5554", State = AdbDeviceStates.Online },
					new AdbDeviceStateDto
					{
						Serial = "R5CT20ABCDE", State = AdbDeviceStates.Unauthorized, LacksUsbPermission = true
					}
				],
				DefaultDeviceSerial = "emulator-5554",
				Revision = 1
			});

		await WaitForAsync(() => devices.Devices.Count == 2);

		Assert.Multiple(() =>
		{
			Assert.That(devices.DefaultDevice?.Serial, Is.EqualTo("emulator-5554"));
			Assert.That(devices.FindDevice("R5CT20ABCDE")!.State,
				Is.EqualTo(MacroDeck.Sdk.Android.AndroidDeviceState.Unauthorized));
			Assert.That(devices.FindDevice("R5CT20ABCDE")!.LacksUsbPermission, Is.True);
			Assert.That(devices.FindDevice("emulator-5554")!.LacksUsbPermission, Is.False);
		});
	}

	[Test]
	public async Task A_plugin_that_never_uses_companion_devices_keeps_working_after_the_host_pushes_their_state()
	{
		_link.PushHostState(HostApis.CompanionDevices,
			new CompanionDevicesStateDto
			{
				Access = CompanionDeviceAccessStates.Available,
				Devices = [new CompanionDeviceStateDto { DeviceId = Guid.NewGuid().ToString("D"), ReadySequence = 1 }],
				Revision = 1
			});
		_link.PushHostState(HostApis.Deck,
			new DeckStateDto { Folders = [new DeckFolder { Id = "f1", Label = "Folder 1" }] });

		await WaitForAsync(() => _context.Deck.GetFolders().Count > 0);
		var result = await _context.Scripts.RunAsync("script-1");

		Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
	}

	[Test]
	public async Task The_companion_devices_state_lists_the_devices_a_plugin_may_use()
	{
		var phone = Guid.NewGuid();
		using var devices = new RemoteCompanionDeviceApi(_hostInvoker, _stateCache, Serilog.Core.Logger.None);
		_link.PushHostState(HostApis.CompanionDevices,
			new CompanionDevicesStateDto
			{
				Access = CompanionDeviceAccessStates.Available,
				Devices =
				[
					new CompanionDeviceStateDto
					{
						DeviceId = phone.ToString("D"), ReadySequence = 4, BatteryLevelPercent = 64,
						Capabilities = ["focus"]
					}
				],
				Revision = 1
			});

		await WaitForAsync(() => devices.Devices.Count == 1);

		Assert.Multiple(() =>
		{
			Assert.That(devices.Access, Is.EqualTo(MacroDeck.Sdk.Companion.CompanionDeviceAccess.Available));
			Assert.That(devices.FindDevice(phone)!.State.BatteryLevelPercent, Is.EqualTo(64));
			Assert.That(devices.FindDevice(phone)!.State.Capabilities, Does.Contain("focus"));
		});
	}

	[Test]
	public async Task A_desktop_notification_a_permitted_plugin_shows_reaches_the_hosts_desktop_notifications()
	{
		_desktopAccess.Allowed = true;
		var notifier = new RemoteDesktopNotifier(_hostInvoker, _stateCache, Serilog.Core.Logger.None);
		_link.PushHostState(HostApis.DesktopNotifications, new DesktopNotificationsStateDto { Supported = true });
		await WaitForAsync(() => notifier.IsSupported);

		await notifier.ShowAsync("Build finished", "All green");

		Assert.That(_desktop.Shown, Is.EqualTo(new[] { ("Build finished", "All green") }));
	}

	[Test]
	public async Task
		A_desktop_notification_from_a_plugin_without_the_permission_is_refused_without_failing_the_plugin()
	{
		_desktopAccess.Allowed = false;
		var notifier = new RemoteDesktopNotifier(_hostInvoker, _stateCache, Serilog.Core.Logger.None);
		_link.PushHostState(HostApis.DesktopNotifications, new DesktopNotificationsStateDto { Supported = true });
		await WaitForAsync(() => notifier.IsSupported);

		await notifier.ShowAsync("Hello", "World");
		var refusal = await Assert.ThrowsAsync<HostInvocationException>(() => _hostInvoker.InvokeAsync(
			HostApis.DesktopNotifications,
			HostOperations.DesktopNotifications.Show,
			new DesktopNotificationShowArguments { Title = "Hello", Message = "World" },
			CancellationToken.None));

		Assert.Multiple(() =>
		{
			Assert.That(_desktop.Shown, Is.Empty);
			Assert.That(refusal!.Code, Is.EqualTo("DESKTOP_NOTIFICATIONS_NOT_ALLOWED"));
		});
	}

	private sealed class RecordingDesktopNotifier : IDesktopNotifier
	{
		private readonly Lock _gate = new();
		private readonly List<(string Title, string Message)> _shown = [];

		public IReadOnlyList<(string Title, string Message)> Shown
		{
			get
			{
				lock (_gate)
				{
					return [.. _shown];
				}
			}
		}

		public bool IsSupported => true;

		public Task ShowAsync(string title, string message, CancellationToken cancellationToken = default)
		{
			lock (_gate)
			{
				_shown.Add((title, message));
			}

			return Task.CompletedTask;
		}
	}

	[Test]
	public async Task A_page_a_permitted_plugin_opens_in_answer_to_the_user_reaches_the_hosts_browser_once()
	{
		_browserAccess.Allowed = true;
		var browser = new RemoteHostBrowser(_hostInvoker, _stateCache, Serilog.Core.Logger.None);
		_link.PushHostState(HostApis.Browser, new BrowserStateDto { Supported = true });
		await WaitForAsync(() => browser.IsSupported);
		_browserGrants.Grant(PluginId);

		var first = await browser.OpenAsync(new Uri("https://example.com/issue/1"));
		var second = await browser.OpenAsync(new Uri("https://example.com/issue/2"));

		Assert.Multiple(() =>
		{
			Assert.That(first, Is.EqualTo(HostBrowserOpenResult.Opened));
			Assert.That(second, Is.EqualTo(HostBrowserOpenResult.OutsideInteraction));
			Assert.That(_browserOpener.Opened, Is.EqualTo(new[] { "https://example.com/issue/1" }));
		});
	}

	[Test]
	public async Task A_page_from_a_plugin_without_the_permission_is_refused_as_not_allowed()
	{
		_browserAccess.Allowed = false;
		var browser = new RemoteHostBrowser(_hostInvoker, _stateCache, Serilog.Core.Logger.None);
		_link.PushHostState(HostApis.Browser, new BrowserStateDto { Supported = false });
		await WaitForAsync(() => _stateCache.Get<BrowserStateDto>(HostApis.Browser) is not null);
		_browserGrants.Grant(PluginId);

		var result = await browser.OpenAsync(new Uri("https://example.com/issue/1"));

		Assert.Multiple(() =>
		{
			Assert.That(result, Is.EqualTo(HostBrowserOpenResult.NotAllowed));
			Assert.That(_browserOpener.Opened, Is.Empty);
		});
	}

	private sealed class SwitchableBrowserAccess : IPluginBrowserAccessPolicy
	{
		public bool Allowed { get; set; }

		public bool IsAllowed(string pluginId)
		{
			return Allowed;
		}
	}

	private sealed class RecordingUrlOpener : IExternalUrlOpener
	{
		private readonly Lock _gate = new();
		private readonly List<string> _opened = [];

		public IReadOnlyList<string> Opened
		{
			get
			{
				lock (_gate)
				{
					return [.. _opened];
				}
			}
		}

		public Result<ExternalUrlOpenError> Open(string? url)
		{
			lock (_gate)
			{
				_opened.Add(url ?? string.Empty);
			}

			return Result.Ok<ExternalUrlOpenError>();
		}
	}

	private sealed class SwitchableDesktopNotificationAccess : IPluginDesktopNotificationAccessPolicy
	{
		public bool Allowed { get; set; }

		public bool IsAllowed(string pluginId)
		{
			return Allowed;
		}
	}

	[Test]
	public async Task Notify_lands_in_the_hosts_notification_store()
	{
		_context.Notifications.Notify(new UserNotificationRequest { Title = "Hello" });

		await WaitForAsync(() => _notificationStore.Raised.Count > 0);

		Assert.That(_notificationStore.Raised.Single().Title, Is.EqualTo("Hello"));
	}

	[Test]
	public async Task Dismiss_reaches_the_hosts_notification_store()
	{
		_context.Notifications.Dismiss("my-key");

		await WaitForAsync(() => _notificationStore.DismissedKeys.Count > 0);

		Assert.That(_notificationStore.DismissedKeys.Single(), Does.Contain("my-key"));
	}

	[Test]
	public void Notify_never_throws_into_the_caller_even_when_there_is_no_connection()
	{
		_state.ActiveConnection = null;

		Assert.DoesNotThrow(() => _context.Notifications.Notify(new UserNotificationRequest { Title = "Hello" }));
	}

	[Test]
	public void Dismiss_never_throws_into_the_caller_even_when_there_is_no_connection()
	{
		_state.ActiveConnection = null;

		Assert.DoesNotThrow(() => _context.Notifications.Dismiss("key"));
	}


	[Test]
	public async Task Publish_reaches_the_host_through_event_publish_not_host_invoke_with_the_plugins_id_stamped()
	{
		_context.Events.Publish("something-happened", new Dictionary<string, object?> { ["value"] = 1 });

		await WaitForAsync(() => _eventBus.Published.Count > 0);

		Assert.That(_eventBus.Published.Single().EventId, Does.StartWith(PluginId));
	}

	[TestCase(double.NaN)]
	[TestCase(double.PositiveInfinity)]
	[TestCase(double.NegativeInfinity)]
	public async Task Publish_with_a_non_finite_number_neither_throws_nor_reaches_the_host(double value)
	{
		Assert.DoesNotThrow(() => _context.Events.Publish("bad-reading",
			new Dictionary<string, object?> { ["value"] = value }));
		Assert.DoesNotThrow(() => _context.Events.Publish("bad-reading",
			new Dictionary<string, object?> { ["values"] = new List<object?> { 1, value } }));
		_context.Events.Publish("good-reading", new Dictionary<string, object?> { ["value"] = 1 });

		await WaitForAsync(() => _eventBus.Published.Count > 0);
		await Task.Delay(200);

		Assert.That(_eventBus.Published.Select(occurrence => occurrence.EventId),
			Is.EqualTo(new[] { $"{PluginId}::good-reading" }));
	}

	[Test]
	public void Publish_never_throws_into_the_caller_even_when_there_is_no_connection()
	{
		_state.ActiveConnection = null;

		Assert.DoesNotThrow(() => _context.Events.Publish("something-happened"));
	}


	[Test]
	public async Task RequestItemPicker_reaches_the_host_when_the_correlation_names_a_live_execute()
	{
		_invoker.LiveExecuteCorrelations.Add((PluginId, "live-correlation"));
		var interactions = new RemoteActionInteractions(_hostInvoker, Serilog.Core.Logger.None, "live-correlation");

		interactions.RequestItemPicker(null, "instance-1", MusicPlayerCatalogItemKind.Track);

		await WaitForAsync(() => _actionInteractions.ItemPickerRequests.Count > 0);

		Assert.That(_actionInteractions.ItemPickerRequests.Single().InstanceId, Is.EqualTo("instance-1"));
	}

	[Test]
	public async Task RequestDevicePicker_is_refused_and_never_throws_when_the_correlation_is_not_a_live_execute()
	{
		var interactions = new RemoteActionInteractions(_hostInvoker, Serilog.Core.Logger.None, "forged-correlation");

		Assert.DoesNotThrow(() => interactions.RequestDevicePicker(null, "instance-1", true));

		await Task.Delay(50);
		Assert.That(_actionInteractions.DevicePickerRequests, Is.Empty);
	}

	[Test]
	public void RequestItemPicker_never_throws_into_the_caller_even_when_there_is_no_connection()
	{
		_state.ActiveConnection = null;
		var interactions = new RemoteActionInteractions(_hostInvoker, Serilog.Core.Logger.None, "whatever");

		Assert.DoesNotThrow(() => interactions.RequestItemPicker(null, "instance-1", MusicPlayerCatalogItemKind.Track));
	}

	[Test]
	public async Task A_snapshot_a_patch_and_a_fault_reach_the_hosts_ui_session_sink()
	{
		var tree = "{\"revision\":1,\"surface\":{\"kind\":\"config\",\"sessionMode\":\"exclusive\","
			+ "\"attributes\":{}},\"root\":{\"id\":\"root\",\"type\":\"panel\"}}";
		var patch = "{\"fromRevision\":1,\"toRevision\":2,\"operations\":[]}";

		await _hostInvoker.InvokeAsync(HostApis.Ui,
			HostOperations.Ui.Snapshot,
			new { sessionId = "s1", tree = JsonElement.Parse(tree) },
			CancellationToken.None);

		await _hostInvoker.InvokeAsync(HostApis.Ui,
			HostOperations.Ui.Patch,
			new { sessionId = "s1", patch = JsonElement.Parse(patch) },
			CancellationToken.None);

		await _hostInvoker.InvokeAsync(HostApis.Ui,
			HostOperations.Ui.Fault,
			new { sessionId = "s1", code = "PROVIDER_FAULTED", message = "gone" },
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(_uiSessions.Snapshots.Single().SessionId, Is.EqualTo("s1"));
			Assert.That(_uiSessions.Snapshots.Single().ProviderId, Is.EqualTo(PluginId));
			Assert.That(_uiSessions.Patches.Single().SessionId, Is.EqualTo("s1"));
			Assert.That(_uiSessions.Faults.Single().Code, Is.EqualTo("PROVIDER_FAULTED"));
		});
	}

	[Test]
	public async Task Reported_parameter_values_reach_the_hosts_ui_session_sink_as_the_calling_plugins()
	{
		await _hostInvoker.InvokeAsync(HostApis.Ui,
			HostOperations.Ui.ReportParameterValues,
			new UiReportParameterValuesArguments
			{
				SessionId = "s1",
				Values = new Dictionary<string, JsonElement> { ["title"] = JsonSerializer.SerializeToElement("x") }
			},
			CancellationToken.None);

		Assert.That(_uiSessions.ParameterValues.Single(), Is.EqualTo((PluginId, "s1", "{\"title\":\"x\"}")));
	}

	[Test]
	public async Task A_reload_reaches_the_hosts_ui_session_sink_as_a_reload_and_not_a_fault()
	{
		await _hostInvoker.InvokeAsync(HostApis.Ui,
			HostOperations.Ui.Reload,
			new { sessionId = "s1" },
			CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(_uiSessions.Reloads, Is.EqualTo(new[] { (PluginId, "s1") }));
			Assert.That(_uiSessions.Faults, Is.Empty);
		});
	}

	[Test]
	public async Task A_refused_ui_payload_comes_back_to_the_plugin_as_its_own_host_result_error()
	{
		_uiSessions.Verdict = UiSessionIngestResult.Reject(UiSessionErrorCodes.PayloadTooLarge, "too big");

		var exception = await Assert.CatchAsync<HostInvocationException>(async () => await _hostInvoker.InvokeAsync(
			HostApis.Ui,
			HostOperations.Ui.Patch,
			new { sessionId = "s1", patch = JsonElement.Parse("{\"fromRevision\":1,\"toRevision\":2}") },
			CancellationToken.None));

		Assert.That(exception!.Code, Is.EqualTo(UiSessionErrorCodes.PayloadTooLarge));
	}

	private static async Task WaitForAsync(Func<bool> condition, TimeSpan? timeout = null)
	{
		var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));

		while (DateTime.UtcNow < deadline)
		{
			if (condition())
			{
				return;
			}

			await Task.Delay(5);
		}

		Assert.Fail("The condition was never met.");
	}
}

/// <summary>
/// Records what the <c>ui</c> host api delivered, and can refuse it - the refusal is how a provider
/// learns from its own <c>host.result</c> that a payload was rejected.
/// </summary>
internal sealed class RecordingUiSessionSink : IUiSessionSink
{
	public List<(string ProviderId, string SessionId, byte[] Tree)> Snapshots { get; } = [];

	public List<(string ProviderId, string SessionId, byte[] Patch)> Patches { get; } = [];

	public List<(string ProviderId, string SessionId, string Code, string? Message)> Faults { get; } = [];

	public List<(string ProviderId, string SessionId)> Reloads { get; } = [];

	public UiSessionIngestResult Verdict { get; set; } = UiSessionIngestResult.Accept();

	public UiSessionIngestResult PublishSnapshot(string providerId, string sessionId, UiRawJson tree)
	{
		Snapshots.Add((providerId, sessionId, tree.Utf8.ToArray()));
		return Verdict;
	}

	public UiSessionIngestResult PublishPatch(string providerId, string sessionId, UiRawJson patch)
	{
		Patches.Add((providerId, sessionId, patch.Utf8.ToArray()));
		return Verdict;
	}

	public void PublishFault(string providerId, string sessionId, string code, string? message)
	{
		Faults.Add((providerId, sessionId, code, message));
	}

	public void PublishReload(string providerId, string sessionId)
	{
		Reloads.Add((providerId, sessionId));
	}

	public List<(string ProviderId, string SessionId, string Values)> ParameterValues { get; } = [];

	public UiSessionIngestResult PublishParameterValues(
		string providerId,
		string sessionId,
		IReadOnlyDictionary<string, JsonElement> values)
	{
		ParameterValues.Add((providerId, sessionId, JsonSerializer.Serialize(values)));
		return Verdict;
	}
}

internal sealed class RecordingWidgetDataReader : IWidgetDataReader, IWidgetDataWriter
{
	private readonly Dictionary<(string Owner, string WidgetId), WidgetDataSnapshot> _stored = [];

	public List<string> Owners { get; } = [];

	public Task<WidgetDataWriteResult> WriteAsync(
		string ownerId,
		string widgetId,
		JsonElement data,
		CancellationToken cancellationToken = default)
	{
		lock (Owners)
		{
			Owners.Add(ownerId);
		}

		var stored = _stored.FirstOrDefault(entry => entry.Key.WidgetId == widgetId);
		if (stored.Value is null)
		{
			return Task.FromResult(WidgetDataWriteResult.Failed(WidgetDataWriteError.NotFound));
		}

		if (stored.Key.Owner != ownerId)
		{
			return Task.FromResult(WidgetDataWriteResult.Failed(WidgetDataWriteError.NotOwned, "not yours"));
		}

		if (data.ValueKind != JsonValueKind.Object
			|| data.TryGetProperty("count", out var count)
			&& count.ValueKind != JsonValueKind.Number)
		{
			return Task.FromResult(WidgetDataWriteResult.Failed(WidgetDataWriteError.InvalidData, "/count: number"));
		}

		_stored[stored.Key] = stored.Value with { Data = data.Clone() };
		return Task.FromResult(WidgetDataWriteResult.Succeeded());
	}

	public void Store(
		string ownerId,
		string widgetId,
		string widgetTypeId,
		string json,
		WidgetGridPlacement? placement = null)
	{
		using var document = JsonDocument.Parse(json);
		_stored[(ownerId, widgetId)] = new WidgetDataSnapshot(widgetId, widgetTypeId, document.RootElement.Clone())
		{
			Placement = placement
		};
	}

	public WidgetDataSnapshot? Read(string ownerId, string widgetId)
	{
		lock (Owners)
		{
			Owners.Add(ownerId);
		}

		return _stored.GetValueOrDefault((ownerId, widgetId));
	}

	public IReadOnlyList<OwnedWidget> ListOwned(string ownerId)
	{
		lock (Owners)
		{
			Owners.Add(ownerId);
		}

		return
		[
			.. _stored.Where(entry => entry.Key.Owner == ownerId)
				.Select(entry => new OwnedWidget
				{
					WidgetId = entry.Key.WidgetId, WidgetTypeId = entry.Value.WidgetTypeId
				})
		];
	}
}

internal sealed class FixedVariableHistory : IVariableHistory
{
	private int _open;

	public IReadOnlyList<double> Values { get; set; } = [];

	public List<(string Name, int Capacity)> Requested { get; } = [];

	public int OpenWindows => Volatile.Read(ref _open);

	public Application.Variables.IVariableHistoryWindow Open(
		string variableName,
		int capacity,
		string? scopeRefId = null)
	{
		Requested.Add((variableName, capacity));
		Interlocked.Increment(ref _open);
		return new Window(this);
	}

	private sealed class Window(FixedVariableHistory owner) : Application.Variables.IVariableHistoryWindow
	{
		public IReadOnlyList<double> Values => owner.Values;

		public string? ScopeRefId => null;

		public event EventHandler? Changed
		{
			add { }
			remove { }
		}

		public void Dispose()
		{
			Interlocked.Decrement(ref owner._open);
		}
	}
}

internal sealed class CallbackBindingStore : IVariableBindingStore
{
	public List<Domain.Entities.VariableBinding> Bindings { get; private set; } = [];

	public IReadOnlyList<Domain.Entities.VariableBinding> Load()
	{
		return Bindings;
	}

	public bool TryLoad(out IReadOnlyList<Domain.Entities.VariableBinding> bindings)
	{
		bindings = [.. Bindings];
		return true;
	}

	public bool Save(IEnumerable<Domain.Entities.VariableBinding> bindings)
	{
		Bindings = [.. bindings];
		return true;
	}
}
