using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MacroDeck.Localization;
using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Application.Logging;
using MacroDeckHost.Application.Network.Tls;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Application.Variables.Colors;

namespace MacroDeckHost.Application.Services;

public partial class AppPreferenceService : IAppPreferenceService
{
	public const string ThemeModeKey = "appearance.themeMode";

	public const string AccentColorKey = "appearance.accentColor";

	public const string FontFamilyKey = "appearance.fontFamily";

	public const string ThemeIdKey = "appearance.themeId";

	// Keyed under the historical "telemetry." prefix: the value seeds the key ring's KEK store
	// identity, so renaming it would orphan every existing installation's encrypted key material.
	public const string InstallationIdKey = "telemetry.installationId";
	public const string MinimumLogLevelKey = "logging.minimumLevel";
	public const string PublicPortKey = "network.publicPort";

	// Read raw by EarlyAppPreferenceReader before the DI container exists, because Kestrel's
	// endpoints - and therefore the TLS decision - are configured before the host is built.
	public const string TlsEnabledKey = "network.tls.enabled";
	public const string TlsModeKey = "network.tls.mode";
	public const string TlsHttpsPortKey = "network.tls.httpsPort";

	public const string DiscoveryEnabledKey = "network.discovery.enabled";
	public const string ReverseProxyTrustedKey = "network.reverse-proxy.trusted";

	public const string AdbEnabledKey = "adb.enabled";
	public const string AdbExecutablePathKey = "adb.executablePath";
	public const string AdbUsbConnectionsEnabledKey = "adb.usbConnectionsEnabled";
	public const string AdbDefaultDeviceSerialKey = "adb.defaultDeviceSerial";
	public const string AdbStopServerOnExitKey = "adb.stopServerOnExit";
	public const string AdbAllowPluginsKey = "adb.allowPlugins";
	public const string AdbDeviceIdKeyKey = "adb.deviceIdKey";

	public const string NativeUsbEnabledKey = "usb.nativeEnabled";
	public const string NativeUsbDevicesKey = "usb.nativeDevices";

	public const bool DefaultNativeUsbEnabled = false;

	public const int MaxNativeUsbRememberedDevices = 32;

	public const int MaxNativeUsbDeviceNameLength = 96;

	public const string DeveloperModeKey = "developer.mode";

	public const string LockScreenEnabledKey = "lock.clientLockScreen";

	// Armed by AuthService.Setup rather than defaulting to true, so that an installation which
	// already has an account never starts owing an onboarding wizard after an update.
	public const string OnboardingPendingKey = "onboarding.pending";

	// Written only by the host identity key provider, and never taken from a backup: it records whether
	// this installation ever handed out an identity, so a key missing later is reported as a renewal.
	public const string HostIdentityIssuedKey = "identity.issued";

	// Written and read only by the backup recovery key service. Deliberately outside BackupSettings so
	// a settings update can never point the installation at a secret row that does not exist, which
	// would orphan every backup already taken.
	public const string BackupRecoveryKeySecretIdKey = "backups.recoveryKeySecretId";
	public const string BackupRecoveryKeyCreatedAtKey = "backups.recoveryKeyCreatedAt";
	public const string BackupRecoveryKeyExportedAtKey = "backups.recoveryKeyExportedAt";

	// Written and read only by the Connect credential store. Deliberately kept out of every backup
	// archive (see BackupComponentGroups.PreferenceKeyDenyPrefixes and BackupSnapshotSource) so a cloud
	// credential never travels inside one.
	public const string ConnectCredentialSecretIdKey = "connect.credentialSecretId";
	public const string ConnectCredentialSubjectKey = "connect.credentialSubject";
	public const string ConnectCredentialCachedDisplayNameKey = "connect.credentialCachedDisplayName";
	public const string ConnectCredentialCachedPictureUrlKey = "connect.credentialCachedPictureUrl";
	public const string ConnectCredentialIssuedAtKey = "connect.credentialIssuedAt";
	public const string ConnectCredentialIssuerKey = "connect.credentialIssuer";
	public const string ConnectSuspensionRetryNotBeforeKey = "connect.suspensionRetryNotBefore";

	// The key id the user last made or kept, never the key. It stays out of a restore, so a key the restore
	// brought back shows up as a different one.
	public const string BackupAcceptedRecoveryKeyIdKey = "backups.acceptedRecoveryKeyId";

	// Written by the staged restore in the transaction that brings the accounts back.
	public const string SessionsEndedAtKey = "auth.sessionsEndedAt";

	public const string BackupScheduleFrequencyKey = "backups.schedule.frequency";
	public const string BackupScheduleTimeOfDayKey = "backups.schedule.timeOfDay";
	public const string BackupScheduleDayOfWeekKey = "backups.schedule.dayOfWeek";
	public const string BackupScheduleDayOfMonthKey = "backups.schedule.dayOfMonth";
	public const string BackupScheduleLastRunAtKey = "backups.schedule.lastRunAt";
	public const string BackupRetentionPolicyKey = "backups.retention.policy";
	public const string BackupRetentionKeepLatestKey = "backups.retention.keepLatest";
	public const string BackupBeforeHostUpdateKey = "backups.triggers.beforeHostUpdate";
	public const string BackupBeforePluginUpdateKey = "backups.triggers.beforePluginUpdate";
	public const string LocalizationCultureKey = "localization.culture";
	public const string LocalizationTimeFormatKey = "localization.timeFormat";

