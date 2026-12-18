namespace MacroDeck.Plugin.Protocol.Handshake;

/// <summary>The twenty-four capability kinds a plugin can declare.</summary>
public static class CapabilityKinds
{
	public const string Actions = "actions";

	public const string Events = "events";

	public const string Variables = "variables";

	public const string Icons = "icons";

	public const string ConfigFlow = "config-flow";

	public const string MusicPlayer = "music-player";

	public const string Weather = "weather";

	public const string VirtualProfiles = "virtual-profiles";

	public const string Issues = "issues";

	public const string Ui = "ui";

	public const string Localization = "localization";

	public const string DeviceProvider = "device-provider";

	public const string LayoutProvider = "layout-provider";

	public const string FolderViewProvider = "folder-view-provider";

	/// <summary>Takes this plugin's own actions and settings over from another application (issue #365).</summary>
	public const string Migration = "migration";

	/// <summary>Offers deck widget types of this plugin's own (issue #843).</summary>
	public const string WidgetTypeProvider = "widget-type-provider";

	/// <summary>Offers screensavers a device shows after sitting idle.</summary>
	public const string ScreenSaverProvider = "screensaver-provider";

	/// <summary>
	/// Receives events, commands and requests other plugins and integrations address to a topic this
	/// plugin subscribed to or handles. Declared at <see cref="Capabilities.ProviderCapabilityId.LocalId" />.
	/// </summary>
	public const string Messaging = "messaging";

	/// <summary>
	/// Offers live video streams a consumer can open a session for. Declared at
	/// <see cref="Capabilities.ProviderCapabilityId.LocalId" />.
	/// </summary>
	public const string VideoStreamProvider = "video-stream-provider";

	/// <summary>
	/// Reads calendar accounts, calendars and events. Declared at
	/// <see cref="Capabilities.ProviderCapabilityId.LocalId" />.
	/// </summary>
	public const string Calendar = "calendar";

	/// <summary>
	/// Takes part in how the host stores this plugin's configuration entries: prepares an entry before it is
	/// stored, reports each entry's status and applies a stored change. Declared at
	/// <see cref="Capabilities.ProviderCapabilityId.LocalId" />.
	/// </summary>
	public const string ConfigEntries = "config-entries";

	/// <summary>
	/// Publishes battery levels of devices through the <c>batteries</c> host api. Declared at
	/// <see cref="Capabilities.ProviderCapabilityId.LocalId" />.
	/// </summary>
	public const string BatteryProvider = "battery-provider";

	/// <summary>
	/// Reads email inboxes: their status, counts and newest messages. Declared at
	/// <see cref="Capabilities.ProviderCapabilityId.LocalId" />.
	/// </summary>
	public const string EmailInbox = "email-inbox";

	/// <summary>
	/// Asks the host to keep one configuration entry of this plugin per Companion device. Purely declarative:
	/// its only operation is <c>describe</c>, answered without data. Declared at
	/// <see cref="Capabilities.ProviderCapabilityId.LocalId" />.
	/// </summary>
	public const string CompanionDeviceEntries = "companion-device-entries";

	/// <summary>
	/// Reports AI agent sessions, the requests agents ask the user, and usage, each of them optional.
	/// Declared at <see cref="Capabilities.ProviderCapabilityId.LocalId" />.
	/// </summary>
	public const string AiAgentProvider = "ai-agent-provider";

	public static readonly IReadOnlyList<string> All =
	[
		Actions, Events, Variables, Icons, ConfigFlow, MusicPlayer, Weather, VirtualProfiles, Issues, Ui,
		Localization, DeviceProvider, LayoutProvider, FolderViewProvider, Migration, WidgetTypeProvider,
		ScreenSaverProvider, Messaging, VideoStreamProvider, Calendar, ConfigEntries, BatteryProvider,
		EmailInbox, CompanionDeviceEntries, AiAgentProvider
	];

	private static readonly HashSet<string> _known = new(All, StringComparer.Ordinal);

	public static bool IsKnown(string? kind)
	{
		return kind is not null && _known.Contains(kind);
	}
}
