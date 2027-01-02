using MacroDeckHost.Application.ThirdParty;
using MacroDeckHost.Infrastructure.ThirdParty;
using MacroDeckHost.Infrastructure.Backups.Storage;
using MacroDeckHost.Infrastructure.Backups.Store;
using MacroDeckHost.Infrastructure.Backups.Retention;
using MacroDeckHost.Infrastructure.Backups.Restore;
using MacroDeckHost.Infrastructure.Backups;
using MacroDeckHost.Application.Backups.Storage;
using MacroDeckHost.Application.Backups.Retention;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Batteries;
using MacroDeckHost.Application.ColorPalette;
using MacroDeckHost.Application.Feedback;
using MacroDeckHost.Application.Messaging;
using System.Globalization;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using MacroDeck.Localization;
using MacroDeckHost.Localization;
using MacroDeckHost.Logging;
using MacroDeck.Plugin.Packaging;
using MacroDeck.Plugin.Protocol;
using MacroDeckHost.Application.Actions;
using MacroDeckHost.Application.Actions.Options;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Applications;
using MacroDeckHost.Application.Calendar;
using MacroDeckHost.Application.Email;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Application.Accounts;
using MacroDeckHost.Infrastructure.Accounts;
using MacroDeckHost.Application.Deck;
using MacroDeckHost.Application.Devices;
using MacroDeck.Sdk.Http;
using MacroDeck.Sdk.Input;
using MacroDeck.Sdk.Locale;
using MacroDeck.Sdk.ScreenSavers;
using MacroDeck.Sdk.Themes;
using MacroDeckHost.Application.FolderViews;
using MacroDeckHost.Application.ScreenSavers;
using MacroDeckHost.Application.VideoStreams;
using MacroDeckHost.Application.Ui.Modals;
using MacroDeckHost.Application.Layouts;
using MacroDeckHost.Application.Devices.Surfaces;
using MacroDeckHost.Application.Devices.Surfaces.InProcess;
using MacroDeckHost.Application.Devices.Surfaces.KeyImages;
using MacroDeckHost.Application.Plugins.Capabilities.Adapters.Actions;
using MacroDeckHost.Application.Plugins.Capabilities.Adapters.Devices;
using MacroDeckHost.Application.Plugins.Capabilities.Adapters.Variables;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Network.Http;
using MacroDeckHost.Application.Integrations.ConfigFlow;
using MacroDeckHost.Application.Licensing;
using MacroDeckHost.Application.Keyboard;
using MacroDeckHost.Infrastructure.Keyboard;
using MacroDeckHost.Platform.Keyboard;
using MacroDeckHost.Application.Lifecycle;
using MacroDeckHost.Application.Mcp;
using MacroDeckHost.Infrastructure.Licensing;
using MacroDeckHost.Licensing;
using MacroDeckHost.Mcp;
using MacroDeck.Sdk.Companion;
using MacroDeckHost.CompanionApp;
using MacroDeckHost.Application.CompanionApp;
using MacroDeckHost.Infrastructure.CompanionApp;
using MacroDeckHost.Application.Logging;
using MacroDeckHost.Application.MusicPlayer;
using MacroDeckHost.Application.Notifications;
using MacroDeckHost.Application.Profiles;
using MacroDeckHost.Application.Persistence;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Application.Plugins.Capabilities.Adapters.Ui;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Scripts;
using MacroDeckHost.Application.Ui.Handlers;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Notifications;
using MacroDeckHost.Application.Ui.Sessions;
using MacroDeckHost.Application.Ui.Sessions.InProcess;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Triggers;
using MacroDeckHost.Application.Triggers.Providers;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Application.Variables.Colors;
using MacroDeckHost.Application.Variables.Files;
using MacroDeckHost.Application.Variables.References;
using MacroDeckHost.Application.Variables.Templates;
using MacroDeckHost.Application.Timers;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Application.Widgets.Icons;
using MacroDeckHost.Application.Weather;
using MacroDeckHost.Widgets.AiAgents;
using MacroDeckHost.Widgets.Calendar;
using MacroDeckHost.Widgets.EmailInbox;
using MacroDeckHost.Application.Icons;
using MacroDeckHost.Application.Icons.Included;
using MacroDeckHost.Application.Icons.Ownership;
using MacroDeckHost.Application.Migration;
using MacroDeckHost.Application.Portable;
using MacroDeckHost.Application.Store;
using MacroDeckHost.Application.Store.Installation;
using MacroDeckHost.Application.Store.Issues;
using MacroDeckHost.Application.Store.Operations;
using MacroDeckHost.Application.Store.Reviews;
using MacroDeckHost.Application.Store.Updates;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Infrastructure.Store;
using MacroDeckHost.Infrastructure.Adb;
using MacroDeckHost.Infrastructure.Usb.Native;
using MacroDeckHost.Infrastructure.ClientTargets;
using MacroDeckHost.Infrastructure.Applications;
using MacroDeckHost.Infrastructure.Autostart;
using MacroDeckHost.Infrastructure.BackgroundServices;
using MacroDeckHost.Infrastructure.Variables;
using MacroDeckHost.Infrastructure.Logging;
using MacroDeckHost.Infrastructure.Caching;
using MacroDeckHost.Infrastructure.Deck;
using MacroDeckHost.Infrastructure.IconPacks;
using MacroDeckHost.Infrastructure.Icons;
using MacroDeckHost.Infrastructure.Icons.AppIcons;
using MacroDeckHost.Infrastructure.Lifecycle;
using MacroDeckHost.Infrastructure.MusicPlayer;
using MacroDeckHost.Infrastructure.Network.Discovery;
using MacroDeckHost.Infrastructure.Network.Firewall;
using MacroDeckHost.Infrastructure.Network.Tls;
using MacroDeckHost.Infrastructure.Notifications;
using MacroDeckHost.Infrastructure.Migration;
using MacroDeckHost.Infrastructure.Migration.MacroDeck2;
using MacroDeckHost.Infrastructure.Portable;
using MacroDeckHost.Infrastructure.Rendering;
using MacroDeckHost.Application.Secrets;
using MacroDeckHost.Application.Secrets.Approvals;
using MacroDeckHost.Infrastructure.Integrations;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.OptionsSources;
using MacroDeckHost.Infrastructure.Triggers;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Decks;
using MacroDeck.Sdk.Scripts;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Infrastructure.Secrets;
using MacroDeckHost.Infrastructure.Persistence;
using MacroDeckHost.Infrastructure.Persistence.Repositories;
using MacroDeckHost.Integrations;
using MacroDeckHost.Application.Auth;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Application.Plugins.Compatibility;
using MacroDeckHost.Application.Plugins.Assets;
using MacroDeckHost.Application.Plugins.Capabilities;
using MacroDeckHost.Application.Plugins.IconPacks;
using MacroDeckHost.Application.Plugins.Installation;
using MacroDeckHost.Application.Plugins.Logging;
using MacroDeckHost.Application.Plugins.Pairing;
using MacroDeckHost.Application.Plugins.Runtime;
using MacroDeckHost.Application.Plugins.Trust;
using MacroDeckHost.Plugins.Capabilities.Callbacks;
using MacroDeckHost.Infrastructure.Plugins;
using MacroDeckHost.Infrastructure.Plugins.IconPacks;
using MacroDeckHost.Infrastructure.Plugins.Installation;
using MacroDeckHost.Infrastructure.Plugins.Jobs;
using MacroDeckHost.Infrastructure.Plugins.Trust;
using MacroDeckHost.Api.Support;
using MacroDeckHost.Auth;
using MacroDeckHost.Application.Reset;
using MacroDeckHost.Application.Security.KeyRing;
using MacroDeckHost.Infrastructure.Reset;
using MacroDeckHost.Infrastructure.Security.KeyRing;
using MacroDeckHost.Infrastructure.Auth;
using MacroDeckHost.Plugins;
using MacroDeckHost.Ui;
using MacroDeckHost.Widgets.ActionButton;
using MacroDeckHost.Widgets.Clock;
using MacroDeckHost.Widgets.Battery;
using MacroDeckHost.Widgets.Gauges;
using MacroDeckHost.Widgets.HistoryGraph;
using MacroDeckHost.Widgets.MusicPlayer;
using MacroDeckHost.Widgets.ScreenSavers;
using MacroDeckHost.Widgets.DeveloperPreviews;
using MacroDeckHost.Widgets.Preview;
using MacroDeckHost.Widgets.Slider;
using MacroDeckHost.Widgets.Timers;
using MacroDeckHost.Widgets.Weather;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Extensions;
using Mediator;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Infrastructure.Notifications.Shell;
using MacroDeckHost.Platform.Native;
using MacroDeckHost.Platform.Notifications;
using MacroDeckHost.Plugins.Pairing;
using MacroDeckHost.Application.Announcements;
using MacroDeckHost.Application.HostLocking;
using MacroDeckHost.Infrastructure.Announcements;
using MacroDeckHost.Infrastructure.HostLocking;
using MacroDeckHost.Infrastructure.Themes;

namespace MacroDeckHost;

