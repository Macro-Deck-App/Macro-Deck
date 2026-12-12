using System.Text.Json;

namespace MacroDeck.Plugin.Protocol.Callbacks;

/// <summary>
/// Arguments for <c>host.invoke</c> against <see cref="HostApis.Widgets" />'s <c>apply</c> operation,
/// protocol v1 shape - the shape every plugin already compiled against an earlier SDK sends today, since
/// <c>widgets/apply</c> used to serialize <c>MacroDeck.Sdk.Widgets.WidgetAppearanceRequest</c> straight
/// onto the wire with no protocol DTO of its own. <see cref="State" /> stays a plain int here rather than
/// becoming a string: <c>PluginProtocolJson.Options</c> carries no <c>JsonStringEnumConverter</c>, so an
/// int is exactly what an already-shipped plugin's <c>WidgetStateSelector</c> already serializes as, and
/// this shape exists so those bytes keep deserializing exactly as before.
/// </summary>
public sealed record WidgetsApplyArgumentsV1
{
	public required string WidgetId { get; init; }

	public required WidgetAppearancePatchDto Patch { get; init; }

	public int State { get; init; }

	/// <summary>
	/// <c>MacroDeck.Sdk.Widgets.WidgetAppearanceProperty</c> values, as plain ints for the same reason
	/// <see cref="State" /> is - see the type remarks.
	/// </summary>
	public IReadOnlyCollection<int> ClearProperties { get; init; } = [];
}

/// <summary>
/// Arguments for <c>host.invoke</c> against <see cref="HostApis.Widgets" />'s <c>apply</c> operation,
/// protocol v2 shape: stable state ids instead of the four-way <c>WidgetStateSelector</c>.
/// </summary>
public sealed record WidgetsApplyArgumentsV2
{
	public required string WidgetId { get; init; }

	public required WidgetAppearancePatchDto Patch { get; init; }

	/// <summary>Real state ids, or the <c>WidgetStates.Current</c>/<c>WidgetStates.All</c> sentinels.</summary>
	public IReadOnlyCollection<string> StateIds { get; init; } = [];

	/// <summary>See <see cref="WidgetsApplyArgumentsV1.ClearProperties" />.</summary>
	public IReadOnlyCollection<int> ClearProperties { get; init; } = [];
}

/// <summary>
/// Arguments for <c>host.invoke</c> against <see cref="HostApis.Widgets" />'s <c>invalidate-icon</c>
/// operation. <see cref="ActionId" /> is the action's declared local id, not a configured instance - the
/// host qualifies it with the calling connection's plugin id, which is also the trust boundary.
/// </summary>
public sealed record WidgetsInvalidateIconArguments
{
	public required string ActionId { get; init; }
}

/// <summary>Wire mirror of <c>MacroDeck.Sdk.Widgets.WidgetAppearancePatch</c> - every property is
/// nullable with the same "leave as it is" meaning; see the SDK type's own remarks.</summary>
public sealed record WidgetAppearancePatchDto
{
	public string? Label { get; init; }

	public string? BackgroundColor { get; init; }

	public string? LabelColor { get; init; }

	public string? IconId { get; init; }

	public string? IconFit { get; init; }

	public double? IconZoom { get; init; }

	public double? IconOffsetX { get; init; }

	public double? IconOffsetY { get; init; }

	public double? IconOpacity { get; init; }

	public string? IconColor { get; init; }

	public string? FontFaceId { get; init; }

	public double? FontSize { get; init; }

	public string? TextAlign { get; init; }

	public string? LabelPosition { get; init; }

	public string? BorderStyle { get; init; }

	public string? BorderColor { get; init; }

	/// <summary>Optional and additive: a host that predates it ignores the field.</summary>
	public string? AccentColor { get; init; }

	/// <summary>Optional and additive: a host that predates it ignores the field.</summary>
	public string? IconAppearance { get; init; }

	/// <summary>Optional and additive: a host that predates it ignores the field and changes the primary
	/// label. See the SDK's <c>WidgetAppearancePatch.LabelNumber</c>.</summary>
	public int? LabelNumber { get; init; }

	/// <summary>Optional and additive, like every SecondaryIcon field below: a host that predates them
	/// ignores them. See the SDK's <c>WidgetAppearancePatch.SecondaryIconId</c>.</summary>
	public string? SecondaryIconId { get; init; }

	public string? SecondaryIconFit { get; init; }

	public double? SecondaryIconZoom { get; init; }

	public double? SecondaryIconOffsetX { get; init; }

	public double? SecondaryIconOffsetY { get; init; }

	public double? SecondaryIconOpacity { get; init; }

	public string? SecondaryIconColor { get; init; }

