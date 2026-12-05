using MacroDeck.Plugin.Protocol.Callbacks;

namespace MacroDeck.Plugin.Packaging.Manifest;

/// <summary>
/// The permission vocabulary a manifest may declare.
/// <para>
/// <b>The host enforces only <see cref="HostAdb" />, <see cref="HostCompanionDevices" />,
/// <see cref="HostDesktopNotifications" /> and <see cref="HostBrowser" />.</b> An installed plugin reaches the
/// <c>adb</c> host api only when its manifest declares <see cref="HostAdb" /> (ADR 0092), the
/// <c>companion-devices</c> host api only when it declares <see cref="HostCompanionDevices" /> (ADR 0110), the
/// <c>desktop-notifications</c> host api only when it declares <see cref="HostDesktopNotifications" />, and the
/// <c>browser</c> host api only when it declares <see cref="HostBrowser" /> (ADR 0116). Every other permission
/// is parsed, shape-validated, persisted and exposed so an artifact can disclose what it intends to reach, and
/// so a consent surface has something to render, but is not enforced: every plugin that predates them declares
/// none, so default-deny would break shipped behaviour.
/// </para>
/// <para>
/// The <c>host:</c> entries mirror <see cref="HostApis"/> one for one, so the vocabulary cannot drift
/// away from the callback surface it describes.
/// </para>
/// </summary>
public static class PluginPermissions
{
	public const string HostVariables = "host:variables";

	public const string HostUserVariables = "host:user-variables";

	public const string HostConfig = "host:config";

	public const string HostDeck = "host:deck";

	public const string HostScripts = "host:scripts";

	public const string HostWidgets = "host:widgets";

	public const string HostNotifications = "host:notifications";

	public const string HostActionInteractions = "host:action-interactions";

	public const string HostDevices = "host:devices";

	public const string HostVariableValues = "host:variable-values";

	public const string HostLayouts = "host:layouts";

	public const string HostFolderViews = "host:folder-views";

	public const string HostWidgetTypes = "host:widget-types";

	public const string HostEventBindings = "host:event-bindings";
	public const string HostScreenSavers = "host:screensavers";

	/// <summary>Enforced: required for an installed plugin to use the <c>adb</c> host api.</summary>
	public const string HostAdb = "host:adb";

	public const string HostMessaging = "host:messaging";

	public const string HostVideoStreams = "host:video-streams";

	/// <summary>Enforced: required for an installed plugin to use the <c>companion-devices</c> host api.</summary>
	public const string HostCompanionDevices = "host:companion-devices";

	/// <summary>Enforced: required for an installed plugin to use the <c>desktop-notifications</c> host api.</summary>
	public const string HostDesktopNotifications = "host:desktop-notifications";

	/// <summary>Enforced: required for an installed plugin to use the <c>browser</c> host api, which opens web
	/// pages on the computer Macro Deck runs on.</summary>
	public const string HostBrowser = "host:browser";

	public const string EventsPublish = "events:publish";

	public const string AssetsUpload = "assets:upload";

	public const string NetOutbound = "net:outbound";

	public const string FileSystemUserFiles = "fs:user-files";

	public const string ProcessSpawn = "process:spawn";

	public const string DeviceUsb = "device:usb";

	public static readonly IReadOnlyList<string> All =
	[
		HostVariables, HostUserVariables, HostConfig, HostDeck, HostScripts, HostWidgets,
		HostNotifications, HostActionInteractions, HostDevices, HostVariableValues, HostLayouts,
		HostFolderViews, HostWidgetTypes, HostEventBindings, HostScreenSavers, HostAdb, HostMessaging, HostVideoStreams,
		HostCompanionDevices, HostDesktopNotifications, EventsPublish, AssetsUpload, NetOutbound, FileSystemUserFiles,
		ProcessSpawn, DeviceUsb, HostBrowser
	];

	private static readonly HashSet<string> _known = new(All, StringComparer.Ordinal);

	/// <summary>An unknown permission is reported, never fatal - the same forward-compatibility stance
	/// <see cref="HostApis.IsKnown"/> takes.</summary>
	public static bool IsKnown(string? permission)
	{
		return permission is not null && _known.Contains(permission);
	}

	/// <summary>The permission covering a given <see cref="HostApis"/> value, so the mapping lives in one
	/// place when enforcement lands.</summary>
	public static string ForHostApi(string hostApi)
	{
		return "host:" + hostApi;
	}
}