	public const string TimeFormatSystem = "system";
	public const string TimeFormat12H = "12h";
	public const string TimeFormat24H = "24h";

	public const string ExtensionsStoreEnabledKey = "extensions.storeEnabled";
	public const string ExtensionsCheckForUpdatesKey = "extensions.checkForUpdates";
	public const string ExtensionsNotifyOnUpdatesKey = "extensions.notifyOnUpdates";
	public const string ExtensionsRefreshIntervalMinutesKey = "extensions.refreshIntervalMinutes";
	public const string ExtensionsAutoUpdateKey = "extensions.autoUpdate";
	public const string ExtensionsAskForRatingsKey = "extensions.askForRatings";
	public const string AnnouncementLastSeenNumberKey = "announcements.lastSeenNumber";
	public const string WidgetTypeFavoritesKey = "widgets.favoriteTypes";
	public const string ColorPaletteKey = "colors.palette";

	public const bool DefaultExtensionsStoreEnabled = true;
	public const bool DefaultExtensionsCheckForUpdates = true;
	public const bool DefaultExtensionsNotifyOnUpdates = true;
	public const int DefaultExtensionsRefreshIntervalMinutes = 60;
	public const bool DefaultExtensionsAutoUpdate = false;
	public const bool DefaultExtensionsAskForRatings = true;

	// The issue requires the store to check for updates at least hourly, so a longer interval must never
	// be settable - only the lower bound protects the registry from being polled too aggressively.
	public const int MinExtensionsRefreshIntervalMinutes = 15;
	public const int MaxExtensionsRefreshIntervalMinutes = 60;

	public const string DefaultThemeMode = "system";

	public const bool DefaultAdbUsbConnectionsEnabled = true;

	public const bool DefaultAdbAllowPlugins = true;

	public const string BackupScheduleOff = "off";
	public const string BackupScheduleDaily = "daily";
	public const string BackupScheduleWeekly = "weekly";
	public const string BackupScheduleMonthly = "monthly";

	public const string DefaultBackupScheduleFrequency = BackupScheduleOff;
	public const string DefaultBackupScheduleTimeOfDay = "03:00";
	public const DayOfWeek DefaultBackupScheduleDayOfWeek = DayOfWeek.Sunday;
	public const int DefaultBackupScheduleDayOfMonth = 1;
	public const string DefaultBackupRetentionPolicy = "keep-latest";
	public const int DefaultBackupRetentionKeepLatest = 7;
	public const int MinBackupRetentionKeepLatest = 1;
	public const int MaxBackupRetentionKeepLatest = 100;
	public const bool DefaultBackupBeforeHostUpdate = true;
	public const bool DefaultBackupBeforePluginUpdate = true;

	private const int MaxAdbDeviceSerialLength = 128;

	private const int AdbDeviceIdKeyLength = 32;

	private static readonly string[] _validThemeModes = ["light", "dark", "system"];

	private readonly IAppPreferenceRepository _repository;
	private readonly IBuildEnvironment _buildEnvironment;
	private readonly IHostListenerState _listenerState;
	private readonly IPublicTlsCertificateStore? _certificateStore;
	private readonly IThemeCatalog? _themes;
	private readonly IFontCatalog? _fonts;
	private readonly IColorReferenceResolver _colors;

	public AppPreferenceService(
		IAppPreferenceRepository repository,
		IBuildEnvironment buildEnvironment,
		IHostListenerState listenerState,
		IColorReferenceResolver colors,
		IPublicTlsCertificateStore? certificateStore = null,
		IThemeCatalog? themes = null,
		IFontCatalog? fonts = null)
	{
		_colors = colors;
		_repository = repository;
		_buildEnvironment = buildEnvironment;
		_listenerState = listenerState;
		_certificateStore = certificateStore;
		_themes = themes;
		_fonts = fonts;
	}

	public async Task<AppearanceSettings> GetAppearance()
	{
		return PresentAppearance(await GetStoredAppearance());
	}

	public async Task<AppearanceSettings> SetAppearance(
		string? themeMode,
		string? accentColor,
		string? fontFamily = null)
	{
		var current = await GetStoredAppearance();
		var theme = current.Theme;
		var accent = NormalizeAccentColor(accentColor);
		var family = fontFamily?.Trim() ?? current.FontFamily;
		var updated = new StoredAppearance(NormalizeThemeMode(themeMode),
			string.Equals(accent, theme.AccentColor(), StringComparison.OrdinalIgnoreCase) ? string.Empty : accent,
			current.FontFamily.Length == 0 && family == ThemeFonts.Installed(_fonts, theme) ? string.Empty : family,
			theme);

		await _repository.SetValue(ThemeModeKey, updated.ThemeMode);
		await _repository.SetValue(AccentColorKey, updated.AccentColor);
		await _repository.SetValue(FontFamilyKey, updated.FontFamily);

		return PresentAppearance(updated);
	}

	public async Task<AppearanceSettings> SetTheme(string themeId)
	{
		await _repository.SetValue(ThemeIdKey, themeId);
		return await GetAppearance();
	}