public class Startup
{
	public void ConfigureServices(IServiceCollection services)
	{
		var paths = new MacroDeckPaths();
		services.AddSingleton<IMacroDeckPaths>(paths);
		services.AddHttpClient();

		services.Configure<JsonOptions>(options =>
		{
			options.SerializerOptions.DefaultIgnoreCondition
				= JsonIgnoreCondition.WhenWritingNull;
		});
		services.AddEndpointsApiExplorer();
		services.AddCors(options =>
		{
			// Deliberately without AllowCredentials: the auth cookies must never be sent
			// cross-origin; API calls authenticate via the Authorization header instead.
			options.AddPolicy("AllowAny",
				builder =>
				{
					builder.SetIsOriginAllowed(_ => true)
						.AllowAnyMethod()
						.AllowAnyHeader();
				});
		});
		if (KeyRingStartupState.IsLocked)
		{
			// FileSigningKeyProvider regenerates and overwrites keys/auth-signing.key whenever it cannot
			// unprotect it, so leaving it registered would destroy the real key on the way past a lock
			// that is meant to be temporary.
			services.AddSingleton<ISigningKeyProvider, EphemeralSigningKeyProvider>();
			services.AddSingleton<IHostIdentityKeyProvider, LockedHostIdentityKeyProvider>();
		}
		else
		{
			services.AddSingleton<ISigningKeyProvider, FileSigningKeyProvider>();
			services.AddSingleton<IHostIdentityKeyProvider, FileHostIdentityKeyProvider>();
		}

		services.AddRateLimiter(options =>
		{
			options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
			options.GlobalLimiter = PartitionedRateLimiter.CreateChained(HostIdentityRateLimit.Create(),
				LegacyLicenseTransferRateLimit.Create(),
				DeviceSetupDiagnosticsRateLimit.Create());
		});

		services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearerOptions>();
		services.AddAuthentication(AuthDefaults.PolicySchemeName)
			.AddPolicyScheme(AuthDefaults.PolicySchemeName,
				"Loopback or JWT",
				options =>
				{
					options.ForwardDefaultSelector = context => LoopbackConnection.IsTrusted(context)
						? AuthDefaults.LoopbackScheme
						: JwtBearerDefaults.AuthenticationScheme;
				})
			.AddScheme<AuthenticationSchemeOptions, LoopbackAuthenticationHandler>(AuthDefaults.LoopbackScheme, null)
			.AddScheme<AuthenticationSchemeOptions, PluginSessionAuthenticationHandler>(PluginAuthSchemes.PluginSession,
				null)
			.AddScheme<AuthenticationSchemeOptions, McpTokenAuthenticationHandler>(McpAuthSchemes.McpToken, null)
			.AddJwtBearer();

		var adminPolicy = new AuthorizationPolicyBuilder()
			.RequireAuthenticatedUser()
			.RequireClaim(AuthDefaults.ScopeClaim, AuthDefaults.AdminScope)
			.Build();
		services.AddAuthorizationBuilder()
			.AddPolicy(AuthPolicies.Admin, adminPolicy)
			.AddPolicy(AuthPolicies.ClientAccess,
				policy =>
				{
					policy.RequireAuthenticatedUser()
						.RequireClaim(AuthDefaults.ScopeClaim, AuthDefaults.AdminScope, AuthDefaults.ClientScope);
				})
			.AddPolicy(AuthPolicies.Mcp,
				policy =>
				{
					policy.AddAuthenticationSchemes(McpAuthSchemes.McpToken)
						.RequireAuthenticatedUser()
						.RequireClaim(AuthDefaults.ScopeClaim, AuthDefaults.McpScope);
				})
			.SetDefaultPolicy(adminPolicy)
			.SetFallbackPolicy(adminPolicy);
		services.AddProblemDetails();
		services.AddControllers();
		services.AddUiTransport(typeof(GetVersionRequestMessageHandler).Assembly);

		// Overrides AddUiTransport's default scoped registration: this handler tracks the last
		// announced version and the in-flight download across calls, and a scoped instance would
		// forget both between requests.
		services
			.AddSingleton<IUiTransportMessageHandler<ReportUpdateStateRequest, ReportUpdateStateResponse>,
				ReportUpdateStateRequestMessageHandler>();

		services.AddSingleton<UiSessionRegistry>();
		services.AddSingleton<IUiResourceStore, UiResourceStore>();
		services.AddSingleton<RemoteUiProviderRegistry>();
		services.AddSingleton<RemoteIconProviderActionRegistry>();
		services.AddSingleton<ActionProviderProbe>();
		services.AddSingleton(provider => new UiProviderRegistry(provider.GetRequiredService<IIntegrationRegistry>(),
			provider.GetRequiredService<IUiSessionSink>,
			provider.GetRequiredService<Serilog.ILogger>(),
			provider.GetRequiredService<UiEventOrigins>));
		services.AddSingleton(provider => new ConfigFlowUiProviderRegistry(provider.GetRequiredService<IUiSessionSink>,
			provider.GetRequiredService<Serilog.ILogger>()));
		services.AddSingleton(provider => new ActionConfigUiProviderRegistry(
			provider.GetRequiredService<IIntegrationRegistry>(),
			provider.GetRequiredService<IUiSessionSink>,
			provider.GetRequiredService<Serilog.ILogger>()));
		services.AddSingleton<IWeatherStateNotifier, WeatherStateNotifier>();
		services.AddSingleton<IWidgetSampleTextResolver, WidgetSampleTextResolver>();
		services.AddSingleton<IBuiltInWidgetUiProvider, WeatherWidgetUiProvider>();
		services.AddSingleton<IBuiltInWidgetUiProvider, ClockWidgetUiProvider>();
		services.AddSingleton<IWidgetIconSourceRegistry, WidgetIconSourceRegistry>();
		services.AddSingleton<IWidgetIconResources, WidgetIconResources>();
		services.AddSingleton<IIconUiResourceRenditions, IconUiResourceRenditions>();
		services.AddSingleton<IWidgetIconProviderResources, WidgetIconProviderResources>();
		services.AddScoped<IWidgetIconService, WidgetIconService>();
		services.AddSingleton<IBuiltInWidgetUiProvider, SliderWidgetUiProvider>();
		services.AddSingleton<IWidgetDefaultShortPress>(provider => new WidgetDefaultShortPress(
			provider.GetRequiredService<IWidgetTypeRegistry>,
			provider.GetRequiredService<IIntegrationRegistry>(),
			provider.GetRequiredService<IWeatherRegistry>(),
			provider.GetRequiredService<ILocalizationResolver>()));
		services.AddSingleton<IWidgetTriggerService, WidgetTriggerService>();
		services.AddSingleton<IBuiltInWidgetUiProvider, ActionButtonWidgetUiProvider>();
		services.AddSingleton<IBuiltInWidgetUiProvider, MusicPlayerWidgetUiProvider>();
		services.AddSingleton<IBuiltInWidgetUiProvider, HistoryGraphWidgetUiProvider>();
		services.AddSingleton<IBuiltInWidgetUiProvider, GaugesWidgetUiProvider>();
		services.AddSingleton<IBuiltInWidgetUiProvider, BatteryWidgetUiProvider>();
		services.AddSingleton<TimerWidgetStore>();
		services.AddSingleton<TimerWidgetVariableWriter>();
		services.AddSingleton<CountdownDurationDrafts>();
		services.AddSingleton<ICountdownDurationPrompt, CountdownDurationPrompt>();
		services.AddSingleton<TimerWidgetCoordinator>();
		services.AddSingleton<TimerWidgetSessionFactory>();
		services.AddSingleton<CountdownWidgetUiProvider>();
		services.AddSingleton<IBuiltInWidgetUiProvider>(provider
			=> provider.GetRequiredService<CountdownWidgetUiProvider>());
		services.AddSingleton<IBuiltInIntegrationUiProvider>(provider
			=> provider.GetRequiredService<CountdownWidgetUiProvider>());
		services.AddSingleton<IBuiltInWidgetUiProvider, StopwatchWidgetUiProvider>();
		services.AddSingleton(provider => new WidgetUiProviderRegistry(provider.GetRequiredService<IFolderCache>(),
			provider.GetRequiredService<IEnumerable<IBuiltInWidgetUiProvider>>(),
			provider.GetRequiredService<IUiSessionSink>,
			provider.GetRequiredService<Serilog.ILogger>(),
			new UnavailableWidgetUiProvider(),
			provider.GetRequiredService<IProfileRegistry>()));
		services.AddSingleton<IWidgetProviderAvailability, WidgetProviderAvailability>();
		services.AddSingleton<UnavailableWidgetSessionRecovery>();
		services.AddSingleton<IWidgetTypeRequirements, WidgetTypeRequirements>();
		services.AddSingleton<WidgetTypeRequirementMonitor>();
		services.AddSingleton<IUiPreviewSource, WidgetUiPreviewSource>();
		services.AddSingleton<IUiPreviewSource>(new IntegrationUiPreviewSource(typeof(IntegrationDiscovery).Assembly));
		services.AddSingleton(provider => new UiPreviewProviderRegistry(
			provider.GetRequiredService<IEnumerable<IUiPreviewSource>>(),
			provider.GetRequiredService<IUiSessionSink>,
			provider.GetRequiredService<Serilog.ILogger>()));
		services.AddSingleton<IUiPreviewSessionOpener, UiPreviewSessionOpener>();
		services.AddSingleton<IPageUiSessionOpener, PageUiSessionOpener>();
		services.AddSingleton<IUiSessionProviderResolver, UiSessionProviderResolver>();
		services.AddSingleton(provider => new IntegrationUiProviderRegistry(
			provider.GetRequiredService<IEnumerable<IBuiltInIntegrationUiProvider>>(),
			provider.GetRequiredService<IUiSessionSink>,
			provider.GetRequiredService<Serilog.ILogger>()));
		services.AddSingleton<IBuiltInIntegrationUiProvider, MusicPlayerPickerUiProvider>();
		services.AddSingleton<IBuiltInIntegrationUiProvider, MusicPlayerDevicePickerUiProvider>();
		services.AddSingleton<IBuiltInIntegrationUiProvider, CalendarUiProvider>();
		services.AddSingleton<AiAgentDialogs>();
		services.AddSingleton<IBuiltInIntegrationUiProvider, AiAgentUiProvider>();
		services.AddSingleton<IBuiltInIntegrationUiProvider, EmailInboxUiProvider>();

		services.AddSingleton<BuiltInScreenSaverProvider>();
		services.AddSingleton<IBuiltInIntegrationUiProvider>(provider
			=> provider.GetRequiredService<BuiltInScreenSaverProvider>());
		services.AddSingleton<IScreenSaverProvider>(provider
			=> provider.GetRequiredService<BuiltInScreenSaverProvider>());
		services.AddSingleton<UiSessionBroker>();
		services.AddSingleton<IUiSessionBroker>(provider => provider.GetRequiredService<UiSessionBroker>());
		services.AddSingleton<IUiSessionSink>(provider => provider.GetRequiredService<UiSessionBroker>());
		services.AddSingleton<IUiEventOriginTracker>(provider => provider.GetRequiredService<UiSessionBroker>());
		services.AddSingleton<UiUploadStore>();
		services.AddSingleton<UiEventOrigins>();
		services.AddSingleton<UiClientFeatures>();
		services.AddSingleton<IConfigUiSessionOpener, ConfigUiSessionOpener>();
		services.AddSingleton<IHostUiCulture, HostUiCulture>();
		services.AddSingleton<IWidgetUiSessionOpener, WidgetUiSessionOpener>();
		services.AddSingleton<IFolderUiSessionOpener, FolderUiSessionOpener>();
		services.AddSingleton<IModalInteractionCoordinator, ModalInteractionCoordinator>();
		services.AddSingleton<IUiInteractionsFactory, UiInteractionsFactory>();
		services.AddSingleton<IModalUiSessionOpener, ModalUiSessionOpener>();
		services.AddHostedService<UiSessionDrainBackgroundService>();
		services.AddHostedService<ModalSessionWatcher>();
		services.AddHostedService<LoopbackPortFileService>();
		services.AddMediator();

		services.AddHostedService<CachingInitializeBackgroundService>();
		services.AddHostedService<PublicTlsCertificateRenewalBackgroundService>();
		services.AddHostedService<DeviceLayoutConstraintWarmupBackgroundService>();
		services.AddHostedService<StarterProfileBackgroundService>();
		services.AddHostedService<AdbBackgroundService>();
		services.AddHostedService<NativeUsbBackgroundService>();
		services.AddHostedService<IntegrationStartupBackgroundService>();
		services.AddHostedService<PluginDeviceSessionWatcher>();
		services.AddHostedService<PluginBatterySessionWatcher>();
		services.AddHostedService<BatteryVariablePublisher>();
		services.AddHostedService<AiAgentVariablePublisher>();
		services.AddHostedService<IconPackInitializerBackgroundService>();
		services.AddHostedService<IconProcessingBackgroundService>();
		services.AddHostedService<IconMasterHashBackfillBackgroundService>();
		services.AddHostedService<ThemeAssetCleanupBackgroundService>();
		services.AddHostedService<LabelRenderBackgroundService>();
		services.AddHostedService<VariableBroadcastBackgroundService>();
		services.AddHostedService<WidgetStateEvalBackgroundService>();
		services.AddHostedService<WidgetIconProviderPollService>();
		services.AddHostedService<TimerWidgetBackgroundService>();
		services.AddHostedService<EventDispatchBackgroundService>();
		services.AddHostedService<ServerLifecycleEventBackgroundService>();
		services.AddHostedService<ScheduledEventBackgroundService>();
		services.AddHostedService<BackupScheduleBackgroundService>();
		services.AddHostedService<VariableInitializeBackgroundService>();
		services.AddHostedService<TemplateVariableBackgroundService>();
		services.AddHostedService<MinuteClockBackgroundService>();
		services.AddHostedService<FileVariableShutdownBackgroundService>();
		services.AddHostedService<IntegrationVariablePollingBackgroundService>();
		services.AddHostedService<VariableBindingRestoreBackgroundService>();
		services.AddHostedService<VariableCatalogUpdateBackgroundService>();
		services.AddHostedService<MusicPlayerStateBroadcastBackgroundService>();
		services.AddHostedService<WeatherStateBroadcastBackgroundService>();
		services.AddHostedService<IntegrationCapabilityDataBroadcastBackgroundService>();
		services.AddHostedService<CalendarSyncBackgroundService>();
		services.AddHostedService<CalendarTriggerBackgroundService>();
		services.AddHostedService<CalendarWidgetBackgroundService>();
		services.AddHostedService<EmailSyncBackgroundService>();
		services.AddHostedService<AiAgentSyncBackgroundService>();
		services.AddHostedService<IntegrationIssueBroadcastBackgroundService>();
		services.AddHostedService<InstallationIdInitializeBackgroundService>();
		services.AddHostedService<KeyRingProtectionStartupService>();
		services.AddHostedService<PublicListenerUnavailableBackgroundService>();
		services.AddHostedService<RestoreFailureBackgroundService>();
		services.AddHostedService<AutostartRefreshBackgroundService>();
		services.AddHostedService<LogTailBackgroundService>();
		services.AddHostedService<UserNotificationBroadcastBackgroundService>();
		services.AddHostedService<NotificationBroadcastBackgroundService>();
		services.AddHostedService<PluginNotificationResultDelivery>();
		services.AddHostedService<DevicePresenceBackgroundService>();
		services.AddHostedService<ApplicationFocusBackgroundService>();
		services.AddHostedService<HostLockStateBackgroundService>();

		services.AddSingleton<StartupReadiness>();
		services.AddSingleton<LogStreamSubscriptionTracker>();
		services.AddSingleton<ILogFileReader, LogFileReader>();
		services.AddSingleton<UserNotificationStore>();
		services.AddSingleton<NotificationManager>();
		services.AddSingleton<INotificationManager>(provider => provider.GetRequiredService<NotificationManager>());
		services.AddSingleton<IUserNotificationStore>(provider => provider.GetRequiredService<NotificationManager>());
		services.AddSingleton<IPersistenceRecoveryReporter, PersistenceRecoveryNotifier>();
		services.AddScoped<INetworkRestartNotifier, NetworkRestartNotifier>();
		services.AddScoped<IPublicListenerUnavailableNotifier, PublicListenerUnavailableNotifier>();
		services.AddScoped<IRestoreFailureNotifier, RestoreFailureNotifier>();
		services.AddScoped<IRecoveryKeyChangeNotifier, RecoveryKeyChangeNotifier>();
		services.AddScoped<IKeyRingReminderNotifier, KeyRingReminderNotifier>();
		services.AddSingleton<IFontCatalog>(sp => new SkiaFontCatalog(sp.GetRequiredService<IMacroDeckPaths>()));
		services.AddSingleton<IUserFontLibrary, FileSystemUserFontLibrary>();
		services.AddSingleton<IThemeImageProcessor, ImageSharpThemeImageProcessor>();
		services.AddSingleton<IThemeAssetStore, ThemeAssetStore>();
		services.AddSingleton<IThemeCatalog, ThemeCatalog>();
		services.AddScoped<IThemeManager, ThemeManager>();
		services.AddSingleton<LabelRenderChannel>();
		services.AddSingleton<LabelSubscriptionTracker>();
		services.AddSingleton<LabelRenderFailureLog>();
		services.AddScoped<ILabelTextService, LabelTextService>();
		services.AddSingleton<WidgetStateEvalChannel>();
		services.AddSingleton<WidgetStateSubscriptionTracker>();
		services.AddSingleton<WidgetIconEvalChannel>();
		services.AddSingleton<IWidgetIconInvalidator, WidgetIconInvalidator>();
		services.AddSingleton<VariableBroadcastChannel>();
		services.AddSingleton<IVariableChangeNotifier, VariableChangeNotifier>();
		services.AddSingleton<VariableHistory>();
		services.AddSingleton<IVariableHistory>(provider => provider.GetRequiredService<VariableHistory>());
		services.AddSingleton<OwnedVariableHistory>();
		services.AddSingleton<PluginVariableHistoryWindows>();
		services.AddSingleton<IWidgetDataReader, WidgetDataReader>();
		services.AddSingleton<IWidgetDataWriter, WidgetDataWriter>();
		services.AddSingleton(provider => new WidgetDataWriteThrottle(provider.GetRequiredService<TimeProvider>()));
		services.AddSingleton(provider => new WidgetTypeCallbackThrottle(provider.GetRequiredService<TimeProvider>()));
		services.AddSingleton<VariableInterestTracker>();
		services.AddSingleton<VariableBroadcaster>();
		services.AddSingleton<WidgetDerivedStateStore>();
		services.AddSingleton<WidgetAppearanceSchemaProbe>();
		services.AddSingleton<WidgetOptimisticStateStore>();
		services.AddScoped<IWidgetStateService, WidgetStateService>();
		services.AddScoped<IWidgetStateReconciler, WidgetStateReconciler>();
		services.AddSingleton<WidgetStateChangeFlowRunner>();
		services.AddSingleton<IWidgetStatePublisher, WidgetStatePublisher>();
		services.AddSingleton<IWidgetRenderSignals, WidgetRenderSignals>();

		services.AddSingleton<IWidgetVariableIndex, WidgetVariableIndex>();
		services.AddSingleton<IEventSubscriptionIndex, EventSubscriptionIndex>();
		services.AddSingleton<IEventBindingTracker, EventBindingTracker>();
		services.AddSingleton<EventSampleStore>();
		services.AddSingleton<IEventBus, EventBus>();
		services.AddSingleton<IEventRegistry, EventRegistry>();
		services.AddSingleton<IHostEventProvider, CoreEventProvider>();
		services.AddSingleton<IHostEventProvider, TimeEventProvider>();
		services.AddSingleton<MusicPlayerEventProvider>();
		services.AddSingleton<IHostEventProvider>(sp => sp.GetRequiredService<MusicPlayerEventProvider>());
		services.AddSingleton<IHostEventProvider, CalendarEventProvider>();
		services.AddSingleton<EmailEventProvider>();
		services.AddSingleton<IHostEventProvider>(sp => sp.GetRequiredService<EmailEventProvider>());
		services.AddSingleton<IEmailEventPublisher>(sp => sp.GetRequiredService<EmailEventProvider>());
		services.AddSingleton<DeviceConnectionTracker>();
		services.AddSingleton<ProviderDevicePresenceTracker>();
		services.AddSingleton<ILayoutRegistry, LayoutRegistry>();
		services.AddSingleton<LayoutProviderHost>();
		services.AddSingleton<IFolderViewRegistry, FolderViewRegistry>();
		services.AddSingleton<FolderViewProviderHost>();
		services.AddSingleton<IScreenSaverRegistry>(provider => new ScreenSaverRegistry(
			provider.GetRequiredService<IPublisher>(),
			provider.GetRequiredService<IEnumerable<IScreenSaverProvider>>(),
			provider.GetRequiredService<IIntegrationRegistry>()));
		services.AddSingleton<ScreenSaverProviderHost>();
		services.AddSingleton<ScreenSaverFallbackRecovery>();
		services.AddSingleton<IScreenSaverUiSessionOpener, ScreenSaverUiSessionOpener>();
		services.AddSingleton<VideoStreamProviderRegistry>();
		services.AddSingleton<IVideoStreamRelay, VideoStreamRelay>();
		services.AddSingleton(new VideoStreamRelayOptions());
		// The provider URL may carry per-session secrets, so no handler logs it; the body is a stream, so
		// the client timeout is off and the relay bounds header and idle time itself.
		services.AddHttpClient(VideoStreamRelay.HttpClientName)
			.ConfigureHttpClient(client => client.Timeout = Timeout.InfiniteTimeSpan)
			.AddHttpMessageHandler(provider
				=> new UserAgentHandler(provider.GetRequiredService<IHttpUserAgentSource>()))
			.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
			{
				UseProxy = false,
				AllowAutoRedirect = false,
				ConnectTimeout = TimeSpan.FromSeconds(10)
			})
			.RemoveAllLoggers();
		services.AddSingleton<VideoStreamSessionBroker>();
		services.AddSingleton<IVideoStreamSessionBroker>(provider
			=> provider.GetRequiredService<VideoStreamSessionBroker>());
		services.AddSingleton<VideoStreamPluginSessions>();
		services.AddHostedService(provider => provider.GetRequiredService<VideoStreamPluginSessions>());
		services.AddSingleton<VideoStreamProviderHost>();
		services.AddHostedService<VideoStreamShutdownService>();
		services.AddSingleton<WidgetTypeProviderHost>();
		services.AddSingleton<DeviceLayoutConstraintTracker>();
		services.AddSingleton<DeviceLayoutConstraintRefresher>();
		services.AddSingleton<ProviderDeviceGates>();
		services.AddSingleton<ProviderDeviceStarterProfiles>();
		services.AddSingleton<IPluginDeviceRegistry, PluginDeviceRegistry>();
		services.AddSingleton<DeviceProviderHost>();
		services.AddSingleton<IBatteryRegistry, BatteryRegistry>();
		services.AddScoped<IIntegrationCapabilityCounter, IntegrationCapabilityCounter>();
		services.AddSingleton<BatteryProviderHost>();
		services.AddScoped<DeviceSurfaceBuilder>();
		services.AddSingleton<DeviceInteractionRouter>();
		services.AddSingleton<DeviceSurfaceProviderRegistry>();
		services.AddSingleton<RemoteDeviceSessionRegistry>();
		services.AddSingleton<RemoteDeviceProviderRegistry>();
		services.AddSingleton<RemoteVariableSubscriptions>();
		services.AddSingleton<IDeviceSurfaceProviderResolver, DeviceSurfaceProviderResolver>();
		services.AddSingleton<IDeviceKeyImageRenderer, SkiaDeviceKeyImageRenderer>();
		services.AddSingleton<DeviceSurfaceService>();
		services.AddSingleton<DeviceSessionLane>();
		services.AddSingleton<IDeviceSurfaceService>(sp => sp.GetRequiredService<DeviceSurfaceService>());
		services.AddSingleton<IDeviceSurfaceRenderSink>(sp => sp.GetRequiredService<DeviceSurfaceService>());
		services.AddSingleton<Func<IDeviceSurfaceService>>(sp => sp.GetRequiredService<IDeviceSurfaceService>);
		services.AddSingleton<EventPreviewSamples>();
		services.AddScoped<IEventSubscriptionMatcher, EventSubscriptionMatcher>();
		services.AddScoped<IEventTriggerRunner, EventTriggerRunner>();
		services.AddScoped<IEventCascadeNotifier, EventCascadeNotifier>();
		services.AddScoped<IEventTriggerContextResolver, EventTriggerContextResolver>();