	public string? SecondaryIconPlacement { get; init; }

	public string? SecondaryIconAppearance { get; init; }
}

/// <summary>
/// One entry of the <c>host.state</c> push for <see cref="HostApis.Widgets" />, protocol v1 shape:
/// <see cref="HasOnOffStates" /> instead of a state list - see
/// <c>MacroDeckHost.Plugins.Capabilities.Callbacks.WidgetStateWireCompatibility</c> for how the host
/// derives it from the widget's real state list.
/// </summary>
public sealed record WidgetTargetInfoDtoV1
{
	public required string Id { get; init; }

	public required string Label { get; init; }

	public required string Location { get; init; }

	public required string Type { get; init; }

	public bool HasOnOffStates { get; init; }

	/// <summary>See <see cref="WidgetsApplyArgumentsV1.ClearProperties" /> for why this is <c>int</c>, not the SDK enum.</summary>
	public IReadOnlyCollection<int> AppearanceProperties { get; init; } = [];
}

/// <summary>
/// One entry of the <c>host.state</c> push for <see cref="HostApis.Widgets" />, protocol v2 shape: the
/// full state list and the id of whichever one is current, instead of the collapsed on/off flag.
/// </summary>
public sealed record WidgetTargetInfoDtoV2
{
	public required string Id { get; init; }

	public required string Label { get; init; }

	public required string Location { get; init; }

	public required string Type { get; init; }

	public IReadOnlyList<WidgetStateInfoDto> States { get; init; } = [];

	public string? CurrentStateId { get; init; }

	/// <summary>See <see cref="WidgetsApplyArgumentsV1.ClearProperties" /> for why this is <c>int</c>, not the SDK enum.</summary>
	public IReadOnlyCollection<int> AppearanceProperties { get; init; } = [];
}

/// <summary>Wire mirror of <c>MacroDeck.Sdk.Widgets.WidgetStateInfo</c>.</summary>
public sealed record WidgetStateInfoDto
{
	public required string Id { get; init; }

	public required string Label { get; init; }
}

/// <summary>Arguments for <c>get-data</c> on <see cref="HostApis.Widgets" />.</summary>
public sealed record WidgetsGetDataArguments
{
	public required string WidgetId { get; init; }
}

/// <summary>Arguments for <c>set-data</c> on <see cref="HostApis.Widgets" />. <see cref="Data" /> replaces the
/// widget's stored data as a whole; it must be a JSON object of at most
/// <see cref="Limits.ProtocolLimits.MaxWidgetDataBytes" /> bytes.</summary>
public sealed record WidgetsSetDataArguments
{
	public required string WidgetId { get; init; }

	public required JsonElement Data { get; init; }
}

/// <summary>Result of <c>get-data</c>: the stored data of a widget whose type the calling plugin
/// registered. Any other widget answers no result.</summary>
public sealed record WidgetDataDto
{
	public required string WidgetId { get; init; }

	public required string WidgetTypeId { get; init; }

	/// <summary>The stored data, always a JSON object.</summary>
	public required JsonElement Data { get; init; }

	/// <summary>Optional and additive: where the widget is placed. A host that predates it leaves it out,
	/// and a plugin that predates it ignores it.</summary>
	public WidgetGridPlacementDto? Placement { get; init; }
}

/// <summary>Result of <c>list-owned</c>: the stored widgets whose types the calling plugin registered. Widgets
/// of other plugins, built-in widgets and widgets in a virtual profile are never listed.</summary>
public sealed record WidgetsListOwnedResult
{
	public required IReadOnlyList<OwnedWidgetDto> Widgets { get; init; }

	/// <summary>Set when the list stopped at <see cref="Limits.ProtocolLimits.MaxOwnedWidgetListBytes" /> and
	/// leaves widgets out.</summary>
	public bool Truncated { get; init; }
}

/// <summary>One entry of <see cref="WidgetsListOwnedResult" />.</summary>
public sealed record OwnedWidgetDto
{
	public required string WidgetId { get; init; }

	public required string WidgetTypeId { get; init; }
}

/// <summary>Wire mirror of <c>MacroDeck.Sdk.Widgets.WidgetGridPlacement</c>, in <see cref="WidgetDataDto" />.</summary>
public sealed record WidgetGridPlacementDto
{
	public required string ProfileId { get; init; }

	public required string FolderId { get; init; }

	public required int Column { get; init; }

	public required int Row { get; init; }

	public required int ColumnSpan { get; init; }

	public required int RowSpan { get; init; }

	public required int FolderColumns { get; init; }

	public required int FolderRows { get; init; }

	public bool IsPinned { get; init; }
}