	private async Task<StoredAppearance> GetStoredAppearance()
	{
		var themeId = (await _repository.GetByKey(ThemeIdKey))?.Value;
		return new StoredAppearance(NormalizeThemeMode((await _repository.GetByKey(ThemeModeKey))?.Value),
			NormalizeAccentColor((await _repository.GetByKey(AccentColorKey))?.Value),
			(await _repository.GetByKey(FontFamilyKey))?.Value?.Trim() ?? string.Empty,
			_themes?.Resolve(themeId) ?? BuiltInThemes.Default);
	}

	private AppearanceSettings PresentAppearance(StoredAppearance stored)
	{
		var themeAccent = stored.Theme.AccentColor();
		var isReference = ColorReference.TryParse(stored.AccentColor, out _);
		var accent = isReference
			? RgbaColor.Parse(_colors.Resolve(stored.AccentColor))?.ToOpaqueString() ?? themeAccent
			: stored.AccentColor;
		return new AppearanceSettings(stored.ThemeMode,
			accent.Length > 0 ? accent : themeAccent,
			stored.FontFamily.Length > 0 ? stored.FontFamily : ThemeFonts.Installed(_fonts, stored.Theme),
			isReference ? stored.AccentColor : null,
			stored.FontFamily,
			stored.Theme);
	}

	private sealed record StoredAppearance(
		string ThemeMode,
		string AccentColor,
		string FontFamily,
		ResolvedTheme Theme);

	public async Task<Guid> GetInstallationId()
	{
		var stored = (await _repository.GetByKey(InstallationIdKey))?.Value;
		if (Guid.TryParse(stored, out var existing) && existing != Guid.Empty)
		{
			return existing;
		}

		var created = Guid.NewGuid();
		await _repository.SetValue(InstallationIdKey, created.ToString("D"));

		return created;
	}

	public async Task<byte[]> GetAdbDeviceIdKey()
	{
		var stored = (await _repository.GetByKey(AdbDeviceIdKeyKey))?.Value;
		if (TryDecodeDeviceIdKey(stored) is { } existing)
		{
			return existing;
		}

		var created = RandomNumberGenerator.GetBytes(AdbDeviceIdKeyLength);
		await _repository.SetValue(AdbDeviceIdKeyKey, Convert.ToBase64String(created));

		return created;
	}

	private static byte[]? TryDecodeDeviceIdKey(string? stored)
	{
		if (string.IsNullOrEmpty(stored))
		{
			return null;
		}

		var buffer = new byte[AdbDeviceIdKeyLength];
		return Convert.TryFromBase64String(stored, buffer, out var written) && written == AdbDeviceIdKeyLength
			? buffer
			: null;
	}

	public async Task<LoggingSettings> GetLogging()
	{
		var stored = (await _repository.GetByKey(MinimumLogLevelKey))?.Value;
		var channelDefault = LogLevelDefaults.ForChannel(_buildEnvironment.Channel);

		return new LoggingSettings(NormalizeLogLevel(stored, channelDefault), channelDefault);
	}

	public async Task<LoggingSettings> SetLogging(LogEntryLevel? minimumLevel)
	{
		var channelDefault = LogLevelDefaults.ForChannel(_buildEnvironment.Channel);
		var resolved = new LoggingSettings(
			minimumLevel is { } requested && Enum.IsDefined(requested) ? requested : channelDefault,
			channelDefault);

		await _repository.SetValue(MinimumLogLevelKey, resolved.MinimumLevel.ToString());

		return resolved;
	}

	public async Task<NetworkSettings> GetNetwork()
	{
		var storedPort = (await _repository.GetByKey(PublicPortKey))?.Value;
		var storedTlsEnabled = (await _repository.GetByKey(TlsEnabledKey))?.Value;
		var storedTlsMode = (await _repository.GetByKey(TlsModeKey))?.Value;
		var storedTlsHttpsPort = (await _repository.GetByKey(TlsHttpsPortKey))?.Value;
		var storedDiscoveryEnabled = (await _repository.GetByKey(DiscoveryEnabledKey))?.Value;
		var storedReverseProxyTrusted = (await _repository.GetByKey(ReverseProxyTrustedKey))?.Value;

		return BuildNetworkSettings(NormalizePublicPort(storedPort),
			NormalizeTlsEnabled(storedTlsEnabled),
			PublicTlsSelector.ParseMode(storedTlsMode),
			NormalizeTlsHttpsPort(storedTlsHttpsPort),
			NormalizeFlag(storedDiscoveryEnabled, true),
			NormalizeFlag(storedReverseProxyTrusted, false));
	}

