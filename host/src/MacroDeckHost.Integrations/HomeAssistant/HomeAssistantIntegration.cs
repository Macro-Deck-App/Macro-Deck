using MacroDeckHost.Integrations.HomeAssistant.Actions;
using MacroDeckHost.Integrations.HomeAssistant.Configuration;
using MacroDeckHost.Integrations.HomeAssistant.Connections;
using MacroDeckHost.Integrations.HomeAssistant.Events;
using MacroDeckHost.Integrations.HomeAssistant.Migration;
using MacroDeckHost.Integrations.HomeAssistant.Protocol;
using MacroDeckHost.Integrations.HomeAssistant.Providers;
using MacroDeck.Localization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Batteries;
using MacroDeck.Sdk.Calendar;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Identity;
using MacroDeck.Sdk.Issues;
using MacroDeck.Sdk.Logging;
using MacroDeck.Sdk.Migration;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.HomeAssistant.State;
using MacroDeckHost.Integrations.HomeAssistant.Variables;
using MacroDeckHost.Localization;
using Serilog;

namespace MacroDeckHost.Integrations.HomeAssistant;

[MacroDeckIntegration]
public sealed class HomeAssistantIntegration
	: IIntegration,
		IConfigFlowProvider,
		IVariableProvider,
		IIntegrationIconProvider,
		IEventProvider,
		IDynamicEventOptionsProvider,
		IIntegrationIssueProvider,
		IMigrationProvider,
		IConfigEntryLifecycle,
		IBatteryProvider,
		ICalendarProvider,
		IDisposable
{
	public const string IntegrationId = "app.macro-deck.homeassistant";

	internal const string BrandName = "Home Assistant";

	internal const string AuthInvalidIssueId = "auth-invalid";
	internal const string CertificateIssueId = "certificate-untrusted";
	internal const string UnreachableIssueId = "unreachable";
	internal const string MissingEntitiesIssueId = "missing-entities";
	internal const string LimitedEventAccessIssueId = "limited-event-access";

	private const int NamedMissingEntities = 5;

	private static readonly ILogger _logger = IntegrationLog.For<HomeAssistantIntegration>(IntegrationId);
	private static readonly byte[] _icon = LoadIcon();

	private readonly HomeAssistantVariableAccessor _variableAccessor = new();
	private readonly HomeAssistantVariableCatalog _dynamicVariables;
	private readonly HomeAssistantBatteryProvider _batteries;
	private readonly Func<IHomeAssistantClient> _clientFactory;
	private readonly HomeAssistantCalendars _calendars;

	private HomeAssistantConnection? _connection;
	private HomeAssistantEventEmitter? _events;
	private IIntegrationConfig? _config;
	private IIntegrationContext? _context;

	public HomeAssistantIntegration()
		: this(() => new HomeAssistantClient(), new HomeAssistantCalendarApi(), TimeProvider.System)
	{
	}

	internal HomeAssistantIntegration(Func<IHomeAssistantClient> clientFactory)
		: this(clientFactory, new HomeAssistantCalendarApi(), TimeProvider.System)
	{
	}

	internal HomeAssistantIntegration(
		Func<IHomeAssistantClient> clientFactory,
		HomeAssistantCalendarApi calendarApi,
		TimeProvider time)
	{
		_clientFactory = clientFactory;
		_calendars = new HomeAssistantCalendars(calendarApi, ConnectionSeesCalendars, RememberCalendarsAsync);
		_batteries = new HomeAssistantBatteryProvider(() => _connection);
		Actions = HomeAssistantActions.Create(() => _connection, _variableAccessor, time);
		_dynamicVariables = new HomeAssistantVariableCatalog(() => _connection?.Catalog ?? HomeAssistantCatalog.Empty,
			entityIds => _connection?.UpdateWatchedEntities(entityIds),
			() => _connection);
	}

	public string Id => IntegrationId;

	public LocalizedText Name => BrandName;

	public string Version => "1.0.0";

	public bool IsInitialized { get; private set; }

	public IReadOnlyList<IActionDefinition> Actions { get; }

	public string IconMimeType => "image/svg+xml";

	public IReadOnlyList<EventDefinition> EventDefinitions => HomeAssistantEventDefinitions.All;

	public bool AllowsMultipleConfigurations => false;

	public IReadOnlyList<IIntegrationMigration> Migrations { get; } = [new HomeAssistantMacroDeck2Migration()];

	public IReadOnlyList<VariableDefinition> Variables { get; } =
	[
		VariableDefinition.Eager("homeassistant_is_connected",
				VariableType.Boolean,
				refreshInterval: TimeSpan.FromSeconds(2))
			with
			{
				DisplayName = AppStrings.Integrations.HomeAssistant.Variables.IsConnected()
			},
		VariableDefinition.Eager("homeassistant_version", VariableType.Text, refreshInterval: TimeSpan.FromSeconds(30))
			with
			{
				DisplayName = AppStrings.Integrations.HomeAssistant.Variables.Version()
			},
		VariableDefinition.Eager("homeassistant_location_name",
				VariableType.Text,
				refreshInterval: TimeSpan.FromSeconds(30))
			with
			{
				DisplayName = AppStrings.Integrations.HomeAssistant.Variables.LocationName()
			},
		VariableDefinition.Eager("homeassistant_entity_count",
				VariableType.Numeric,
				refreshInterval: TimeSpan.FromSeconds(30))
			with
			{
				DisplayName = AppStrings.Integrations.HomeAssistant.Variables.EntityCount()
			}
	];

	public byte[] GetIcon()
	{
		return _icon;
	}

	public IConfigFlow CreateConfigFlow()
	{
		return new HomeAssistantConfigFlow(_clientFactory);
	}

	public bool SupportsCatalog => true;

	public bool SupportsPush => HomeAssistantVariableCatalog.SupportsPush;

	public bool SupportsSearch => HomeAssistantVariableCatalog.SupportsSearch;

	public string CatalogName => HomeAssistantVariableCatalog.CatalogName;

	public ValueTask<VariableCatalogPage> DiscoverAsync(
		VariableCatalogQuery query,
		CancellationToken cancellationToken = default)
	{
		return _dynamicVariables.DiscoverAsync(query, cancellationToken);
	}

	public async ValueTask<VariableDefinition?> ResolveAsync(
		string localId,
		CancellationToken cancellationToken = default)
	{
		var eager = Variables.FirstOrDefault(v => string.Equals(v.ResolvedId, localId, StringComparison.Ordinal));
		return eager ?? await _dynamicVariables.ResolveAsync(localId, cancellationToken).ConfigureAwait(false);
	}

	public ValueTask<IReadOnlyList<VariableValue>> SubscribeAsync(
		IReadOnlyCollection<string> localIds,
		CancellationToken cancellationToken = default)
	{
		return _dynamicVariables.SubscribeAsync(localIds, cancellationToken);
	}

	public Task OnAttachedAsync(IVariableSink sink, CancellationToken cancellationToken = default)
	{
		return _dynamicVariables.OnAttachedAsync(sink, cancellationToken);
	}

	public async Task InitializeAsync(IIntegrationContext context)
	{
		IntegrationHttp.Use(context.Http);
		_variableAccessor.Current = context.Variables;
		_variableAccessor.UserVariables = context.UserVariables;
		_events = new HomeAssistantEventEmitter(context.Events);
		_config = context.Config;
		_context = context;

		// Must finish before ConnectFromConfig reads WatchedEntities: a successful migration clears that
		// key, and the migration's own bindings - not the config-flow leftovers - are what should back the
		// user's ha_* variables from here on.
		await RunWatchedEntityMigrationAsync(context);

		await ConnectFromConfig(context, CancellationToken.None);
		IsInitialized = true;
	}

	public async Task<bool> ReloadEntriesAsync(CancellationToken cancellationToken = default)
	{
		if (!IsInitialized || _context is not { } context)
		{
			return false;
		}

		var entries = await context.Config.GetEntriesAsync(cancellationToken);
		if (entries.Count == 0)
		{
			return false;
		}

		await ConnectFromConfig(context, cancellationToken);
		return true;
	}

	Task IBatteryProvider.InitializeAsync(IBatteryProviderContext context, CancellationToken cancellationToken)
	{
		return _batteries.InitializeAsync(context, cancellationToken);
	}

	Task IBatteryProvider.ShutdownAsync(CancellationToken cancellationToken)
	{
		return _batteries.ShutdownAsync(cancellationToken);
	}

	private static async Task RunWatchedEntityMigrationAsync(IIntegrationContext context)
	{
		var migration = new HomeAssistantWatchedEntityMigration(context.Config);
		if (await migration.HasRunAsync())
		{
			return;
		}

		var requests = new List<VariableBindingRequest>();
		foreach (var request in await migration.BuildAsync())
		{
			if (VariableNames.IsValid(request.Name)
				&& MacroDeckId.IsValidLocalId(request.LocalResourceId, LocalIdKind.Resource))
			{
				requests.Add(request);
			}
			else
			{
				_logger.Warning(
					"Home Assistant skipped watched entity resource {ResourceId} named {Name}: not bindable",
					request.LocalResourceId,
					request.Name);
			}
		}

		if (requests.Count > 0)
		{
			try
			{
				await context.Variables.BindAsync(requests);
			}
			catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException or ArgumentException)
			{
				// The old watched entities stay stored, so the next start tries again.
				_logger.Warning(ex, "Home Assistant could not carry its watched entities over to variable bindings");
				return;
			}
		}

		await migration.MarkCompletedAsync();
	}

	public Task ShutdownAsync()
	{
		_calendars.Use(null, null, null, false);
		ReplaceConnection(null);

		IsInitialized = false;
		return Task.CompletedTask;
	}

	public void Dispose()
	{
		_connection?.Dispose();
		_connection = null;
		_batteries.Dispose();
		_calendars.Dispose();
	}

	public IReadOnlyList<CalendarAccount> GetAccounts()
	{
		return _calendars.Accounts;
	}

	public Task<IReadOnlyList<CalendarInfo>> GetCalendarsAsync(string accountId, CancellationToken cancellationToken)
	{
		return _calendars.GetCalendarsAsync(accountId, cancellationToken);
	}

	public Task<IReadOnlyList<CalendarEvent>> GetEventsAsync(
		string accountId,
		CalendarEventQuery query,
		CancellationToken cancellationToken)
	{
		return _calendars.GetEventsAsync(accountId, query, cancellationToken);
	}

	public Task<CalendarEvent?> GetEventAsync(
		string accountId,
		string calendarId,
		string eventId,
		CancellationToken cancellationToken)
	{
		return _calendars.GetEventAsync(accountId, calendarId, eventId, cancellationToken);
	}

	// An eager id is "homeassistant-<slot>" and a catalog id is "entity/<entity_id>/<child>", so the two
	// halves of this provider never collide and anything the eager switch does not claim belongs to the
	// catalog.
	public ValueTask<VariableReading> ReadAsync(string localId, CancellationToken cancellationToken = default)
	{
		var state = _connection?.State ?? HomeAssistantState.Disconnected;

		return localId switch
		{
			"homeassistant-is-connected" => ValueTask.FromResult(VariableReading.Of(state.IsConnected)),
			"homeassistant-version" => ValueTask.FromResult(VariableReading.Of(state.Version)),
			"homeassistant-location-name" => ValueTask.FromResult(VariableReading.Of(state.LocationName)),
			"homeassistant-entity-count" => ValueTask.FromResult(VariableReading.Of(state.EntityCount)),
			_ => _dynamicVariables.ReadAsync(localId, cancellationToken)
		};
	}

	public ValueTask<VariableWriteResult> SetValueAsync(
		string localId,
		object? value,
		CancellationToken cancellationToken = default)
	{
		return _dynamicVariables.SetValueAsync(localId, value, cancellationToken);
	}

	public Task<DynamicOptionsResult> GetEventOptionsAsync(
		EventOptionsContext context,
		CancellationToken cancellationToken)
	{
		var connection = _connection;
		var domain = context.CurrentParameters.GetValueOrDefault("domain") as string;

		var result = (context.EventId, context.ParameterName) switch
		{
			(HomeAssistantEventIds.EntityStateChanged or HomeAssistantEventIds.Event, "entityId") =>
				HomeAssistantOptions.Entities(connection, context.Filter, domain),
			(HomeAssistantEventIds.EntityStateChanged, "domain") => HomeAssistantOptions.Domains(connection,
				context.Filter),
			(HomeAssistantEventIds.EntityStateChanged, "toState" or "fromState") => HomeAssistantOptions.Values(
				KnownStates(connection, domain),
				context.Filter),
			(HomeAssistantEventIds.Event, "eventType") => HomeAssistantOptions.EventTypes(connection, context.Filter),
			_ => HomeAssistantOptions.Values([], context.Filter)
		};

		return Task.FromResult(result);
	}

	public Task<IReadOnlyList<IntegrationIssue>> GetIssuesAsync(CancellationToken cancellationToken = default)
	{
		var connection = _connection;
		var issues = new List<IntegrationIssue>();

		if (connection is null)
		{
			return Task.FromResult<IReadOnlyList<IntegrationIssue>>(issues);
		}

		if (connection.AuthInvalid)
		{
			issues.Add(new IntegrationIssue
			{
				Id = AuthInvalidIssueId,
				Title = AppStrings.Integrations.HomeAssistant.Issues.AuthInvalidTitle(),
				Description = AppStrings.Integrations.HomeAssistant.Issues.AuthInvalidDescription(),
				Severity = IntegrationIssueSeverity.Error,
				ActionLabel = AppStrings.Integrations.HomeAssistant.Issues.OpenSetupAction()
			});
		}

		if (connection.CertificateUntrusted)
		{
			issues.Add(new IntegrationIssue
			{
				Id = CertificateIssueId,
				Title = AppStrings.Integrations.HomeAssistant.Issues.CertificateUntrustedTitle(),
				Description = AppStrings.Integrations.HomeAssistant.Issues.CertificateUntrustedDescription(
					connection.Uri.Host),
				Severity = IntegrationIssueSeverity.Error,
				ActionLabel = AppStrings.Integrations.HomeAssistant.Issues.OpenSetupAction()
			});
		}

		if (connection.Unreachable)
		{
			issues.Add(new IntegrationIssue
			{
				Id = UnreachableIssueId,
				Title = AppStrings.Integrations.HomeAssistant.Issues.UnreachableTitle(),
				Description = AppStrings.Integrations.HomeAssistant.Issues.UnreachableDescription(
					connection.Uri.ToString()),
				Severity = IntegrationIssueSeverity.Warning,
				ActionLabel = AppStrings.Integrations.HomeAssistant.Issues.OpenSetupAction()
			});
		}

		if (connection is { IsConnected: true, LimitedEventAccess: true })
		{
			issues.Add(new IntegrationIssue
			{
				Id = LimitedEventAccessIssueId,
				Title = AppStrings.Integrations.HomeAssistant.Issues.LimitedEventAccessTitle(),
				Description = AppStrings.Integrations.HomeAssistant.Issues.LimitedEventAccessDescription(),
				Severity = IntegrationIssueSeverity.Info
			});
		}

		if (connection.MissingEntities is { Count: > 0 } missing)
		{
			issues.Add(new IntegrationIssue
			{
				Id = MissingEntitiesIssueId,
				Title = AppStrings.Integrations.HomeAssistant.Issues.MissingEntitiesTitle(missing.Count),
				Description
					= AppStrings.Integrations.HomeAssistant.Issues.MissingEntitiesDescription(Describe(missing)),
				Severity = IntegrationIssueSeverity.Warning,
				ActionLabel = AppStrings.Integrations.HomeAssistant.Issues.OpenSetupAction()
			});
		}

		return Task.FromResult<IReadOnlyList<IntegrationIssue>>(issues);
	}

	public Task<IssueResolution> ResolveIssueAsync(string issueId, CancellationToken cancellationToken = default)
	{
		return Task.FromResult(issueId switch
		{
			AuthInvalidIssueId or CertificateIssueId or UnreachableIssueId or MissingEntitiesIssueId =>
				IssueResolution.Ok(followUp: IssueResolutionFollowUp.StartConfigFlow),
			_ => IssueResolution.Failed(AppStrings.Integrations.Issues.UnknownIssue())
		});
	}

	private static IReadOnlyList<string> KnownStates(HomeAssistantConnection? connection, string? domain)
	{
		var states = new SortedSet<string>(StringComparer.Ordinal);
		foreach (var entity in (connection?.Catalog ?? HomeAssistantCatalog.Empty).Entities.Values)
		{
			if (entity.State.Length > 0
				&& (domain is not { Length: > 0 } || string.Equals(entity.Domain, domain, StringComparison.Ordinal)))
			{
				states.Add(entity.State);
			}
		}

		return [.. states];
	}

	private static string Describe(IReadOnlyList<string> missing)
	{
		var named = string.Join(", ", missing.Take(NamedMissingEntities));
		return missing.Count > NamedMissingEntities
			? $"{named} and {missing.Count - NamedMissingEntities} more"
			: named;
	}

	private static byte[] LoadIcon()
	{
		var assembly = typeof(HomeAssistantIntegration).Assembly;
		var name = assembly.GetManifestResourceNames()
			.First(n => n.EndsWith("home-assistant-icon.svg", StringComparison.Ordinal));
		using var stream = assembly.GetManifestResourceStream(name)!;
		using var memory = new MemoryStream();
		stream.CopyTo(memory);
		return memory.ToArray();
	}

	private async Task ConnectFromConfig(IIntegrationContext context, CancellationToken cancellationToken)
	{
		var entries = await context.Config.GetEntriesAsync(cancellationToken);
		var entry = entries.Count > 0 ? entries[0] : null;
		if (entry is null)
		{
			_logger.Information("Home Assistant not configured; skipping connection");
			_calendars.Use(null, null, null, false);
			ReplaceConnection(null);
			await _batteries.UpdateSelectionAsync([], cancellationToken);
			return;
		}

		var baseUrl = await context.Config.GetStringAsync(entry.Id, HomeAssistantConfigKeys.BaseUrl, cancellationToken);
		var token = (await context.Config.GetSecretAsync(entry.Id, HomeAssistantConfigKeys.Token, cancellationToken))
			?.Trim();
		var uri = HomeAssistantEndpoint.TryBuild(baseUrl);
		var watchedEntities = HomeAssistantConfigKeys.ParseEntities(
			await context.Config.GetStringAsync(entry.Id, HomeAssistantConfigKeys.WatchedEntities, cancellationToken));
		var batteryEntities = HomeAssistantConfigKeys.ParseEntities(
			await context.Config.GetStringAsync(entry.Id, HomeAssistantConfigKeys.BatteryEntities, cancellationToken));

		ConnectionSettings? settings = null;
		if (uri is null || string.IsNullOrEmpty(token))
		{
			_logger.Warning("Home Assistant config entry {EntryId} is incomplete; skipping", entry.Id);
		}
		else
		{
			settings = new ConnectionSettings(uri, token, watchedEntities);
		}

		var calendarBase = settings is null ? null : HomeAssistantEndpoint.HttpBase(settings.Uri);
		var hasCalendars = calendarBase is not null
			&& await HasCalendarsAsync(context.Config, entry.Id, calendarBase, settings!.Token, cancellationToken);
		_calendars.Use(entry.Id.ToString("D"), calendarBase, settings?.Token, hasCalendars);
		ReplaceConnection(settings);
		await _batteries.UpdateSelectionAsync(batteryEntities, cancellationToken);
	}

	private async Task<bool> HasCalendarsAsync(
		IIntegrationConfig config,
		Guid entryId,
		Uri calendarBase,
		string token,
		CancellationToken cancellationToken)
	{
		var remembered = await config.GetStringAsync(entryId, HomeAssistantConfigKeys.HasCalendars, cancellationToken);
		var stored = string.Equals(remembered, "true", StringComparison.Ordinal);
		if (await _calendars.ProbeAsync(calendarBase, token, cancellationToken) is not { } found)
		{
			return stored;
		}

		var answer = found ? "true" : "false";
		if (!string.Equals(remembered, answer, StringComparison.Ordinal))
		{
			await config.SetStringAsync(entryId, HomeAssistantConfigKeys.HasCalendars, answer, cancellationToken);
		}

		return found;
	}

	private async Task RememberCalendarsAsync(string accountId, CancellationToken cancellationToken)
	{
		if (_context is { } context && Guid.TryParse(accountId, out var entryId))
		{
			await context.Config.SetStringAsync(entryId,
				HomeAssistantConfigKeys.HasCalendars,
				"true",
				cancellationToken);
		}
	}

	private bool ConnectionSeesCalendars()
	{
		return _connection?.Catalog.Entities.Values.Any(state => state.Domain == "calendar") == true;
	}

	private void ReplaceConnection(ConnectionSettings? settings)
	{
		_connection?.Dispose();
		_connection = null;

		var generation = _batteries.BeginConnection();
		if (settings is null)
		{
			_batteries.ConnectionChanged(generation);
			return;
		}

		_connection = new HomeAssistantConnection(_clientFactory,
			settings.Uri,
			settings.Token,
			settings.WatchedEntities,
			_events,
			_dynamicVariables,
			onVariablesChanged: () => _ = _variableAccessor.Current?.RequestRefreshAsync(),
			onBatteryRelevantChange: () => _batteries.ConnectionChanged(generation));
		_connection.Start();
	}

	private sealed record ConnectionSettings(Uri Uri, string Token, IReadOnlyList<string> WatchedEntities);
}
