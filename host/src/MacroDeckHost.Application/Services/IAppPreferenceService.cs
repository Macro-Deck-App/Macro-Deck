using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Application.Logging;
using MacroDeckHost.Application.Network.Tls;
using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Application.Services;

public record AppearanceSettings(
	string ThemeMode,
	string AccentColor,
	string FontFamily = "",
	string? AccentColorSource = null,
	string FontFamilyOverride = "",
	ResolvedTheme? Theme = null);

public record LoggingSettings(LogEntryLevel MinimumLevel, LogEntryLevel DefaultMinimumLevel);

public record NetworkSettings(
	int PublicPort,
	int DefaultPublicPort,
	int ActivePublicPort,
	bool OverriddenByEnvironment,
	bool ConfiguredPortIgnored,
	bool PublicListenerUnavailable,
	bool TlsEnabled,
	PublicTlsMode TlsMode,
	int TlsHttpsPort,
	int DefaultTlsHttpsPort,
	bool ActiveTlsEnabled,
	PublicTlsMode ActiveTlsMode,
	int? ActiveTlsHttpsPort,
	PublicTlsFailure TlsFailure,
	PublicTlsRejection TlsRejection,
	bool TlsCertificateConfigured,
	PublicTlsCertificateSource? TlsCertificateSource,
	string? TlsCertificateSubject,
	string? TlsCertificateFingerprint,
	DateTimeOffset? TlsCertificateNotBefore,
	DateTimeOffset? TlsCertificateNotAfter,
	bool TlsCertificateExpired,
	bool TlsCertificateNotYetValid,
	string? ActiveTlsCertificateFingerprint,
	bool TlsCertificateIssuedByAuthority,
	bool TlsAuthorityConfigured,
	string? TlsAuthoritySubject,
	string? TlsAuthorityFingerprint,
	DateTimeOffset? TlsAuthorityNotBefore,
	DateTimeOffset? TlsAuthorityNotAfter,
	bool DiscoveryEnabled,
	bool ReverseProxyTrusted);

public record AdbSettings(
	bool Enabled,
	string? ExecutablePath,
	bool UsbConnectionsEnabled,
	string? DefaultDeviceSerial,
	bool StopServerOnExit = false,
	bool AllowPlugins = true);

public record RememberedUsbDevice(string Serial, string? Name);

public record NativeUsbSettings(bool Enabled, IReadOnlyList<RememberedUsbDevice> RememberedDevices)
{
	public IReadOnlyList<string> RememberedSerials => RememberedDevices.Select(device => device.Serial).ToList();
}

public record DeveloperSettings(bool Enabled);

public record LockScreenSettings(bool Enabled);

public record OnboardingSettings(bool Pending);

public record BackupSettings(
	string ScheduleFrequency,
	string ScheduleTimeOfDay,
	DayOfWeek ScheduleDayOfWeek,
	int ScheduleDayOfMonth,
	string RetentionPolicy,
	int RetentionKeepLatest,
	bool BeforeHostUpdate,
	bool BeforePluginUpdate);

public record ExtensionSettings(
	bool StoreEnabled,
	bool CheckForUpdates,
	bool NotifyOnUpdates,
	int RefreshIntervalMinutes,
	bool AutoUpdate = false,
	bool AskForRatings = true);

/// <param name="Culture">The culture in effect - either the stored choice, or the operating system's.</param>
/// <param name="FollowSystem">
/// True while no language has been chosen, so <paramref name="Culture" /> tracks the operating system
/// and will keep tracking it if that changes. A client shows this as its own "System" entry rather than
/// as the culture it currently resolves to.
/// </param>
public record LocalizationSettings(string Culture, bool FollowSystem = false);

public interface IAppPreferenceService
{
	Task<AppearanceSettings> GetAppearance();

	// A null fontFamily keeps the stored one: older clients update only theme and accent.
	Task<AppearanceSettings> SetAppearance(string? themeMode, string? accentColor, string? fontFamily = null);

	Task<AppearanceSettings> SetTheme(string themeId);

	Task<Guid> GetInstallationId();

	Task<byte[]> GetAdbDeviceIdKey();

	Task<LoggingSettings> GetLogging();

	Task<LoggingSettings> SetLogging(LogEntryLevel? minimumLevel);

	Task<NetworkSettings> GetNetwork();

	// Unlike the TLS parameters, a null discoveryEnabled or reverseProxyTrusted keeps the stored value, so a
	// caller that only changes the port or TLS never switches either on or off as a side effect.
	Task<NetworkSettings> SetNetwork(
		int? publicPort,
		bool? tlsEnabled = null,
		string? tlsMode = null,
		int? tlsHttpsPort = null,
		bool? discoveryEnabled = null,
		bool? reverseProxyTrusted = null);

	Task<AdbSettings> GetAdb();

	// allowPlugins is not nullable: a null would land on the default, which silently re-grants plugin access.
	Task<AdbSettings> SetAdb(
		bool? enabled,
		string? executablePath,
		bool? usbConnectionsEnabled,
		string? defaultDeviceSerial,
		bool? stopServerOnExit,
		bool allowPlugins);

	Task<NativeUsbSettings> GetNativeUsb();

	Task<NativeUsbSettings> SetNativeUsb(bool? enabled, IReadOnlyList<RememberedUsbDevice>? rememberedDevices);

	Task<DeveloperSettings> GetDeveloper();

	Task<DeveloperSettings> SetDeveloper(bool? enabled);

	Task<OnboardingSettings> GetOnboarding();

	Task<OnboardingSettings> SetOnboarding(bool? pending);

	Task<LockScreenSettings> GetLockScreen();

	Task<LockScreenSettings> SetLockScreen(bool? enabled);

	Task<BackupSettings> GetBackups();

	Task<BackupSettings> SetBackups(
		string? scheduleFrequency,
		string? scheduleTimeOfDay,
		string? scheduleDayOfWeek,
		int? scheduleDayOfMonth,
		string? retentionPolicy,
		int? retentionKeepLatest,
		bool? beforeHostUpdate,
		bool? beforePluginUpdate);

	Task<DateTimeOffset?> GetBackupScheduleLastRun();

	Task SetBackupScheduleLastRun(DateTimeOffset value);
	Task<ExtensionSettings> GetExtensions();

	Task<ExtensionSettings> SetExtensions(
		bool? storeEnabled,
		bool? checkForUpdates,
		bool? notifyOnUpdates,
		int? refreshIntervalMinutes,
		bool? autoUpdate = null,
		bool? askForRatings = null);

	Task<LocalizationSettings> GetLocalization();

	/// <summary>
	/// Stores the chosen language, or - for a null or blank <paramref name="culture" /> - clears the
	/// choice so the operating system's language applies again.
	/// </summary>
	Task<LocalizationSettings> SetLocalization(string? culture);

	Task<string> GetTimeFormat();

	Task<string> SetTimeFormat(string? timeFormat);
}