	public async Task<NetworkSettings> SetNetwork(
		int? publicPort,
		bool? tlsEnabled = null,
		string? tlsMode = null,
		int? tlsHttpsPort = null,
		bool? discoveryEnabled = null,
		bool? reverseProxyTrusted = null)
	{
		var current = await GetNetwork();
		var resolvedDiscoveryEnabled = discoveryEnabled ?? current.DiscoveryEnabled;
		var resolvedReverseProxyTrusted = reverseProxyTrusted ?? current.ReverseProxyTrusted;

		var resolvedPort = NormalizePublicPort(publicPort?.ToString(CultureInfo.InvariantCulture));
		var resolvedTlsEnabled = tlsEnabled ?? PublicTlsSelector.DefaultTlsEnabled;
		var resolvedTlsMode = PublicTlsSelector.ParseMode(tlsMode);
		var resolvedTlsHttpsPort = NormalizeTlsHttpsPort(tlsHttpsPort?.ToString(CultureInfo.InvariantCulture));

		// Only the keys that actually changed are written, compared against their normalized current
		// value rather than the raw stored string: a caller that only means to change the port must
		// not also rewrite three untouched TLS keys underneath it just because they were never
		// written before and default to their build default.
		if (resolvedPort != current.PublicPort)
		{
			await _repository.SetValue(PublicPortKey, resolvedPort.ToString(CultureInfo.InvariantCulture));
		}

		if (resolvedTlsEnabled != current.TlsEnabled)
		{
			await _repository.SetValue(TlsEnabledKey, resolvedTlsEnabled.ToString());
		}

		if (resolvedTlsMode != current.TlsMode)
		{
			await _repository.SetValue(TlsModeKey, resolvedTlsMode.ToString());
		}

		if (resolvedTlsHttpsPort != current.TlsHttpsPort)
		{
			await _repository.SetValue(TlsHttpsPortKey, resolvedTlsHttpsPort.ToString(CultureInfo.InvariantCulture));
		}

		if (resolvedDiscoveryEnabled != current.DiscoveryEnabled)
		{
			await _repository.SetValue(DiscoveryEnabledKey, resolvedDiscoveryEnabled.ToString());
		}

		if (resolvedReverseProxyTrusted != current.ReverseProxyTrusted)
		{
			await _repository.SetValue(ReverseProxyTrustedKey, resolvedReverseProxyTrusted.ToString());
			ReverseProxyTrust.Enabled = resolvedReverseProxyTrusted;
		}

		return BuildNetworkSettings(resolvedPort,
			resolvedTlsEnabled,
			resolvedTlsMode,
			resolvedTlsHttpsPort,
			resolvedDiscoveryEnabled,
			resolvedReverseProxyTrusted);
	}

	public async Task<AdbSettings> GetAdb()
	{
		var enabled = (await _repository.GetByKey(AdbEnabledKey))?.Value;
		var executablePath = (await _repository.GetByKey(AdbExecutablePathKey))?.Value;
		var usbConnectionsEnabled = (await _repository.GetByKey(AdbUsbConnectionsEnabledKey))?.Value;
		var defaultDeviceSerial = (await _repository.GetByKey(AdbDefaultDeviceSerialKey))?.Value;
		var stopServerOnExit = (await _repository.GetByKey(AdbStopServerOnExitKey))?.Value;
		var allowPlugins = (await _repository.GetByKey(AdbAllowPluginsKey))?.Value;

		return new AdbSettings(NormalizeAdbFlag(enabled),
			NormalizeAdbExecutablePath(executablePath),
			NormalizeAdbFlag(usbConnectionsEnabled, DefaultAdbUsbConnectionsEnabled),
			NormalizeAdbDeviceSerial(defaultDeviceSerial),
			NormalizeAdbFlag(stopServerOnExit),
			NormalizeAdbFlag(allowPlugins, DefaultAdbAllowPlugins));
	}

	public async Task<AdbSettings> SetAdb(
		bool? enabled,
		string? executablePath,
		bool? usbConnectionsEnabled,
		string? defaultDeviceSerial,
		bool? stopServerOnExit,
		bool allowPlugins)
	{
		var resolved = new AdbSettings(NormalizeAdbFlag(enabled?.ToString()),
			NormalizeAdbExecutablePath(executablePath),
			NormalizeAdbFlag(usbConnectionsEnabled?.ToString(), DefaultAdbUsbConnectionsEnabled),
			NormalizeAdbDeviceSerial(defaultDeviceSerial),
			NormalizeAdbFlag(stopServerOnExit?.ToString()),
			allowPlugins);

		await _repository.SetValue(AdbEnabledKey, resolved.Enabled.ToString());
		await _repository.SetValue(AdbExecutablePathKey, resolved.ExecutablePath ?? string.Empty);
		await _repository.SetValue(AdbUsbConnectionsEnabledKey, resolved.UsbConnectionsEnabled.ToString());
		await _repository.SetValue(AdbDefaultDeviceSerialKey, resolved.DefaultDeviceSerial ?? string.Empty);
		await _repository.SetValue(AdbStopServerOnExitKey, resolved.StopServerOnExit.ToString());
		await _repository.SetValue(AdbAllowPluginsKey, resolved.AllowPlugins.ToString());

		return resolved;
	}

	public async Task<NativeUsbSettings> GetNativeUsb()
	{
		var enabled = (await _repository.GetByKey(NativeUsbEnabledKey))?.Value;
		var devices = (await _repository.GetByKey(NativeUsbDevicesKey))?.Value;

		return new NativeUsbSettings(NormalizeAdbFlag(enabled, DefaultNativeUsbEnabled),
			ParseNativeUsbDevices(devices));
	}

	public async Task<NativeUsbSettings> SetNativeUsb(
		bool? enabled,
		IReadOnlyList<RememberedUsbDevice>? rememberedDevices)
	{
		var current = await GetNativeUsb();
		var resolved = new NativeUsbSettings(enabled ?? current.Enabled,
			NormalizeNativeUsbDevices(rememberedDevices ?? current.RememberedDevices));

		await _repository.SetValue(NativeUsbEnabledKey, resolved.Enabled.ToString());
		await _repository.SetValue(NativeUsbDevicesKey,
			JsonSerializer.Serialize(resolved.RememberedDevices
				.Select(device => new StoredUsbDevice(device.Serial, device.Name))));

		return resolved;
	}