		services.AddSingleton<VariableRegistry>();
		services.AddSingleton<IVariableEventAudience, VariableEventAudience>();
		services.AddSingleton<IColorReferenceResolver, ColorReferenceResolver>();
		services.AddSingleton<ColorChangeSignal>();
		services.AddSingleton<PluginColorWatches>();
		services.AddSingleton<IVariableFileSystem, VariableFileSystem>();
		services.AddSingleton<FileVariableSynchronizer>();
		services.AddSingleton<TemplateVariableSynchronizer>();
		services.AddSingleton<IUserVariableStore, JsonUserVariableStore>();
		services.AddSingleton<IVariableBindingStore, JsonVariableBindingStore>();
		services.AddSingleton<ISharedVariableStore, JsonSharedVariableStore>();
		services.AddSingleton<SharedVariables>();
		services.AddSingleton<VariableOwnerNames>();
		services.AddSingleton<VariableBindingLookup>();
		services.AddSingleton<VariableNameFactory>();
		services.AddSingleton<VariableCatalogProviders>();
		services.AddSingleton<VariableUpdateChannel>();
		services.AddSingleton<VariableCatalogInvalidationSignal>();
		services.AddSingleton<IVariableSubscriptionCoordinator, VariableSubscriptionCoordinator>();
		services.AddScoped<IVariableBindingService, VariableBindingService>();

