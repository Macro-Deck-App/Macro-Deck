namespace MacroDeck.Sdk.Devices;

/// <summary>
/// A widget's resolved appearance as it should render on a device. Field names mirror
/// <see cref="MacroDeck.Sdk.Widgets.WidgetAppearancePatch" /> where they overlap, so the two read
/// consistently; unlike a patch, every value here is already resolved rather than a partial change.
/// </summary>
public sealed record DeviceSurfaceAppearance
{
	/// <summary>The widget's label, already resolved - variables and templates expanded - and localized
	/// in the host's active language. A provider renders it as-is.</summary>
	public string? Label { get; init; }

	public string? LabelColor { get; init; }

	public string? BackgroundColor { get; init; }

	/// <summary>
	/// A GUID that <see cref="IDeviceSession.GetIconAsync" /> serves, never a provider reference, so a
	/// provider may parse it as one. For an icon with appearances it is the id of the appearance chosen
	/// for this device, which can differ from the icon id stored on the widget. When the currently
	/// rendered icon instead comes from an action icon provider, this is null and
	/// <see cref="HasProviderIcon" /> is true.
	/// </summary>
	public string? IconId { get; init; }

	/// <summary>
	/// The content identity of the currently rendered icon: it changes whenever the image is replaced,
	/// while <see cref="IconId" /> (or the lack of one) stays the same. A provider that caches icon bytes
	/// must key its cache on this as well as on <see cref="IconId" />, and re-fetch when it changes -
	/// re-rendering an icon under the same id is otherwise indistinguishable from no change at all. Set
	/// exactly when there is an image to identify - alongside <see cref="IconId" /> for an icon-pack icon,
	/// alongside <see cref="HasProviderIcon" /> for a provider-owned one, and null for neither - so either
	/// kind of caching provider has exactly one key to watch. Not the same string as
	/// <see cref="DeviceIconImage.ETag" />, which additionally identifies the requested size.
	/// </summary>
	public string? IconVersion { get; init; }

	/// <summary>
	/// True when the currently rendered icon comes from an action icon provider rather than the icon
	/// pack, in which case <see cref="IconId" /> is null - see its remarks. A provider-aware plugin fetches
	/// the bytes through the <c>devices</c> capability's <c>widget-icon</c> operation
	/// (<see cref="IDeviceSession.GetWidgetIconAsync" /> in-process), addressed by the owning widget's own
	/// id rather than by an icon id. A plugin built against an older SDK does not know this field exists
	/// and renders label and colour only, exactly as it would for an icon-less widget.
	/// </summary>
	public bool HasProviderIcon { get; init; }

	public string? IconFit { get; init; }

	public double? IconZoom { get; init; }

	public double? IconOffsetX { get; init; }

	public double? IconOffsetY { get; init; }

	public int? FontSize { get; init; }

	public string? TextAlign { get; init; }

	public string? LabelPosition { get; init; }

	/// <summary>
	/// Where the primary label sits across the button's content box, in percent: <c>0</c> is flush left,
	/// <c>50</c> centred and <c>100</c> flush right. Null when the widget stores no free position; the
	/// label then sits where <see cref="TextAlign" /> says. When it is set, <see cref="TextAlign" /> names
	/// the third of the box it falls in, which is what a provider built against an older SDK draws.
	/// </summary>
	public double? LabelX { get; init; }

	/// <summary>The same down the content box, <c>0</c> flush top and <c>100</c> flush bottom, with
	/// <see cref="LabelPosition" /> as its three-step counterpart.</summary>
	public double? LabelY { get; init; }

	/// <summary>
	/// The labels an Action Button shows besides <see cref="Label" />, in drawing order: at most three,
	/// and empty for every other widget and for a button that has none. A provider built against an older
	/// SDK does not know this field and draws the primary label only.
	/// </summary>
	public IReadOnlyList<DeviceSurfaceLabel> ExtraLabels { get; init; } = [];

	/// <summary>
	/// The id of an Action Button's second icon, served by <see cref="IDeviceSession.GetIconAsync" /> like
	/// <see cref="IconId" />, or null when the button shows none. The second icon is drawn in front of or
	/// behind the first one as <see cref="SecondaryIconPlacement" /> says, framed by the SecondaryIcon
	/// properties below, and never comes from an action icon provider. A provider built against an older
	/// SDK does not know these fields and draws the first icon only.
	/// </summary>
	public string? SecondaryIconId { get; init; }

	/// <summary>The second icon's content identity, with the same meaning and caching rule as
	/// <see cref="IconVersion" />. Set exactly when <see cref="SecondaryIconId" /> is.</summary>
	public string? SecondaryIconVersion { get; init; }

	public string? SecondaryIconFit { get; init; }

	public double? SecondaryIconZoom { get; init; }

	public double? SecondaryIconOffsetX { get; init; }

	public double? SecondaryIconOffsetY { get; init; }

	/// <summary>The second icon's opacity in percent; null draws it fully opaque.</summary>
	public double? SecondaryIconOpacity { get; init; }

	/// <summary><c>front</c> or <c>behind</c>: whether the second icon is drawn over the first one or under
	/// it. Set exactly when <see cref="SecondaryIconId" /> is.</summary>
	public string? SecondaryIconPlacement { get; init; }

	/// <summary>Forward-compatible escape hatch for appearance data not yet promoted to a named property.</summary>
	public IReadOnlyDictionary<string, string> Extra { get; init; }
		= new Dictionary<string, string>(StringComparer.Ordinal);
}