	public async Task<DeveloperSettings> GetDeveloper()
	{
		var enabled = (await _repository.GetByKey(DeveloperModeKey))?.Value;

		return new DeveloperSettings(NormalizeDeveloperMode(enabled));
	}

	public async Task<DeveloperSettings> SetDeveloper(bool? enabled)
	{
		var resolved = new DeveloperSettings(enabled ?? false);

		await _repository.SetValue(DeveloperModeKey, resolved.Enabled.ToString());

		return resolved;
	}

	public async Task<OnboardingSettings> GetOnboarding()
	{
		var pending = (await _repository.GetByKey(OnboardingPendingKey))?.Value;

		return new OnboardingSettings(NormalizeOnboardingPending(pending));
	}

	public async Task<OnboardingSettings> SetOnboarding(bool? pending)
	{
		var resolved = new OnboardingSettings(pending ?? false);

		await _repository.SetValue(OnboardingPendingKey, resolved.Pending.ToString());

		return resolved;
	}

	public async Task<LockScreenSettings> GetLockScreen()
	{
		var enabled = (await _repository.GetByKey(LockScreenEnabledKey))?.Value;

		return new LockScreenSettings(NormalizeLockScreenEnabled(enabled));
	}

	// Opt-in: an upgrade or a blank store must not start showing a lock screen on clients that
	// never asked for one.
	public async Task<LockScreenSettings> SetLockScreen(bool? enabled)
	{
		var resolved = new LockScreenSettings(enabled ?? false);

		await _repository.SetValue(LockScreenEnabledKey, resolved.Enabled.ToString());

		return resolved;
	}

	public async Task<BackupSettings> GetBackups()
	{
		return new BackupSettings(
			NormalizeBackupFrequency((await _repository.GetByKey(BackupScheduleFrequencyKey))?.Value),
			NormalizeTimeOfDay((await _repository.GetByKey(BackupScheduleTimeOfDayKey))?.Value),
			NormalizeDayOfWeek((await _repository.GetByKey(BackupScheduleDayOfWeekKey))?.Value),
			NormalizeDayOfMonth((await _repository.GetByKey(BackupScheduleDayOfMonthKey))?.Value),
			NormalizeRetentionPolicy((await _repository.GetByKey(BackupRetentionPolicyKey))?.Value),
			NormalizeKeepLatest((await _repository.GetByKey(BackupRetentionKeepLatestKey))?.Value),
			NormalizeFlag((await _repository.GetByKey(BackupBeforeHostUpdateKey))?.Value,
				DefaultBackupBeforeHostUpdate),
			NormalizeFlag((await _repository.GetByKey(BackupBeforePluginUpdateKey))?.Value,
				DefaultBackupBeforePluginUpdate));
	}

	public async Task<BackupSettings> SetBackups(
		string? scheduleFrequency,
		string? scheduleTimeOfDay,
		string? scheduleDayOfWeek,
		int? scheduleDayOfMonth,
		string? retentionPolicy,
		int? retentionKeepLatest,
		bool? beforeHostUpdate,
		bool? beforePluginUpdate)
	{
		var current = await GetBackups();
		var resolved = new BackupSettings(
			scheduleFrequency is null ? current.ScheduleFrequency : NormalizeBackupFrequency(scheduleFrequency),
			scheduleTimeOfDay is null ? current.ScheduleTimeOfDay : NormalizeTimeOfDay(scheduleTimeOfDay),
			scheduleDayOfWeek is null ? current.ScheduleDayOfWeek : NormalizeDayOfWeek(scheduleDayOfWeek),
			scheduleDayOfMonth is null
				? current.ScheduleDayOfMonth
				: NormalizeDayOfMonth(scheduleDayOfMonth.Value.ToString(CultureInfo.InvariantCulture)),
			retentionPolicy is null ? current.RetentionPolicy : NormalizeRetentionPolicy(retentionPolicy),
			retentionKeepLatest is null
				? current.RetentionKeepLatest
				: NormalizeKeepLatest(retentionKeepLatest.Value.ToString(CultureInfo.InvariantCulture)),
			beforeHostUpdate ?? current.BeforeHostUpdate,
			beforePluginUpdate ?? current.BeforePluginUpdate);

		await _repository.SetValue(BackupScheduleFrequencyKey, resolved.ScheduleFrequency);
		await _repository.SetValue(BackupScheduleTimeOfDayKey, resolved.ScheduleTimeOfDay);
		await _repository.SetValue(BackupScheduleDayOfWeekKey, resolved.ScheduleDayOfWeek.ToString());
		await _repository.SetValue(BackupScheduleDayOfMonthKey,
			resolved.ScheduleDayOfMonth.ToString(CultureInfo.InvariantCulture));
		await _repository.SetValue(BackupRetentionPolicyKey, resolved.RetentionPolicy);
		await _repository.SetValue(BackupRetentionKeepLatestKey,
			resolved.RetentionKeepLatest.ToString(CultureInfo.InvariantCulture));
		await _repository.SetValue(BackupBeforeHostUpdateKey, resolved.BeforeHostUpdate.ToString());
		await _repository.SetValue(BackupBeforePluginUpdateKey, resolved.BeforePluginUpdate.ToString());

		return resolved;
	}