		services.AddScoped<IFolderService, FolderService>();
		services.AddScoped<IProfileService, ProfileService>();
		services.AddScoped<IScriptService, ScriptService>();
		services.AddScoped<IAutomationService, AutomationService>();
		services.AddSingleton<WidgetLayoutGate>();
		services.AddScoped<IWidgetService, WidgetService>();
		services.AddScoped<IWidgetAppearanceService, WidgetAppearanceService>();
		services.AddScoped<IWidgetStyleService, WidgetStyleService>();
		services.AddScoped<IWidgetBatchEditService, WidgetBatchEditService>();
		services.AddScoped<IFlowExecutor, FlowExecutor>();
		services.AddSingleton<IActionExecutionCoordinator, ActionExecutionCoordinator>();
		services.AddScoped<IScriptRunner, ScriptRunner>();
		services.AddScoped<IVariableService, VariableService>();
		services.AddScoped<IActionButtonStateService, ActionButtonStateService>();
		services.AddScoped<IVariableTemplateRenderer, VariableTemplateRenderer>();
		services.AddScoped<IActionConditionEvaluator, ActionConditionEvaluator>();

		services.AddSingleton(TimeProvider.System);
		services.AddSingleton<LoginThrottle>();
		services.AddSingleton<AccessTokenCutoff>();
		services.AddSingleton<RefreshServingEpoch>();
		services.AddSingleton<DeviceSessionGuard>();
		services.AddSingleton<ILastServedRotation, LastServedRotation>();
		services.AddSingleton<FailedLoginNotificationTracker>();
		services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
		services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
		services.AddScoped<IUserRepository, UserRepository>();
		services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
		services.AddScoped<IDeviceRepository, DeviceRepository>();
		services.AddScoped<IDeviceIconRepository, DeviceIconRepository>();
		services.AddScoped<IDeviceService, DeviceService>();
		// Singleton beside the scoped auth service: a one-time device credential is minted in one
		// request and spent in the next, so it cannot live on a per-request object (issue #727).
		services.AddSingleton<IDeviceEnrollmentStore, DeviceEnrollmentStore>();
		services.AddSingleton<PairingCodeStore>();
		services.AddScoped<IAuthService, AuthService>();

		// Plugin registration and developer tokens (issue #411). The registry, the launch-token store
		// and the session-token issuer are singletons - they hold live, in-process state that must
		// survive across requests; everything backed by the database is scoped, like the rest of the
		// app's repositories/services.
		services.AddSingleton<IPluginLaunchTokenService, PluginLaunchTokenService>();
		services.AddSingleton<IPluginTakeoverRegistry, PluginTakeoverRegistry>();
		services.AddSingleton<IPluginSessionRegistry, PluginSessionRegistry>();
		services.AddSingleton<IPluginSessionTokenIssuer, JwtPluginSessionTokenIssuer>();
		// A singleton for the same reason as the registry above: a compatibility verdict, and the record
		// of which of its findings have already been logged, are live in-process state derived from the
		// handshake rather than anything persisted.
		services.AddSingleton<IPluginCompatibilityService, PluginCompatibilityService>();
		// Drops that verdict, and the rest of a plugin's in-memory state, whenever a plugin id is
		// retired - a singleton because every piece of state it forgets is one.
		services.AddSingleton<IPluginIdentityForgetter, PluginIdentityForgetter>();
		// The invoke/await half of the capability protocol (issue #413) - a singleton for the same
		// reason as the registry it wraps: pending invocations are live, in-process state.
		services.AddSingleton<IPluginCapabilityInvoker, PluginCapabilityInvoker>();
		// The core scope is registered eagerly in the factory itself, not by a hosted service, so it is
		// already present for the very first client request or plugin registration the host serves.
		services.AddSingleton<ILocalizationCatalogRegistry>(_ =>
		{
			var registry = new LocalizationCatalogRegistry();
			registry.Register(MacroDeckStrings.LocalizationCatalog);
			registry.Register(AppStrings.LocalizationCatalog);
			return registry;
		});
		services.AddSingleton<ILocalizationResolver, LocalizationResolver>();
		services.AddSingleton<IRemotePluginSnapshotStore, RemotePluginSnapshotStore>();
		services.AddSingleton<IPluginLocalizationCatalogStore, PluginLocalizationCatalogStore>();
		services.AddSingleton<IRemotePluginConnectionState, PluginSessionConnectionState>();
		services.AddSingleton<RemotePluginSnapshotRefresher>();
		services.AddSingleton<IRemotePluginIntegrationRegistrar, RemotePluginIntegrationRegistrar>();
		services.AddSingleton<IPluginAssetCache, PluginAssetDiskCache>();
		services.AddSingleton<IPluginAssetReceiver, PluginAssetReceiver>();
		services.AddSingleton<IPluginHostAssetSender, PluginHostAssetSender>();
		services.AddSingleton<HostCallbackThrottle>();
		services.AddSingleton<ISvgUiResourceRasterizer, SvgUiResourceRasterizer>();
		services.AddSingleton<IUiResourceImageFallback, UiResourceImageFallback>();
		services.AddSingleton<IPluginUiResources, PluginUiResources>();
		services.AddSingleton<UiResourceCallbackThrottle>();
		services.AddSingleton<MusicPlayerArtworkCallbackThrottle>();
		services.AddSingleton<VariableHistoryReadThrottle>();
		services.AddSingleton<KeyImageFetchThrottle>();
		services.AddSingleton<IPluginCallbackRouter, PluginCallbackRouter>();
		services.AddSingleton<IPluginAdbAccessPolicy, PluginAdbAccessPolicy>();
		services.AddSingleton<IPluginAdbConsentNotifier, PluginAdbConsentNotifier>();
		services.AddSingleton<PluginAdbCallbacks>();
		services.AddSingleton<PluginAdbInvokeRunner>();
		services.AddSingleton<IPluginCompanionDeviceAccessPolicy, PluginCompanionDeviceAccessPolicy>();
		services.AddSingleton<IPluginCompanionDeviceConsentNotifier, PluginCompanionDeviceConsentNotifier>();
		services.AddSingleton<PluginCompanionDeviceCallbacks>();
		services.AddSingleton<PluginCompanionDeviceInvokeRunner>();
		services.AddSingleton<MessageBroker>();
		services.AddSingleton<IMessageBroker>(provider => provider.GetRequiredService<MessageBroker>());
		services.AddSingleton<PluginMessagingRegistrations>();
		services.AddSingleton<PluginMessagingInvokeRunner>();
		services.AddSingleton<IShellNotificationBridge>(_ => new ShellNotificationBridge(TimeProvider.System));
		// Lazy: LinuxNotificationService's constructor blocks for up to two seconds probing for notify-send,
		// which must not sit in application startup.
		services.AddSingleton<IPlatformNotificationService>(provider => new ShellFirstNotificationService(
			provider.GetRequiredService<IShellNotificationBridge>(),
			NotificationServiceFactory.Create(Serilog.Log.ForContext<ShellFirstNotificationService>())));
		services.AddSingleton<MacroDeck.Sdk.Notifications.IDesktopNotifier>(provider => new PlatformDesktopNotifier(
			new Lazy<IPlatformNotificationService>(provider.GetRequiredService<IPlatformNotificationService>)));
		services.AddSingleton<IPluginDesktopNotificationAccessPolicy, PluginDesktopNotificationAccessPolicy>();
		services.AddSingleton<PluginDesktopNotificationCallbacks>();
		services.AddSingleton<PluginDesktopNotificationInvokeRunner>();
		services.AddSingleton<CompanionCommandGrants>();
		services.AddSingleton<HostBrowserGrants>();
		services.AddSingleton<HostBrowserService>();
		services.AddSingleton<IPluginBrowserAccessPolicy, PluginBrowserAccessPolicy>();
		services.AddSingleton<PluginBrowserCallbacks>();
		services.AddSingleton<PluginBrowserInvokeRunner>();
		services.AddSingleton<INotificationHandler<PluginPairingRequestedNotification>,
			PluginPairingSystemNotificationHandler>();
		services.AddSingleton<INotificationHandler<DeviceRemovedNotification>, CompanionDeviceRemovedHandler>();
		services.AddSingleton<INotificationHandler<IntegrationStateChangedNotification>,
			CompanionDeviceEntriesOwnerHandler>();

