namespace MacroDeck.Sdk.Widgets;

/// <summary>
/// One property of a <see cref="WidgetAppearancePatch" /> that can be cleared independently of the
/// rest of it - see <see cref="WidgetAppearanceRequest.ClearProperties" />. An action whose control
/// offers "reset to default" alongside "set a value" reports the property here instead of writing a
/// value the host would have to invent.
///
/// Values are persisted and exchanged through the SDK, so they are explicitly assigned and new
/// entries must be appended. The original BackgroundColor value is retained for binary consumers.
/// </summary>
public enum WidgetAppearanceProperty
{
	BackgroundColor = 0,
	Label = 1,
	LabelColor = 2,
	Icon = 3,
	Font = 4,
	Border = 5,
	BorderColor = 6,

	/// <summary>
	/// How the icon is framed - fit mode, zoom, position and opacity. One property rather than five,
	/// because a widget type either renders a framed icon or none of it, and clearing it means
	/// "back to the defaults" for the whole framing.
	/// </summary>
	IconDisplay = 7,

	/// <summary>
	/// The highlight colour of a Slider or History Graph - see <see cref="WidgetAppearancePatch.AccentColor" />.
	/// Clearing it returns the widget to the reader's theme accent. It has no visible effect while the
	/// widget's colour thresholds are on.
	/// </summary>
	AccentColor = 8,

	/// <summary>
	/// The colour an action button draws its icon in - see <see cref="WidgetAppearancePatch.IconColor" />.
	/// Clearing it returns the icon to its own colours. A provider's widget type that lists it in
	/// <see cref="WidgetTypeDescriptor.AppearanceProperties" /> gets the value under its <c>iconColor</c> data
	/// key and draws it itself.
	/// </summary>
	IconColor = 9,

	/// <summary>
	/// Which appearance of the icon is shown - see <see cref="WidgetAppearancePatch.IconAppearance" />.
	/// Clearing it returns the icon to automatic selection.
	/// </summary>
	IconAppearance = 10,

	/// <summary>
	/// An action button's second icon - see <see cref="WidgetAppearancePatch.SecondaryIconId" />. Clearing it
	/// removes the second icon. A provider's widget type never receives it.
	/// </summary>
	SecondaryIcon = 11,

	/// <summary>
	/// How an action button's second icon is framed and layered - fit mode, zoom, position, opacity and
	/// <see cref="WidgetAppearancePatch.SecondaryIconPlacement" />. Clearing it returns all of them to their
	/// defaults. A provider's widget type never receives it.
	/// </summary>
	SecondaryIconDisplay = 12,

	/// <summary>
	/// The colour an action button draws its second icon in - see
	/// <see cref="WidgetAppearancePatch.SecondaryIconColor" />. Clearing it returns the icon to its own
	/// colours. A provider's widget type never receives it.
	/// </summary>
	SecondaryIconColor = 13,

	/// <summary>
	/// Which appearance of an action button's second icon is shown - see
	/// <see cref="WidgetAppearancePatch.SecondaryIconAppearance" />. Clearing it returns the second icon to
	/// automatic selection. A provider's widget type never receives it.
	/// </summary>
	SecondaryIconAppearance = 14
}