	public async Task<ExtensionSettings> GetExtensions()
	{
		var storeEnabled = (await _repository.GetByKey(ExtensionsStoreEnabledKey))?.Value;
		var checkForUpdates = (await _repository.GetByKey(ExtensionsCheckForUpdatesKey))?.Value;
		var notifyOnUpdates = (await _repository.GetByKey(ExtensionsNotifyOnUpdatesKey))?.Value;
		var refreshIntervalMinutes = (await _repository.GetByKey(ExtensionsRefreshIntervalMinutesKey))?.Value;
		var autoUpdate = (await _repository.GetByKey(ExtensionsAutoUpdateKey))?.Value;
		var askForRatings = (await _repository.GetByKey(ExtensionsAskForRatingsKey))?.Value;

		return new ExtensionSettings(NormalizeExtensionsFlag(storeEnabled, DefaultExtensionsStoreEnabled),
			NormalizeExtensionsFlag(checkForUpdates, DefaultExtensionsCheckForUpdates),
			NormalizeExtensionsFlag(notifyOnUpdates, DefaultExtensionsNotifyOnUpdates),
			NormalizeRefreshIntervalMinutes(refreshIntervalMinutes),
			NormalizeExtensionsFlag(autoUpdate, DefaultExtensionsAutoUpdate),
			NormalizeExtensionsFlag(askForRatings, DefaultExtensionsAskForRatings));
	}

	public async Task<ExtensionSettings> SetExtensions(
		bool? storeEnabled,
		bool? checkForUpdates,
		bool? notifyOnUpdates,
		int? refreshIntervalMinutes,
		bool? autoUpdate = null,
		bool? askForRatings = null)
	{
		var current = await GetExtensions();
		var resolved = new ExtensionSettings(storeEnabled ?? current.StoreEnabled,
			checkForUpdates ?? current.CheckForUpdates,
			notifyOnUpdates ?? current.NotifyOnUpdates,
			refreshIntervalMinutes is { } minutes
				? NormalizeRefreshIntervalMinutes(minutes.ToString(CultureInfo.InvariantCulture))
				: current.RefreshIntervalMinutes,
			autoUpdate ?? current.AutoUpdate,
			askForRatings ?? current.AskForRatings);

		await _repository.SetValue(ExtensionsStoreEnabledKey, resolved.StoreEnabled.ToString());
		await _repository.SetValue(ExtensionsCheckForUpdatesKey, resolved.CheckForUpdates.ToString());
		await _repository.SetValue(ExtensionsNotifyOnUpdatesKey, resolved.NotifyOnUpdates.ToString());
		await _repository.SetValue(ExtensionsRefreshIntervalMinutesKey,
			resolved.RefreshIntervalMinutes.ToString(CultureInfo.InvariantCulture));
		await _repository.SetValue(ExtensionsAutoUpdateKey, resolved.AutoUpdate.ToString());
		await _repository.SetValue(ExtensionsAskForRatingsKey, resolved.AskForRatings.ToString());

		return resolved;
	}

	public async Task<LocalizationSettings> GetLocalization()
	{
		var culture = (await _repository.GetByKey(LocalizationCultureKey))?.Value;

		return LocalizationCultureValidation.IsValid(culture)
			? new LocalizationSettings(culture!, false)
			: new LocalizationSettings(SystemCulture(), true);
	}

	// Reported as-is rather than narrowed to a language Macro Deck ships: text falls back to English
	// through the resolver's own chain, while dates, times and numbers still format the way this
	// reader's system does - which stays right even when their language is not translated yet.
	private static string SystemCulture()
	{
		var culture = CultureInfo.CurrentUICulture.Name;
		return LocalizationCultureValidation.IsValid(culture) ? culture : LocalizationDefaults.Culture;
	}

	// Rejected rather than normalized: a garbled culture must not silently overwrite whatever is already
	// stored, unlike ThemeMode/AccentColor above which always have a safe default to fall back to on write.
	public async Task<LocalizationSettings> SetLocalization(string? culture)
	{
		// Blank is the one non-culture that means something: following the system is the absence of a
		// choice, so clearing the stored value is how it is expressed - and it has to be written, not
		// merely skipped, to undo a choice that was made earlier.
		if (string.IsNullOrWhiteSpace(culture))
		{
			await _repository.SetValue(LocalizationCultureKey, string.Empty);
			return await GetLocalization();
		}

		if (!LocalizationCultureValidation.IsValid(culture))
		{
			return await GetLocalization();
		}

		await _repository.SetValue(LocalizationCultureKey, culture);
		return new LocalizationSettings(culture, false);
	}

	public async Task<string> GetTimeFormat()
	{
		return NormalizeTimeFormat((await _repository.GetByKey(LocalizationTimeFormatKey))?.Value);
	}

	public async Task<string> SetTimeFormat(string? timeFormat)
	{
		var resolved = NormalizeTimeFormat(timeFormat);
		await _repository.SetValue(LocalizationTimeFormatKey, resolved);
		return resolved;
	}

