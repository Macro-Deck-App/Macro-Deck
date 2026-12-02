namespace MacroDeck.Plugin.Protocol.Assets;

/// <summary>The kinds of binary asset a plugin can upload through <c>asset.*</c>, or the host sends through
/// <c>host.asset.*</c>.</summary>
public static class AssetKinds
{
	public const string Icon = "icon";

	public const string Artwork = "artwork";

	/// <summary>
	/// The image an <c>IIconProviderActionDefinition</c> instance supplies for a widget. Deliberately not
	/// <see cref="Icon" />: that kind is what <c>RemotePluginIntegrationRegistrar</c> watches to learn a
	/// plugin's <em>own</em> catalog icon changed, and a provider's per-widget image - which can change
	/// on every poll - has nothing to do with the plugin's own icon.
	/// </summary>
	public const string ActionIcon = "action-icon";

	/// <summary>
	/// Bytes a plugin registers as a UI resource through <c>ui</c>/<c>register-resource</c>. Limited to
	/// <see cref="UiResourceRules.RegistrableMediaTypes" /> and
	/// <see cref="Limits.ProtocolLimits.MaxUiResourceBytes" />, and held in memory only: the host never
	/// writes them to its on-disk asset cache.
	/// </summary>
	public const string UiResource = "ui-resource";

	/// <summary>
	/// A <c>.macroDeckIconPack</c> archive a development session uploads for <c>icon-packs</c>/<c>sync-bundled</c>.
	/// Held in memory only and bounded by <see cref="Limits.ProtocolLimits.MaxAssetBytes" />.
	/// </summary>
	public const string IconPack = "icon-pack";

	/// <summary>
	/// A PNG screenshot of an Android device the host sends after answering <c>adb</c>/<c>screenshot</c>. Host to
	/// plugin only, bounded by <see cref="Limits.ProtocolLimits.MaxAssetBytes" />.
	/// </summary>
	public const string AndroidScreenshot = "android-screenshot";

	/// <summary>
	/// A PNG screenshot of a Companion device the host sends after answering <c>companion-devices</c>/<c>screenshot</c>.
	/// Host to plugin only, bounded by <see cref="Limits.ProtocolLimits.MaxAssetBytes" />.
	/// </summary>
	public const string CompanionScreenshot = "companion-screenshot";

	/// <summary>
	/// Text a code input uploaded in one of the plugin's UI sessions, which the host sends after answering
	/// <c>ui</c>/<c>origin.read-upload</c>. Host to plugin only, bounded by
	/// <see cref="Limits.ProtocolLimits.MaxUiResourceBytes" />.
	/// </summary>
	public const string UiUpload = "ui-upload";

	/// <summary>
	/// A key picture the host rendered for a device session, too large to travel inline in
	/// <c>session.key-images</c> or a <c>devices</c>/<c>key-image</c> result. Host to plugin only, bounded by
	/// <see cref="Limits.ProtocolLimits.MaxAssetBytes" />.
	/// </summary>
	public const string KeyImage = "key-image";

	public static readonly IReadOnlyList<string> All =
	[
		Icon,
		Artwork,
		ActionIcon,
		UiResource,
		IconPack,
		AndroidScreenshot,
		CompanionScreenshot,
		UiUpload,
		KeyImage
	];

	private static readonly HashSet<string> _known = new(All, StringComparer.Ordinal);

	public static bool IsKnown(string? kind)
	{
		return kind is not null && _known.Contains(kind);
	}
}