		services.AddSingleton<HostStatePusher>();
		foreach (var handlerInterface in typeof(HostStatePusher).GetInterfaces()
			.Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(INotificationHandler<>)))
		{
			services.AddSingleton(handlerInterface, sp => sp.GetRequiredService<HostStatePusher>());
		}

		services.AddScoped<IPluginRegistrationRepository, PluginRegistrationRepository>();
		services.AddScoped<IPluginAccessTokenRepository, PluginAccessTokenRepository>();
		services.AddScoped<IPluginTokenService, PluginTokenService>();
		services.AddScoped<IMcpAccessTokenRepository, McpAccessTokenRepository>();
		services.AddSingleton<IMcpExtensionTokenStore, ShellMcpExtensionTokenStore>();
		services.AddScoped<IMcpTokenService, McpTokenService>();
		services.AddMacroDeckMcp();
		services.AddScoped<IPluginRegistrationService, PluginRegistrationService>();
		services.AddScoped<IPluginSessionService, PluginSessionService>();
		services.AddScoped<IPluginIdentityReconciler, PluginIdentityReconciler>();
		services.AddSingleton(PluginPairingOptions.Default);
		// A singleton for the same reason as the session registry above: live pairing requests are
		// in-process, deliberately never-persisted state. IPluginPairingService is scoped instead - it
		// depends on the scoped IPluginRegistrationService, which talks to the database.
		services.AddSingleton<IPluginPairingRequestStore, PluginPairingRequestStore>();
		services.AddScoped<IPluginPairingService, PluginPairingService>();
		services.AddKeyedSingleton<LoginThrottle>("plugin",
			(sp, _) => new LoginThrottle(sp.GetRequiredService<TimeProvider>()));
		services.AddSingleton<PluginConnectionLifetime>();
		services.AddSingleton<PluginWebSocketEndpoint>();
		// log.publish ingestion (issue #414 stage 2): the rate limiter is a singleton keyed by plugin id
		// on purpose - see its remarks on why a per-connection bucket would reopen a reconnect bypass.
		services.AddSingleton<IPluginLogRateLimiter, PluginLogRateLimiter>();
		services.AddSingleton<IPluginLogIngestor, PluginLogIngestor>();

		// Managed plugin supervisor (issue #412): discovery, manifest validation and the process
		// lifecycle are all singletons for the same reason as above - they hold live, in-process state.
		// The manifest and artifact readers come from MacroDeck.Plugin.Packaging (#416), which also
		// backs the standalone plugin-packing tooling; registering both together here keeps the two
		// readers - manifest now, artifact a few lines down - from drifting into separate lifetimes.
		services.AddMacroDeckPluginPackaging();
		services.AddSingleton(PluginSupervisorOptions.Default);
		services.AddSingleton<IPluginInstallationCatalog, PluginInstallationCatalog>();
		services.AddSingleton<PluginRuntimeStateStore>();
		services.AddSingleton<IPluginRuntimeStateStore>(provider =>
		{
			var persistent = provider.GetRequiredService<PluginRuntimeStateStore>();
			return provider.GetRequiredService<HostSession>().PluginsDisabledAtStartup
				? new SessionPluginRuntimeStateStore(persistent)
				: persistent;
		});
		services.AddSingleton<IPluginProcessJournal, PluginProcessJournal>();
		services.AddSingleton<IProcessTable, ProcessTable>();
		services.AddSingleton<IPluginOrphanReaper, PluginOrphanReaper>();
		services.AddSingleton<IPluginProcessJobFactory, PluginProcessJobFactory>();
		services.AddSingleton<IPluginProcessLauncher, PluginProcessLauncher>();
		services.AddSingleton<IPluginHealthProbe, PluginHealthProbe>();
		services.AddHttpClient(PluginHealthProbeHttpClient.Name,
				client =>
				{
				})
			.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
			{
				UseProxy = false,
				AllowAutoRedirect = false
			});
		services.AddSingleton<IDotnetMuxerLocator, DotnetMuxerLocator>();
		services.AddSingleton<IThirdPartyNotices, ThirdPartyNoticesFile>();
		services.TryAddSingleton(_ => UserSessionEndFactory.Create());
		services.AddSingleton<PluginSetupHolds>();
		services.AddSingleton<IPluginRunPolicy, PluginRunPolicy>();
		services.AddSingleton<IPluginSetupGate, PluginSetupGate>();
		services.AddSingleton<IPluginSupervisor, PluginSupervisor>();
		services.AddHostedService<PluginSupervisorBackgroundService>();

		// Each cap sits inside the next: plugin budget, this timeout, the bootstrapper's graceful stop.
		services.Configure<HostOptions>(options =>
		{
			options.ShutdownTimeout = PluginShutdownBudgets.HostShutdownTimeout;
			options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore;
		});

		// Plugin installation lifecycle (issue #415): the artifact format, safe staging, atomic
		// activation and rollback. Singletons because the installer serialises concurrent installs of the
		// same plugin id in memory and the cache holds its own index.
		services.AddSingleton(PluginInstallerOptions.Default);
		services.AddSingleton<IPluginArtifactAcquirer, PluginArtifactAcquirer>();
		services.AddSingleton<IPluginArtifactCache, PluginArtifactCache>();
		services.AddSingleton<IPluginDependencyResolver, PluginDependencyResolver>();
		services.AddSingleton<IPluginInstaller, PluginInstaller>();

		// Host-side plugin signature enforcement (issue #610). The evaluator and the revocation source are
		// singletons - neither holds request-scoped state - but the trust record repository and baseline
		// marker sit on the scoped DbContext, so callers that live longer than a request (the installer,
		// the supervisor) reach them through IServiceScopeFactory instead of the constructor.
		services.AddSingleton(PluginTrustOptions.Default);
		services.AddSingleton<IPluginRevocationSource, StoreRegistryRevocationSource>();
		services.AddSingleton<IInstalledPluginSigners, InstalledPluginSigners>();
		services.AddSingleton<IPluginTrustEvaluator, PluginTrustEvaluator>();
		services.AddScoped<IPluginTrustRecordRepository, PluginTrustRecordRepository>();
		services.AddScoped<IPluginTrustBaseline, PluginTrustBaseline>();
		services.AddHostedService<PluginTrustBaselineBackgroundService>();
		services.AddHttpClient(PluginArtifactAcquirer.HttpClientName,
				client =>
				{
				})
			.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
			{
				UseProxy = false,
				AllowAutoRedirect = false
			});

		// Extension store (issue #517): the registry fetch/verify pipeline, install pipeline, media
		// cache and update detector already exist under Application/Store and Infrastructure/Store -
		// this wires them into DI. Singletons throughout: the catalog and operation tracker hold their
		// own in-memory snapshots, and StoreInstallExecutor reaches the scoped
		// IIconPackRestoreService/IProfilePortabilityService through IServiceScopeFactory rather than
		// taking either directly.
		services.AddSingleton(StoreRegistryOptions.Default);
		// The client names must match the internal StoreHttp.RegistryClientName/ArtifactClientName
		// constants in MacroDeckHost.Infrastructure - that type is internal to its own assembly, so the
		// literal is duplicated here rather than referenced.
		services.AddHttpClient("store-registry",
				client =>
				{
				})
			.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
			{
				UseProxy = false,
				AllowAutoRedirect = false
			});
		services.AddHttpClient("store-artifact",
				client =>
				{
				})
			.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
			{
				UseProxy = false,
				AllowAutoRedirect = false
			});
		services.AddSingleton<IStoreCatalog, StoreCatalog>();
		services.AddSingleton<IStoreCatalogQueryService, StoreCatalogQueryService>();
		services.AddSingleton<StoreRegistryReader>();
		services.AddSingleton<IStoreRegistryStateStore, JsonStoreRegistryStateStore>();
		services.AddSingleton<IStoreInstallationStore, JsonStoreInstallationStore>();
		services.AddSingleton<Application.Store.Testing.IStoreTestInstallationStore, JsonStoreTestInstallationStore>();
		services.AddSingleton<IStoreOperationStore, JsonStoreOperationStore>();
		services.AddSingleton<IStoreOperationTracker, StoreOperationTracker>();
		services.AddSingleton<StoreOperationChannel>();
		services.AddSingleton<StoreOperationCancellation>();
		services.AddSingleton<StoreInstallConsent>();
		services.AddSingleton<StoreInstallBackupBatches>();
		services.AddSingleton<IStoreArtifactDownloader, StoreArtifactDownloader>();
		services.AddSingleton<IStoreUpdateState, StoreUpdateState>();
		services.AddSingleton<IStoreWithdrawalState, StoreWithdrawalState>();
		services.AddSingleton<IStoreUpdateDetector, StoreUpdateDetector>();
		services.AddSingleton<IStoreUpdateBatchInstaller, StoreUpdateBatchInstaller>();
		services.AddSingleton<StoreAutoUpdater>();
		services.AddSingleton<StoreUpdateNotifier>();
		services.AddSingleton<StoreWithdrawalNotifier>();
		services.AddSingleton<IStoreRegistryRefreshTracker, StoreRegistryRefreshTracker>();
		services.AddSingleton<IStoreRegistryRefresher, StoreRegistryRefresher>();
		services.AddSingleton<IStoreInstallCoordinator, StoreInstallCoordinator>();
		services.AddSingleton<IStoreInstallExecutor, StoreInstallExecutor>();
		services.AddSingleton<IStoreInstallationReconciler, StoreInstallationReconciler>();
		services.AddScoped<IStoreUninstallService, StoreUninstallService>();
		services.AddHostedService<StoreRegistryRefreshBackgroundService>();
		services.AddHostedService<StoreOperationBackgroundService>();
		services.AddHostedService<StoreOperationBroadcastBackgroundService>();
		services.AddHostedService<StoreUpdatesBroadcastBackgroundService>();
		services.AddHostedService<StoreWithdrawalNotificationBackgroundService>();
		services.AddHostedService<StoreRegistryRefreshBroadcastBackgroundService>();

		var platformEnvironment = PlatformEnvironment.FromProcess(BuildConfig.Channel);
		if (platformEnvironment.Problem is { } problem)
		{
			Serilog.Log.ForContext<Startup>()
				.Warning(
					"The Macro Deck Platform settings are incomplete or invalid, using production for everything ({Problem})",
					problem);
		}

		services.AddSingleton(platformEnvironment);
		services.AddSingleton(sp => sp.GetRequiredService<PlatformEnvironment>().Platform);
		services.AddSingleton(sp => sp.GetRequiredService<PlatformEnvironment>().Account);
		services.AddTransient<PlatformAccessTokenHandler>();

		services.AddHttpClient(AccountIdentityClient.HttpClientName,
				client =>
				{
				})
			.ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(15));
		services.AddHttpClient(AccountAvatarCache.HttpClientName)
			.ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(15))
			.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
		services.AddSingleton<IAccountIdentityClient, AccountIdentityClient>();
		services.AddSingleton<IAccountCredentialStore, SecretServiceAccountCredentialStore>();
		services.AddSingleton<IAccountSuspensionFloor, AccountSuspensionFloor>();
		services.AddSingleton<AccountTokenPersister>();
		services.AddSingleton<AccountSigningKeys>();
		services.AddSingleton<AccountIdTokenVerifier>();
		services.AddSingleton(sp => new AccountSignInFlow(sp.GetRequiredService<IAccountIdentityClient>(),
			sp.GetRequiredService<AccountIdTokenVerifier>(),
			sp.GetRequiredService<TimeProvider>(),
			sp.GetRequiredService<Serilog.ILogger>()));
		services.AddSingleton<IAccountSignInFlow>(sp => sp.GetRequiredService<AccountSignInFlow>());
		services.AddSingleton(sp => new AccountSessionService(sp.GetRequiredService<IAccountIdentityClient>(),
			sp.GetRequiredService<AccountIdTokenVerifier>(),
			sp.GetRequiredService<IAccountCredentialStore>(),
			sp.GetRequiredService<AccountTokenPersister>(),
			sp.GetRequiredService<AccountSignInFlow>(),
			sp.GetRequiredService<IAccountSuspensionFloor>(),
			sp.GetRequiredService<TimeProvider>(),
			sp.GetRequiredService<Serilog.ILogger>()));
		services.AddSingleton<IAccountSessionService>(sp => sp.GetRequiredService<AccountSessionService>());
		services.AddSingleton<IAccountAvatarCache, AccountAvatarCache>();
		services.AddHostedService<AccountSessionBackgroundService>();
		services.AddHostedService<Accounts.AccountSessionNotifier>();

		AddPlatformHttpClient(services, StorePlatformClient.HttpClientName);
		services.AddHttpClient(StoreReviewAvatarProxy.HttpClientName)
			.ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(15))
			.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
		services.AddSingleton<IStorePlatformClient, StorePlatformClient>();
		services.AddSingleton<IStoreReviewAvatarProxy, StoreReviewAvatarProxy>();
		services.AddSingleton<IStoreOfficialPackages, StoreOfficialPackages>();
		services.AddSingleton<IStoreLinkResolver, StoreLinkResolver>();
		services.AddSingleton<IStoreReviewService, StoreReviewService>();
		services.AddHttpClient(GitHubRepositoryIssueClient.HttpClientName)
			.ConfigureHttpClient(client => GitHubRepositoryIssueClient.Configure(client))
			.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
		services.AddSingleton<IStoreRepositoryIssueClient, GitHubRepositoryIssueClient>();
		services.AddSingleton<IStoreRepositoryIssueService, StoreRepositoryIssueService>();
		services.AddSingleton<IStoreRatingPromptService, StoreRatingPromptService>();
		services.AddSingleton<IGitHubStarPromptService, GitHubStarPromptService>();
		services.AddSingleton<StoreCatalogPopularity>();
		services.AddSingleton<StoreSimilarPackages>();
		services
			.AddSingleton<Application.Store.Testing.IStoreTestService, Application.Store.Testing.StoreTestService>();
		services.AddHostedService<StoreEntitlementSyncBackgroundService>();

		services.AddScoped<ISecretRepository, SecretRepository>();
		services.AddScoped<ISecretService, SecretService>();
		services.AddScoped<SecretWriteAuthority>();
		services.AddSingleton<ISecretLineage, SecretLineageIndex>();
		services.AddSingleton<ISecretApprovalFiles, JsonSecretApprovalFiles>();
		services.AddSingleton(provider => new SecretApprovalLedger((integrationId, actionId)
				=> provider.GetService<IIntegrationRegistry>()?.FindAction(integrationId, actionId),
			provider.GetRequiredService<ISecretLineage>(),
			provider.GetRequiredService<ISecretApprovalFiles>(),
			provider.GetRequiredService<Serilog.ILogger>()));
		services.AddSingleton<ISecretApprovals>(provider => provider.GetRequiredService<SecretApprovalLedger>());
		services.AddScoped<SecretApprovalCatalog>();
		services.AddScoped<IWidgetSecretCloner, WidgetSecretCloner>();
		services.AddScoped<IWidgetVariableCloner, WidgetVariableCloner>();
		services.AddScoped<IWidgetSecretScrubber, WidgetSecretScrubber>();
		services.AddScoped<IIntegrationConfigEntryRepository, IntegrationConfigEntryRepository>();
		services.AddSingleton<IBuildEnvironment, BuildEnvironment>();
		services.AddScoped<IAppPreferenceRepository, AppPreferenceRepository>();
		services.AddScoped<IAppPreferenceService, AppPreferenceService>();
		services.AddSingleton<HttpUserAgentState>();
		services.AddSingleton<IHttpUserAgentSource>(provider => provider.GetRequiredService<HttpUserAgentState>());
		services.AddScoped<IHttpSettingsService, HttpSettingsService>();
		services.AddSingleton<IHostHttp>(provider => new HostHttp(provider.GetRequiredService<IHttpUserAgentSource>()));
		services.AddSingleton<ISystemHourCycleReader>(
			new SystemTimePatternHourCycleReader(SystemHourCycleReaderFactory.CreatePatternReader()));
		services.AddScoped<TimeFormatResolver>();
		services.AddSingleton<HostLocaleApi>();
		services.AddSingleton<ILocaleApi>(provider => provider.GetRequiredService<HostLocaleApi>());
		services.AddSingleton<HostThemeApi>();
		services.AddSingleton<IThemeApi>(provider => provider.GetRequiredService<HostThemeApi>());
		services.AddSingleton(_ => new ActiveKeyboardLayoutSource(KeyboardLayoutWatcherFactory.Create()));
		services.AddSingleton<IActiveKeyboardLayoutSource>(provider
			=> provider.GetRequiredService<ActiveKeyboardLayoutSource>());
		services.AddSingleton<IKeyboardLayoutApi>(provider
			=> new HostKeyboardLayoutApi(provider.GetRequiredService<IActiveKeyboardLayoutSource>()));
		services.AddSingleton<IntegrationStorageProvider>();
		services.AddSingleton(AutostartRegistrarFactory.Create());
		services.AddSingleton<IAutostartService, AutostartService>();
		services.AddSingleton<IApplicationRestartService, ApplicationRestartService>();
		services.AddSingleton<IFolderRevealService, FolderRevealService>();
		services.AddSingleton<IExternalUrlOpener, ExternalUrlOpener>();
		services.TryAddSingleton<IHostListenerState>(_ => new HostListenerState(ResolvedPublicEndpoints.Value, false));
		services.AddAdbManager();
		services.AddNativeUsb();
		// Device provisioners run on top of the adb manager registered above (issue #727).
		services.AddWebClientTargets();
		services.AddScoped<IIntegrationConfigStore, IntegrationConfigStore>();
		services.AddSingleton<IOAuthCallbackCoordinator, OAuthCallbackCoordinator>();
		services.AddSingleton<IConfigFlowManager, ConfigFlowManager>();
		services.AddSingleton<IIntegrationVariableApiFactory, IntegrationVariableApiFactory>();
		services.AddSingleton<Func<IIntegrationConfigMutationCoordinator>>(sp =>
			sp.GetRequiredService<IIntegrationConfigMutationCoordinator>);
		services.AddSingleton<CompanionCommandRequests>();
		services.AddSingleton<CompanionDeviceRegistry>();
		services.AddSingleton<ICompanionDeviceApi>(sp => sp.GetRequiredService<CompanionDeviceRegistry>());
		services.AddSingleton(provider => new CompanionLicenseTokens(CompanionLicenseTokens.ProductionKeys,
			provider.GetRequiredService<Serilog.ILogger>(),
			provider.GetRequiredService<TimeProvider>()));
		AddPlatformHttpClient(services, PlatformLicenseClient.HttpClientName);
		services.AddSingleton<IPlatformLicenseClient, PlatformLicenseClient>();
		AddPlatformHttpClient(services, PlatformLicenseAccountClient.HttpClientName);
		services.AddSingleton<IPlatformLicenseAccountClient, PlatformLicenseAccountClient>();
		AddPlatformHttpClient(services, PlatformAnnouncementClient.HttpClientName);
		services.AddSingleton<IPlatformAnnouncementClient, PlatformAnnouncementClient>();
		services.AddSingleton<IAnnouncementService, AnnouncementService>();
		services.AddHostedService<AnnouncementRefreshBackgroundService>();
		services.AddHostedService<AnnouncementBroadcastBackgroundService>();
		services.AddSingleton<CompanionLicenseService>();
		services.AddSingleton<ICompanionLicenseService>(sp => sp.GetRequiredService<CompanionLicenseService>());
		services.AddHostedService<CompanionLicenseBackgroundService>();
		services.AddHostedService<CompanionLicenseAccountSyncBackgroundService>();
		services.AddHttpClient(CompanionAppReleaseClient.HttpClientName)
			.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
		services.AddSingleton<ICompanionAppReleaseClient, CompanionAppReleaseClient>();
		services.AddSingleton<CompanionAppService>();
		services.AddHostedService<CompanionAppBackgroundService>();
		services.AddSingleton<IIntegrationConfigMutationCoordinator, IntegrationConfigMutationCoordinator>();
		services.AddSingleton<IntegrationInitializer>();
		services.AddSingleton<IIntegrationLifecycle, IntegrationLifecycle>();
		services.AddSingleton<IProfileStore, JsonProfileStore>();
		services.AddSingleton<ProfileCache>();
		services.AddSingleton<IProfileCache>(sp => sp.GetRequiredService<ProfileCache>());
		services.AddSingleton<IFolderCache, FolderCache>();
		services.AddSingleton<IScriptStore, JsonScriptStore>();
		services.AddSingleton<ScriptCache>();
		services.AddSingleton<IScriptCache>(sp => sp.GetRequiredService<ScriptCache>());
		services.AddSingleton<IScriptApi, ScriptApi>();
		services.AddSingleton<IWidgetDataWriteLock, WidgetDataWriteLock>();
		services.AddSingleton<WidgetListChanges>();
		services.AddSingleton<IWidgetApi, WidgetApi>();
		services.AddSingleton<IWidgetDataSchemaProvider, WidgetDataSchemaProvider>();
		services.AddSingleton<IWidgetTypeRegistry, WidgetTypeRegistry>();
		services.AddSingleton<IWidgetTypeFavoritesService, WidgetTypeFavoritesService>();
		services.AddSingleton<IColorPaletteService, ColorPaletteService>();
		services.AddSingleton<IUserVariableApi, UserVariableWriter>();
		services.AddSingleton<IAutomationStore, JsonAutomationStore>();
		services.AddSingleton<AutomationCache>();
		services.AddSingleton<IAutomationCache>(sp => sp.GetRequiredService<AutomationCache>());
		services.AddSingleton<IProfileRegistry, ProfileRegistry>();
		services.AddSingleton<VirtualProfileAnnouncer>();
		services.AddSingleton(provider => new VirtualWidgetPress(provider.GetRequiredService<IProfileRegistry>,
			provider.GetRequiredService<IUiTransport>(),
			provider.GetRequiredService<Serilog.ILogger>()));
		services.AddSingleton<IIntegrationStateStore, JsonIntegrationStateStore>();
		services.AddSingleton<IIntegrationRegistry, IntegrationRegistry>();
		services.AddSingleton<BuiltInIntegrationRegistration>();
		services.AddSingleton<IIntegrationIssueService, IntegrationIssueService>();
		services.AddSingleton<IIntegrationIssueBroadcastTrigger, IntegrationIssueBroadcastTrigger>();
		services.AddSingleton<IIntegrationHostIssueStore, IntegrationHostIssueStore>();
		services.AddSingleton<IVariablePollingInvalidationSignal, VariablePollingInvalidationSignal>();
		services.AddSingleton<IVariableRefreshSignal, VariableRefreshSignal>();
		services.AddSingleton<DeckClientTracker>();
		services.AddSingleton<IDeckNavigator, DeckNavigator>();
		services.AddSingleton<IDeviceDeckNavigator>(sp => (DeckNavigator)sp.GetRequiredService<IDeckNavigator>());
		services.AddSingleton<IApplicationFocusCoordinator, ApplicationFocusCoordinator>();
		services.AddSingleton<IApplicationFocusWatcher, FocusedApplicationWatcher>();
		services.AddSingleton<HostLockState>();
		services.AddSingleton<IHostLockState>(sp => sp.GetRequiredService<HostLockState>());
		services.AddSingleton<IRunningApplicationCatalog, RunningApplicationCatalog>();
		services.AddSingleton<IRecentApplicationsTracker, RecentApplicationsTracker>();
		services.AddSingleton<IMusicPlayerRegistry, MusicPlayerRegistry>();
		services.AddSingleton<IMusicPlayerStateCache, MusicPlayerStateCache>();
		services.AddSingleton<IMusicPlayerPollNudge, MusicPlayerPollNudge>();
		services.AddSingleton<IMusicPlayerInstancesSnapshot, MusicPlayerInstancesSnapshot>();
		services.AddSingleton<IMusicPlayerClientSync, MusicPlayerClientSync>();
		services.AddSingleton<IMusicPlayerStateNotifier, MusicPlayerStateNotifier>();
		services.AddSingleton<IMusicPlayerVariants, MusicPlayerVariants>();
		services.AddSingleton<IWeatherRegistry, WeatherRegistry>();
		services.AddSingleton<IWeatherBroadcastTrigger, WeatherBroadcastTrigger>();
		services.AddSingleton<ICalendarRegistry, CalendarRegistry>();
		services.AddSingleton<ICalendarEventCache, CalendarEventCache>();
		services.AddSingleton<ICalendarSyncSignal, CalendarSyncSignal>();
		services.AddSingleton<CalendarTriggerScheduler>();
		services.AddSingleton<CalendarWidgetTriggerScheduler>();
		services.AddSingleton<CalendarWidgetVariableWriter>();
		services.AddSingleton<CalendarWidgetChanges>();
		services.AddSingleton<CalendarWidgetLifecycle>();
		services.AddSingleton(sp => new CalendarHostServices(sp.GetRequiredService<ICalendarEventCache>(),
			sp.GetRequiredService<IExternalUrlOpener>(),
			sp.GetRequiredService<TimeProvider>(),
			sp.GetRequiredService<IFolderCache>()));
		services.AddSingleton<IAiAgentSyncSignal, AiAgentSyncSignal>();
		services.AddSingleton<IAiAgentRegistry, AiAgentRegistry>();
		services.AddSingleton<IAiAgentRequestLedger, AiAgentRequestLedger>();
		services.AddSingleton<IAiAgentHub, AiAgentHub>();
		services.AddSingleton<IAiAgentCommandPolicy, AiAgentWidgetCommandPolicy>();
		services.AddSingleton<IAiAgentCoordinator, AiAgentCoordinator>();
		services.AddSingleton<IEmailSyncSignal, EmailSyncSignal>();
		services.AddSingleton<IEmailInboxRegistry, EmailInboxRegistry>();
		services.AddSingleton<IEmailInboxKeyStore, JsonEmailInboxKeyStore>();
		services.AddSingleton<IEmailInboxCache, EmailInboxCache>();
		services.AddSingleton(sp => new EmailHostServices(sp.GetRequiredService<IEmailInboxCache>(),
			sp.GetRequiredService<IEmailInboxKeyStore>(),
			sp.GetRequiredService<IIntegrationRegistry>()));
		services.AddSingleton<IArtworkProcessor, ImageSharpArtworkProcessor>();
		services.AddSingleton<IArtworkPaletteExtractor, ImageSharpArtworkPaletteExtractor>();
		services.AddSingleton<IMusicPlayerArtworkService, MusicPlayerArtworkService>();
		services.AddSingleton<IMusicPlayerAlbumColor, MusicPlayerAlbumColor>();
		services.AddSingleton<IActionInteractions, ActionInteractions>();
		services.AddSingleton<IIconPackStore, JsonIconPackStore>();
		services.AddSingleton<IIconImportBatchStore, JsonIconImportBatchStore>();
		services.AddSingleton<IconPackCache>();
		services.AddSingleton<IIconPackCache>(sp => sp.GetRequiredService<IconPackCache>());
		services.AddSingleton<IWidgetIconSource, IconPackWidgetIconSource>();
		services.AddSingleton<IIconStorage, FileSystemIconStorage>();
		services.AddSingleton<IIconProcessor, ImageSharpIconProcessor>();
		services.AddSingleton<IAppIconExtractor, AppIconExtractor>();
		services.AddSingleton<IApplicationPathResolver, ApplicationPathResolver>();
		services.AddSingleton<IIconImageFallbackStore, ImageSharpIconFallbackStore>();
		services.AddSingleton<IIconVariantDeriver, ImageSharpIconVariantDeriver>();
		services.AddSingleton<IconProcessingChannel>();
		services.AddSingleton<IconImportBatchTracker>();
		services.AddSingleton<IconImportBatchFinalizer>();
		services.AddSingleton<IconImportCancellationRegistry>();
		services.AddSingleton<IconImportCoalescer>();
		services.AddScoped<IIconImportService, IconImportService>();
		services.AddScoped<IIconPackService, IconPackService>();
		services.AddScoped<IIconService, IconService>();
		services.AddSingleton<IconAppearanceEditLocks>();
		services.AddScoped<IIconAppearanceService, IconAppearanceService>();
		services.AddScoped<IIconReferenceRewriter, IconReferenceRewriter>();
		services.AddScoped<IIconPackExportService, IconPackExportService>();
		services.AddScoped<IIconPackRestoreService, IconPackRestoreService>();
		services.AddSingleton<IIconPackOwner, StoreIconPackOwner>();
		services.AddSingleton<IIconPackOwner, PluginIconPackOwner>();
		services.AddSingleton<IIconPackOwner, BuiltInIconPackOwner>();
		services.AddSingleton<IIncludedIconAssets, EmbeddedIncludedIconAssets>();
		services.AddSingleton<IIncludedIconPackSync, IncludedIconPackSync>();
		services.AddSingleton<IIconPackOwnerRegistry, IconPackOwnerRegistry>();
		services.AddSingleton<IIconUsageScanner, IconUsageScanner>();
		services.AddSingleton<IVariableReferenceFinder, VariableReferenceFinder>();
		services.AddSingleton<IPluginBundledIconPackDeclarations, PluginBundledIconPackDeclarations>();
		services.AddSingleton<IPluginIconResolver, PluginIconResolver>();
		services.AddSingleton<IPluginIconUiResources, PluginIconUiResources>();
		services.AddSingleton<IPluginIconPackUploads, PluginIconPackUploads>();
		services.AddSingleton<IPluginIconPackSync, PluginIconPackSync>();
		services.AddScoped<IPortableAssetManager, PortableAssetManager>();
		services.AddScoped<IPortableArchiveInspector, PortableArchiveInspector>();
		services.AddScoped<IProfilePortabilityService, ProfilePortabilityService>();
		services.AddScoped<IFolderPortabilityService, FolderPortabilityService>();
		services.AddScoped<IWidgetPortabilityService, WidgetPortabilityService>();
		services.AddSingleton<IMigrationActionRegistry, MigrationActionRegistry>();
		services.AddScoped<IMigrationSource, MacroDeck2MigrationSource>();
		services.AddScoped<IMigrationService, MigrationService>();
		services.AddSingleton(_ =>
		{
			var session = new HostSession();
			if (HostStartupFacts.RestoreApplied)
			{
				session.MarkRestoreApplied();
			}

			session.MarkRestoreFailed(HostStartupFacts.RestoreFailure);
			if (HostStartupFacts.ResetFailed)
			{
				session.MarkResetFailed();
			}

			if (HostStartupFacts.PluginsDisabled)
			{
				session.MarkPluginsDisabledAtStartup();
			}

			return session;
		});
		services.AddSingleton<IBackupOperationGate, BackupOperationGate>();
		services.AddSingleton<IBackupTimingHistory, BackupTimingHistory>();
		services.AddSingleton<IBackupProgressReporter, BackupProgressReporter>();
		services.AddSingleton<IBackupOperationCancellation, BackupOperationCancellation>();
		services.AddSingleton<IBackupSnapshotSource, BackupSnapshotSource>();
		services.AddSingleton<IBackupStorageProvider, LocalBackupStorageProvider>();
		services.AddSingleton<IBackupStorageRegistry, BackupStorageRegistry>();
		services.AddSingleton<BackupHealthRegistry>();
		services.AddSingleton<BackupSnapshotStores>();
		services.AddSingleton<BackupContentSources>();
		services.AddSingleton<IBackupCatalog, BackupCatalog>();
		services.AddSingleton<IBackupRetentionPolicy, KeepLatestBackupRetentionPolicy>();
		services.AddSingleton<IBackupRetentionService, BackupRetentionService>();
		services.AddSingleton<IBackupService, BackupService>();
		services.AddSingleton<IRestoreService, RestoreService>();
		services.AddSingleton<PreUpdateBackupCoordinator>();
		services.AddSingleton<IPreUpdateBackupCoordinator>(sp => sp.GetRequiredService<PreUpdateBackupCoordinator>());
		services.AddSingleton<IRestoreLock>(sp => sp.GetRequiredService<PreUpdateBackupCoordinator>());

		// Scoped because it reads and writes through the scoped DbContext. The singletons above reach it
		// through IServiceScopeFactory rather than holding it.
		services.AddScoped<IBackupRecoveryKeyService, BackupRecoveryKeyService>();

		services.AddSingleton<IHostOptionsSource, ProcessesOptionsSource>();
		services.AddSingleton<IHostOptionsSource>(provider => FocusedApplicationOptionsSource.Create(provider,
			ApplicationIdentityKind.ProcessName));
		services.AddSingleton<IHostOptionsSource>(provider => FocusedApplicationOptionsSource.Create(provider,
			ApplicationIdentityKind.ExecutablePath));
		services.AddSingleton<IHostOptionsSource>(provider => FocusedApplicationOptionsSource.Create(provider,
			ApplicationIdentityKind.BundleId));
		services.AddSingleton<IHostOptionsSource, AudioDevicesOptionsSource>();
		services.AddSingleton<IHostOptionsSource, VariablesOptionsSource>();
		services.AddSingleton<IHostOptionsSource, EventVariablesOptionsSource>();
		services.AddSingleton<IHostOptionsSource, UserVariablesOptionsSource>();
		services.AddSingleton<IHostOptionsSource, TemplateVariablesOptionsSource>();
		services.AddSingleton<IHostOptionsSource, MusicPlayerInstancesOptionsSource>();
		services.AddSingleton<IHostOptionsSource, CalendarAccountsOptionsSource>();
		services.AddSingleton<IHostOptionsSource, CalendarCalendarsOptionsSource>();
		services.AddSingleton<IHostOptionsSource, EmailInboxOptionsSource>();
		services.AddSingleton<IHostOptionsSource, ProfilesOptionsSource>();
		services.AddSingleton<IHostOptionsSource, FoldersOptionsSource>();
		services.AddSingleton<IHostOptionsSource, IntegrationsOptionsSource>();
		services.AddSingleton<IHostOptionsSource, DevicesOptionsSource>();
		services.AddSingleton<IHostOptionsSource, WidgetsOptionsSource>();
		services.AddSingleton<IHostOptionsSource, FontsOptionsSource>();
		services.AddSingleton<IHostOptionsSource, IconAppearancesOptionsSource>();
		services.AddSingleton<IHostOptionsSource, AdbDevicesOptionsSource>();

		services.AddDbContext<DatabaseContext>();

		services.AddPublicTlsCertificateStore();
		services.AddServiceAdvertisement();
		services.AddNetworkDiagnostics();

		// AddDataProtection registers its key manager and hosted service with TryAdd, so they resolve
		// even though Program.cs's provider wins IDataProtectionProvider - and they would point at the
		// real key ring. Locked mode therefore has to redirect this registration too, or Data Protection
		// quietly mints a replacement key over a ring it merely could not read.
		var keyRingBuilder = services.AddDataProtection()
			.PersistKeysToFileSystem(new DirectoryInfo(KeyRingStartupState.ScratchKeysDirectory ?? paths.KeysDirectory))
			.SetApplicationName("MacroDeck");
		KeyRingDataProtection.Configure(keyRingBuilder,
			KeyRingStartupState.KekHolder,
			KeyRingStartupState.Plan.Mode);

		services.AddSingleton<IKeyRingProtectionService>(provider => new KeyRingProtectionService(
			provider.GetRequiredService<IMacroDeckPaths>(),
			KeyRingStartupState.Store,
			KeyRingStartupState.Identity,
			KeyRingStartupState.KekHolder,
			KeyRingStartupState.Plan,
			KeyRingStartupState.Portable,
			provider.GetRequiredService<TimeProvider>(),
			provider.GetRequiredService<Serilog.ILogger>(),
			KeyRingStartupState.LateKeystoreRead));
		services.AddSingleton<IInstallationResetService>(provider => new InstallationResetService(
			provider.GetRequiredService<IMacroDeckPaths>(),
			provider.GetRequiredService<IKeyRingProtectionService>(),
			KeyRingStartupState.Identity,
			provider.GetRequiredService<IServiceScopeFactory>(),
			provider.GetRequiredService<Serilog.ILogger>()));

		if (KeyRingStartupState.IsLocked)
		{
			FreezeBackgroundWork(services);
		}

		// Added after the freeze on purpose: it is what lets a host that only started locked because the
		// keystore prompt went unanswered recover once the prompt is answered.
		services.AddHostedService(provider => new KeyRingLateKeystoreAnswerService(KeyRingStartupState.LateKeystoreRead,
			KeyRingStartupState.LateAnswerMarkerPath,
			KeyRingStartupState.RestartedAfterLateAnswer,
			provider.GetRequiredService<IApplicationRestartService>(),
			provider.GetRequiredService<Serilog.ILogger>()));
	}

	/// <summary>
	/// A locked host serves the unlock gate and nothing else. Every background service but the loopback
	/// port file reads the database, a secret, a plugin or an integration - all of which are unreadable
	/// until the key encryption key is back, and several of which would write something in the attempt.
	/// </summary>
	private static void FreezeBackgroundWork(IServiceCollection services)
	{
		foreach (var descriptor in services
			.Where(descriptor => descriptor.ServiceType == typeof(IHostedService)
				&& descriptor.ImplementationType != typeof(LoopbackPortFileService))
			.ToList())
		{
			services.Remove(descriptor);
		}
	}

	private static void AddPlatformHttpClient(IServiceCollection services, string name)
	{
		services.AddHttpClient(name)
			.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })
			.AddHttpMessageHandler<PlatformAccessTokenHandler>();
	}

	private static void SeedSessions(IServiceProvider services)
	{
		if (KeyRingStartupState.IsLocked)
		{
			return;
		}

		using var scope = services.CreateScope();
		var devices = scope.ServiceProvider.GetRequiredService<IDeviceRepository>()
			.GetSessionRevocations()
			.GetAwaiter()
			.GetResult();
		services.GetRequiredService<DeviceSessionGuard>().Seed(devices);

		var sessionsEndedAt = scope.ServiceProvider.GetRequiredService<IAppPreferenceRepository>()
			.GetByKey(AppPreferenceService.SessionsEndedAtKey)
			.GetAwaiter()
			.GetResult();
		if (DateTime.TryParse(sessionsEndedAt?.Value,
			CultureInfo.InvariantCulture,
			DateTimeStyles.RoundtripKind,
			out var endedAt))
		{
			services.GetRequiredService<AccessTokenCutoff>().Set(endedAt);
		}
	}

	public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
	{
		ArgumentNullException.ThrowIfNull(app);

		// Before the first request, and before this host rotates anything over the record: the grace needs
		// the rotation the previous host was interrupted at, not one this process served.
		var services = app.ApplicationServices;
		var now = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
		services.GetRequiredService<RefreshServingEpoch>()
			.Begin(now, services.GetRequiredService<ILastServedRotation>().Read());

		// Seeded here rather than from a hosted service: those start after the server is already
		// listening, and an unseeded guard refuses every device token it does not know yet.
		SeedSessions(services);

		app.UseExceptionHandler();

		// Outermost after the exception handler, so the status code it observes is the one the client
		// actually receives: silencing the framework's request-pipeline categories otherwise leaves a
		// request that fails without throwing - a 401, 404 or 409 - with no trace in the log at all.
		app.UseRequestOutcomeLogging();

		// Immediately after the outcome logging so a refusal is still recorded, and before anything that
		// would touch a secret store the host cannot read.
		app.UseLockedHostGate();

		app.UseTrustedReverseProxy();

		// api/plugin-pairing is excluded alongside the ProtocolConstants.All plugin paths even though it
		// does not start with /api/plugins: LoopbackConnection.IsTrusted, which every action on that
		// controller requires, rides on an ambient session cookie, so without this exclusion any website the
		// developer happens to have open could cross-origin read pending pairing requests - leaking plugin
		// ids and executable paths - and POST an approval.
		// The loopback listener's trust is ambient in the desktop webview, so it never answers with a CORS
		// grant: the desktop UI is same-origin with it, and no other page may read or preflight it.
		app.UseWhen(context => !LoopbackConnection.IsLoopbackListener(context)
				&& !ProtocolConstants.All.Any(path => context.Request.Path.StartsWithSegments(path))
				&& !context.Request.Path.StartsWithSegments("/api/plugin-pairing")
				&&
				// api/client-targets is excluded for exactly the reason api/plugin-pairing is: every
				// action on it is gated on LoopbackConnection.IsTrusted, an ambient credential, so
				// without this any page the user has open could drive a device attached to this machine.
				!context.Request.Path.StartsWithSegments("/api/client-targets")
				&& !context.Request.Path.StartsWithSegments("/api/ui-websocket/tickets")
				&& !context.Request.Path.StartsWithSegments(DeviceSetupDiagnosticsRateLimit.Path)
				&& !McpPaths.IsMcpRequest(context.Request.Path),
			branch => branch.UseCors("AllowAny"));

		app.UseMcpRequestGuard();
		app.UseSpaShellNoCache();

		// API responses are live state, so they must not be storable either. Without any
		// Cache-Control a cache may keep and reuse them heuristically, which is how a kiosk
		// browser kept rendering a deck built from a stale GET /api/folders (widgets pinned by a
		// newer release missing) until its cache was cleared by hand.
		app.UseApiNoStore();
		app.UseDefaultFiles();
		app.UseStaticFiles(SpaCachingApplicationBuilderExtensions.CreateSpaStaticFileOptions());
		app.UseWebSockets();
		app.UseRouting();
		app.UseRateLimiter();
		app.UseAuthentication();
		app.UseAuthorization();
		app.Use(async (context, next) =>
		{
			context.RequestServices.GetRequiredService<SecretWriteAuthority>().Grant(context.User);
			await next();
		});
		app.UseMcpSessionBinding();
		app.UseEndpoints(endpoints =>
		{
			endpoints.MapControllers();
			// Neither socket is mapped while the key ring is locked. ProtocolConstants.WebSocketPath is
			// /plugins/ws, outside /api, so the locked gate above never sees it - and a plugin that
			// connected would be told to act on a secret store the host cannot read.
			if (!KeyRingStartupState.IsLocked)
			{
				endpoints.MapUiWebSocket();
				endpoints.MapPluginWebSocket();
				endpoints.MapMacroDeckMcp();
			}

			endpoints.MapFallback("admin/{**path:file}", RespondNotFound).AllowAnonymous();
			endpoints.MapFallbackToFile("admin/{**path:nonfile}", "admin/index.html").AllowAnonymous();

			// One route per packaged device target (issue #727). Registered from what is on disk rather
			// than from a list in the host, so adding a target is a build change and nothing else.
			foreach (var targetId in WebClientTargets.Discover(env.WebRootPath))
			{
				endpoints
					.MapFallback($"{WebClientTargets.RootDirectoryName}/{targetId}/{{**path:file}}", RespondNotFound)
					.AllowAnonymous();
				endpoints
					.MapFallbackToFile($"{WebClientTargets.RootDirectoryName}/{targetId}/{{**path:nonfile}}",
						$"{WebClientTargets.RootDirectoryName}/{targetId}/index.html")
					.AllowAnonymous();
			}

			// A missing file must not fall through to a shell or, with no endpoint at all, to the
			// fallback authorization policy, which answers an anonymous request with 401.
			endpoints.MapFallback("{**path:file}", RespondNotFound).AllowAnonymous();
			if (SpaPlaceholder.IsClientMissing(env.WebRootPath))
			{
				endpoints.MapFallback(SpaPlaceholder.Handle).AllowAnonymous();
			}
			else
			{
				endpoints.MapFallbackToFile("{**path:nonfile}", "index.html").AllowAnonymous();
			}
		});
	}

	private static Task RespondNotFound(HttpContext context)
	{
		context.Response.StatusCode = StatusCodes.Status404NotFound;
		return Task.CompletedTask;
	}
}