	private static string NormalizeTimeFormat(string? value)
	{
		return value?.Trim().ToLowerInvariant() switch
		{
			TimeFormat12H => TimeFormat12H,
			TimeFormat24H => TimeFormat24H,
			_ => TimeFormatSystem
		};
	}

	public async Task<DateTimeOffset?> GetBackupScheduleLastRun()
	{
		return DateTimeOffset.TryParse((await _repository.GetByKey(BackupScheduleLastRunAtKey))?.Value,
			CultureInfo.InvariantCulture,
			DateTimeStyles.RoundtripKind,
			out var parsed)
			? parsed
			: null;
	}

	public Task SetBackupScheduleLastRun(DateTimeOffset value)
	{
		return _repository.SetValue(BackupScheduleLastRunAtKey, value.ToString("O", CultureInfo.InvariantCulture));
	}

	private static string NormalizeBackupFrequency(string? value)
	{
		return value?.Trim().ToLowerInvariant() switch
		{
			BackupScheduleDaily => BackupScheduleDaily,
			BackupScheduleWeekly => BackupScheduleWeekly,
			BackupScheduleMonthly => BackupScheduleMonthly,
			_ => BackupScheduleOff
		};
	}

	private static string NormalizeTimeOfDay(string? value)
	{
		return TimeOnly.TryParseExact(value?.Trim(),
			"HH:mm",
			CultureInfo.InvariantCulture,
			DateTimeStyles.None,
			out var parsed)
			? parsed.ToString("HH:mm", CultureInfo.InvariantCulture)
			: DefaultBackupScheduleTimeOfDay;
	}

	private static DayOfWeek NormalizeDayOfWeek(string? value)
	{
		return Enum.TryParse<DayOfWeek>(value?.Trim(), true, out var parsed) && Enum.IsDefined(parsed)
			? parsed
			: DefaultBackupScheduleDayOfWeek;
	}

	private static int NormalizeDayOfMonth(string? value)
	{
		return int.TryParse(value?.Trim(), CultureInfo.InvariantCulture, out var parsed) && parsed is >= 1 and <= 31
			? parsed
			: DefaultBackupScheduleDayOfMonth;
	}

	private static string NormalizeRetentionPolicy(string? value)
	{
		var trimmed = value?.Trim();

		return string.IsNullOrEmpty(trimmed) ? DefaultBackupRetentionPolicy : trimmed;
	}

	private static int NormalizeKeepLatest(string? value)
	{
		return int.TryParse(value?.Trim(), CultureInfo.InvariantCulture, out var parsed)
			? Math.Clamp(parsed, MinBackupRetentionKeepLatest, MaxBackupRetentionKeepLatest)
			: DefaultBackupRetentionKeepLatest;
	}

	private static bool NormalizeFlag(string? value, bool fallback)
	{
		return bool.TryParse(value, out var parsed) ? parsed : fallback;
	}

	private NetworkSettings BuildNetworkSettings(
		int publicPort,
		bool tlsEnabled,
		PublicTlsMode tlsMode,
		int tlsHttpsPort,
		bool discoveryEnabled,
		bool reverseProxyTrusted)
	{
		var certificateInfo = _certificateStore?.ReadInfo();
		var authorityInfo = _certificateStore?.ReadAuthorityInfo();
		var now = DateTimeOffset.UtcNow;
		var activeEndpoints = _listenerState.PublicEndpoints;

		return new NetworkSettings(publicPort,
			BuildConfig.DefaultPublicPort,
			_listenerState.PublicPort,
			_listenerState.PublicPortOverriddenByEnvironment,
			_listenerState.RefusedConfiguredPublicPort == publicPort,
			!_listenerState.PublicListenerAvailable,
			tlsEnabled,
			tlsMode,
			tlsHttpsPort,
			BuildConfig.DefaultPublicHttpsPort,
			activeEndpoints.HttpsPort is not null,
			activeEndpoints.TlsMode,
			activeEndpoints.HttpsPort,
			_listenerState.TlsFailure,
			_listenerState.TlsRejection,
			certificateInfo is not null,
			certificateInfo?.Source,
			certificateInfo?.Subject,
			certificateInfo?.Fingerprint,
			certificateInfo?.NotBefore,
			certificateInfo?.NotAfter,
			certificateInfo is not null && certificateInfo.IsExpired(now),
			certificateInfo is not null && certificateInfo.IsNotYetValid(now),
			_listenerState.ActiveCertificateFingerprint,
			certificateInfo?.Source == PublicTlsCertificateSource.LocalCa,
			authorityInfo is not null,
			authorityInfo?.Subject,
			authorityInfo?.Fingerprint,
			authorityInfo?.NotBefore,
			authorityInfo?.NotAfter,
			discoveryEnabled,
			reverseProxyTrusted);
	}

