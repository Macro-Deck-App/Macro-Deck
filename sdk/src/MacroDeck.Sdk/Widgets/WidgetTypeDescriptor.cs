using MacroDeck.Localization;

namespace MacroDeck.Sdk.Widgets;

/// <summary>
/// One widget type a provider offers: the entry the widget picker shows, not the widget itself. A widget of
/// this type is drawn by the provider's <see cref="Ui.IUiProvider" /> when Macro Deck opens a <c>widget</c>
/// surface for it, previewed through a <c>preview</c> surface, and configured through a <c>config</c>
/// surface whose entry point is <c>widget-config</c>.
/// </summary>
/// <param name="Id">
/// Provider-local id, stable across restarts and unique within the provider. Macro Deck qualifies it with
/// the owning provider - <c>your.plugin.id::gauge</c> - and that qualified form is what a widget stores as
/// its type. Must be non-empty. <b>It must stay stable across releases:</b> every widget already placed on a
/// deck names it, and changing it strands all of them.
/// </param>
/// <param name="Name">The type's name as the picker shows it, in the reader's own language.</param>
/// <param name="Description">One sentence under the name in the picker. Absent means none.</param>
/// <param name="DefaultData">
/// The stored configuration a newly added widget of this type starts with, as a JSON object. Absent is read
/// as <c>{}</c>. This is what the picker hands the host when a user adds the widget, so a type that needs
/// non-empty data to draw anything at all should supply it here rather than defending against <c>{}</c> in
/// every session.
/// </param>
/// <param name="DataSchema">
/// A JSON Schema for the widget's stored data. Macro Deck validates every save against it, so a
/// configuration tree cannot write a shape the provider will not be able to read back. Optional for a type
/// whose data is fixed, but <b>required when <paramref name="HasConfiguration" /> is true</b> - a
/// configuration surface writing into an unvalidated payload is precisely how a widget's data becomes
/// unreadable with nothing reporting an error.
/// </param>
/// <param name="HasConfiguration">
/// Whether the provider serves a <c>widget-config</c> configuration surface for this type. False means the
/// widget is not user-configurable and Macro Deck offers no editor for it.
/// </param>
/// <param name="Metadata">Provider-defined metadata. Opaque to Macro Deck.</param>
public sealed record WidgetTypeDescriptor(
	string Id,
	LocalizedText Name,
	LocalizedText? Description = null,
	string? DefaultData = null,
	string? DataSchema = null,
	bool HasConfiguration = false,
	IReadOnlyDictionary<string, string>? Metadata = null)
{
	/// <summary>
	/// Whether Macro Deck runs a widget's own action flows when its tile is pressed, as it does for its
	/// built-in widgets. Default false: a press runs nothing on the host apart from
	/// <see cref="DefaultShortPressAction" />, and the tile only reacts to the events its tree declares.
	/// </summary>
	/// <remarks>
	/// <para>
	/// When true, a short press, long press, double tap, touch start or touch end that the widget's tree does
	/// not claim runs the flow for that trigger from the top-level <c>flows</c> key of the widget's stored
	/// data - the key a <c>UiActionsListEditor</c> bound to <c>flows</c> writes. A press the tree claims still
	/// goes to the tree and runs no flow. <see cref="DataSchema" /> has to allow <c>flows</c>, or no flow can
	/// be saved.
	/// </para>
	/// <para>
	/// A hardware deck never produces a double tap for a widget of a provider's type, so a Double Tap flow
	/// runs only from the desktop app and the web client. A Macro Deck release older than this flag ignores
	/// it, and presses of the widget run nothing there.
	/// </para>
	/// </remarks>
	public bool SupportsFlows { get; init; }

	/// <summary>
	/// The action Macro Deck runs when a widget of this type is short-pressed and has no Short Press action of
	/// the user's own. Absent means none.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A Short Press action the user configured always wins. The default runs only when the widget's Short
	/// Press flow is missing, empty or has every action disabled, or when <see cref="SupportsFlows" /> is false.
	/// A press the widget's tree claims goes to the tree and never runs the default.
	/// </para>
	/// <para>
	/// The action runs like one from the widget's own flow: <c>ActionExecutionContext.OwnerWidgetId</c> names
	/// the pressed widget and <c>OriginClientId</c> the client that pressed it, so a default can open a modal
	/// there. A press on a hardware deck runs the default as well, and such a deck is offered a press for the
	/// widget even without a flow; it has no screen for a modal, so <c>OriginClientId</c> names the device and
	/// a modal opened for it is shown nowhere. Nothing runs while the provider is disabled or does not declare
	/// the action. A Macro Deck release older than this property ignores it.
	/// </para>
	/// </remarks>
	public WidgetDefaultAction? DefaultShortPressAction { get; init; }

	/// <summary>
	/// The standard appearance properties a widget of this type draws from its stored data, beyond
	/// <see cref="WidgetAppearanceProperty.Border" /> and <see cref="WidgetAppearanceProperty.BorderColor" />,
	/// which every type has because Macro Deck draws the border itself. Absent or empty means border only.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Macro Deck's widget appearance actions (Set Background Color, Set Label, Set Label Color, Set Label
	/// Font, Set Accent Color, Set Icon Color) accept a widget of this type for each listed property and write
	/// the value to the documented data key named in <c>MacroDeck.Ui.Config.UiWidgetAppearanceKeys</c>. The
	/// widget's session is then reopened with the new data, and the provider draws the value itself;
	/// <c>UiWidgetAppearance.Read</c> reads them all.
	/// </para>
	/// <para>
	/// Only <see cref="WidgetAppearanceProperty.BackgroundColor" />, <see cref="WidgetAppearanceProperty.Label" />,
	/// <see cref="WidgetAppearanceProperty.LabelColor" />, <see cref="WidgetAppearanceProperty.Font" />,
	/// <see cref="WidgetAppearanceProperty.AccentColor" /> and <see cref="WidgetAppearanceProperty.IconColor" />
	/// are honoured; any other value is ignored. A listed property is offered for a widget only if
	/// <see cref="DataSchema" /> accepts a plain sample value under its keys, so the schema has to allow the
	/// keys without narrow patterns, enums or ranges. A Macro Deck release older than this property ignores it
	/// and offers border only, and one older than <see cref="WidgetAppearanceProperty.IconColor" /> for a
	/// provider's type ignores that value.
	/// </para>
	/// </remarks>
	public IReadOnlyList<WidgetAppearanceProperty>? AppearanceProperties { get; init; }

	/// <summary>
	/// Whether the provider serves a setup surface Macro Deck offers when a user adds a widget of this type, so
	/// the widget starts out configured instead of from <see cref="DefaultData" /> alone. Default false.
	/// </summary>
	/// <remarks>
	/// <para>
	/// When true, Macro Deck opens a <c>config</c> surface with the entry point <c>widget-setup</c> against the
	/// provider's <see cref="Ui.IUiProvider" /> right after the user picks the type, before the widget exists.
	/// The surface carries the type in <c>widgetType</c> and <see cref="DefaultData" /> in <c>widgetData</c>,
	/// and no widget id, size or placement. The tree is a <c>UiWidgetConfiguration</c> whose
	/// <c>Properties</c> region holds the inputs; each input writes the data key named by its own key, as on
	/// the <c>widget-config</c> surface. When the user adds the widget, what the inputs hold is written over
	/// <see cref="DefaultData" /> and the widget is created with the result.
	/// </para>
	/// <para>
	/// The setup is always optional. The user can skip it, which adds the widget with
	/// <see cref="DefaultData" />, or cancel, which adds nothing. A widget added any other way (pasted,
	/// imported, created by a tool or by a Macro Deck release older than this property) never sees it, so the
	/// widget has to work from <see cref="DefaultData" /> alone. Requires <see cref="DataSchema" />, like
	/// <see cref="HasConfiguration" />, which it does not imply.
	/// </para>
	/// </remarks>
	public bool HasSetup { get; init; }

	/// <summary>
	/// What another integration has to provide before Macro Deck offers this type in the widget picker. At
	/// least one entry has to be met. Absent or empty means the type is always offered.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Use it for a type that shows data only a provider of some capability supplies, so the picker does not
	/// offer a widget that can never show anything. A requirement is met while an enabled integration that
	/// provides it is registered, also while that integration's plugin is not connected. Macro Deck checks
	/// again whenever an integration is installed, enabled, disabled or removed, or changes what it provides.
	/// </para>
	/// <para>
	/// While no entry is met, the type is left out of the widget picker and the widget type list, and a widget
	/// of this type already on a deck shows that its provider is unavailable. Its stored data stays as it is,
	/// and the widget draws again once a requirement is met. The type stays registered the whole time, and its
	/// <see cref="DataSchema" /> keeps validating saves. A Macro Deck release older than this property ignores
	/// it and always offers the type.
	/// </para>
	/// </remarks>
	public IReadOnlyList<WidgetTypeRequirement>? RequiresAnyOf { get; init; }
}