	private static int NormalizePublicPort(string? value)
	{
		return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var port)
			&& PublicPortSelector.IsConfigurable(port)
				? port
				: BuildConfig.DefaultPublicPort;
	}

	// Shares PublicTlsSelector's default so the reported configuration matches the listeners that were
	// actually opened. Two defaults here would make a fresh install report HTTPS as off while serving it,
	// which NetworkListenerIdentity reads as a pending change and turns into a restart prompt that
	// restarting cannot clear.
	private static bool NormalizeTlsEnabled(string? value)
	{
		return PublicTlsSelector.IsTlsEnabled(value);
	}

	private static int NormalizeTlsHttpsPort(string? value)
	{
		return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var port)
			&& PublicPortSelector.IsConfigurable(port)
				? port
				: BuildConfig.DefaultPublicHttpsPort;
	}

	// Developer Mode defaults to off: it is the kill switch for interactive plugin pairing, so an
	// upgrade or a blank store must not turn it on by itself.
	private static bool NormalizeDeveloperMode(string? value)
	{
		return bool.TryParse(value, out var parsed) && parsed;
	}

	private static bool NormalizeOnboardingPending(string? value)
	{
		return bool.TryParse(value, out var parsed) && parsed;
	}

	private static bool NormalizeLockScreenEnabled(string? value)
	{
		return bool.TryParse(value, out var parsed) && parsed;
	}

	private static bool NormalizeExtensionsFlag(string? value, bool fallback)
	{
		return bool.TryParse(value, out var parsed) ? parsed : fallback;
	}

	private static int NormalizeRefreshIntervalMinutes(string? value)
	{
		return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes)
			? Math.Clamp(minutes, MinExtensionsRefreshIntervalMinutes, MaxExtensionsRefreshIntervalMinutes)
			: DefaultExtensionsRefreshIntervalMinutes;
	}

	private static string NormalizeThemeMode(string? value)
	{
		return value is not null && _validThemeModes.Contains(value) ? value : DefaultThemeMode;
	}

	private static LogEntryLevel NormalizeLogLevel(string? value, LogEntryLevel fallback)
	{
		return Enum.TryParse<LogEntryLevel>(value, true, out var parsed) && Enum.IsDefined(parsed)
			? parsed
			: fallback;
	}

	private static string NormalizeAccentColor(string? value)
	{
		return value is not null && (HexColorRegex().IsMatch(value) || ColorReference.TryParse(value, out _))
			? value
			: string.Empty;
	}

	// Both adb flags default to off: adb spawns external processes and, once USB connections are
	// enabled, opens a reverse tunnel, so an upgrade or a blank store must not turn either on by itself.
	private static bool NormalizeAdbFlag(string? value, bool fallback = false)
	{
		return bool.TryParse(value, out var parsed) ? parsed : fallback;
	}

	private static string? NormalizeAdbExecutablePath(string? value)
	{
		var trimmed = value?.Trim();
		return string.IsNullOrEmpty(trimmed) ? null : trimmed;
	}

	private static string? NormalizeAdbDeviceSerial(string? value)
	{
		var trimmed = value?.Trim();
		if (string.IsNullOrEmpty(trimmed))
		{
			return null;
		}

		return trimmed.Length <= MaxAdbDeviceSerialLength && AdbDeviceSerialRegex().IsMatch(trimmed) ? trimmed : null;
	}

	private static List<RememberedUsbDevice> ParseNativeUsbDevices(string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return [];
		}

		try
		{
			var stored = JsonSerializer.Deserialize<List<StoredUsbDevice?>>(value) ?? [];
			return NormalizeNativeUsbDevices(stored.OfType<StoredUsbDevice>()
				.Where(device => device.Serial is not null)
				.Select(device => new RememberedUsbDevice(device.Serial, device.Name)));
		}
		catch (JsonException)
		{
			return [];
		}
	}

	private static List<RememberedUsbDevice> NormalizeNativeUsbDevices(IEnumerable<RememberedUsbDevice> devices)
	{
		return devices.Select(device => NormalizeUsbSerial(device.Serial) is { } serial
				? new RememberedUsbDevice(serial, NormalizeUsbDeviceName(device.Name))
				: null)
			.OfType<RememberedUsbDevice>()
			.GroupBy(device => device.Serial, StringComparer.Ordinal)
			.Select(group => group.Last())
			.TakeLast(MaxNativeUsbRememberedDevices)
			.ToList();
	}

	private static string? NormalizeUsbDeviceName(string? value)
	{
		var cleaned
			= new string((value ?? string.Empty).Where(character => !char.IsControl(character)).ToArray()).Trim();
		if (cleaned.Length == 0)
		{
			return null;
		}

		var elements = StringInfo.GetTextElementEnumerator(cleaned);
		var builder = new StringBuilder();
		for (var count = 0; count < MaxNativeUsbDeviceNameLength && elements.MoveNext(); count++)
		{
			builder.Append(elements.GetTextElement());
		}

		return builder.ToString().TrimEnd();
	}

	private sealed record StoredUsbDevice(
		[property: System.Text.Json.Serialization.JsonPropertyName("serial")]
		string Serial,
		[property: System.Text.Json.Serialization.JsonPropertyName("name")]
		string? Name);

	private static string? NormalizeUsbSerial(string? value)
	{
		var trimmed = value?.Trim();
		return !string.IsNullOrEmpty(trimmed)
			&& trimmed.Length <= MaxAdbDeviceSerialLength
			&& trimmed.All(character => character is >= '!' and <= '~')
				? trimmed
				: null;
	}

	[GeneratedRegex("^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")]
	private static partial Regex HexColorRegex();

	[GeneratedRegex(@"^[A-Za-z0-9._:\-]+$")]
	private static partial Regex AdbDeviceSerialRegex();
}
