namespace MacroDeck.Sdk.Widgets;

/// <summary>
/// A partial appearance change. Every property is nullable and null means "leave as it is", so an
/// action that changes one thing sends one property and the host never has to know what the other
/// twelve currently are.
///
/// The union of what the widget types can show. Which properties a given type actually renders is
/// the host's business (see the widget appearance service); an action declares its intent and a
/// property the target type has no notion of is dropped rather than stored where nothing reads it.
/// </summary>
public sealed record WidgetAppearancePatch
{
	/// <summary>Label text. May carry a Liquid template, which the host resolves as it does a stored one.</summary>
	public string? Label { get; init; }

	public string? BackgroundColor { get; init; }

	public string? LabelColor { get; init; }

	/// <summary>Icon id, or an empty string to remove the icon.</summary>
	public string? IconId { get; init; }

	/// <summary>
	/// How the icon is fitted into the widget face: "contain" or "cover". Both keep the image's
	/// aspect ratio; the framing below is applied on top and never alters the stored image.
	/// </summary>
	public string? IconFit { get; init; }

	/// <summary>Icon zoom in percent, 100 being the plain fit.</summary>
	public double? IconZoom { get; init; }

	/// <summary>Icon shift along the widget's width, in percent of it; 0 is centered.</summary>
	public double? IconOffsetX { get; init; }

	/// <summary>Icon shift along the widget's height, in percent of it; 0 is centered.</summary>
	public double? IconOffsetY { get; init; }

	/// <summary>Icon opacity in percent, so an icon can sit behind the label as a background.</summary>
	public double? IconOpacity { get; init; }

	/// <summary>
	/// The colour an action button draws its icon in, as <c>#rrggbb</c>: every pixel of the icon takes
	/// the colour and keeps its own transparency. An empty string returns the icon to its own colours.
	/// Artwork from an icon provider is never tinted. A host that predates this property ignores it.
	/// For a provider's widget type that declares <see cref="WidgetAppearanceProperty.IconColor" /> the value
	/// is stored as given under the <c>iconColor</c> data key, so it may also be <c>#rrggbbaa</c>, and an
	/// empty string removes the key.
	/// </summary>
	public string? IconColor { get; init; }

	/// <summary>
	/// Which appearance of the icon to show, overriding automatic selection: a canonical appearance key
	/// such as <c>colorScheme=dark</c>, <c>colorScheme=dark;motion=static</c> or a user-named
	/// <c>variant=outlined</c>, or <c>default</c> for the icon's own image. An empty string, or clearing
	/// <see cref="WidgetAppearanceProperty.IconAppearance" />, returns to automatic selection. A key that is
	/// not a valid appearance key is rejected; one naming an appearance the icon lacks falls back to
	/// automatic selection. A host that predates this property ignores it.
	/// </summary>
	public string? IconAppearance { get; init; }

	/// <summary>
	/// Stable id of the label's font face, in the host's face-catalog id format. A style that does not
	/// exist for the chosen family is simply not offered - this never carries a family name alone, so
	/// there is nothing here that could silently resolve to the wrong weight or style.
	/// </summary>
	public string? FontFaceId { get; init; }

	/// <summary>Font size as a percentage of the widget's smaller dimension, matching stored data.</summary>
	public double? FontSize { get; init; }

	/// <summary>"left", "center" or "right". On an Action Button these are three preset positions, and
	/// setting one replaces a free horizontal position the user chose for the label.</summary>
	public string? TextAlign { get; init; }

	/// <summary>"top", "center" or "bottom". On an Action Button these are three preset positions, and
	/// setting one replaces a free vertical position the user chose for the label.</summary>
	public string? LabelPosition { get; init; }

	/// <summary>A <c>WidgetBorderStyle</c> value; "off" removes the border.</summary>
	public string? BorderStyle { get; init; }

	public string? BorderColor { get; init; }

	/// <summary>
	/// The widget's highlight colour, as <c>#rrggbb</c>: a Slider's filled level and a History Graph's line
	/// and fill. Other widget types have none and drop it. Clearing it with
	/// <see cref="WidgetAppearanceProperty.AccentColor" /> returns the widget to the reader's theme accent.
	/// A value that is not a colour is stored but drawn as the theme accent. While the widget's colour
	/// thresholds are on, the thresholds pick the colour and a stored accent has no visible effect. A host
	/// that predates this property ignores it.
	/// </summary>
	public string? AccentColor { get; init; }

	/// <summary>
	/// Which label of an Action Button <see cref="Label" />, <see cref="LabelColor" />,
	/// <see cref="FontFaceId" />, <see cref="FontSize" />, <see cref="TextAlign" /> and
	/// <see cref="LabelPosition" /> change, and which one a cleared
	/// <see cref="WidgetAppearanceProperty.Label" />, <see cref="WidgetAppearanceProperty.LabelColor" /> or
	/// <see cref="WidgetAppearanceProperty.Font" /> resets: <c>1</c> is the primary label, <c>2</c> to
	/// <c>4</c> are the button's extra labels in their stored order. Absent means <c>1</c>. A label that
	/// does not exist yet is created, together with any before it, with no text, so a patch that only
	/// colours label 3 leaves an invisible label behind. A number outside <c>1</c> to <c>4</c> rejects the
	/// request. Every other property and every other widget type ignores it, and it does not make a patch
	/// non-empty on its own. A host that predates this property ignores it and changes the primary label.
	/// </summary>
	public int? LabelNumber { get; init; }

	/// <summary>
	/// Icon id of an action button's second icon, or an empty string to remove it. The second icon is drawn
	/// in front of or behind the first one (see <see cref="SecondaryIconPlacement" />) and has its own
	/// framing and colour. Like the first icon, a button in state mode keeps one per state and never falls
	/// back to the button's own. Every other widget type, a provider's included, drops it. A host that
	/// predates this property ignores it.
	/// </summary>
	public string? SecondaryIconId { get; init; }

	/// <summary>How the second icon is fitted: "contain" or "cover", as <see cref="IconFit" />.</summary>
	public string? SecondaryIconFit { get; init; }

	/// <summary>Second icon zoom in percent, 100 being the plain fit.</summary>
	public double? SecondaryIconZoom { get; init; }

	/// <summary>Second icon shift along the widget's width, in percent of it; 0 is centered.</summary>
	public double? SecondaryIconOffsetX { get; init; }

	/// <summary>Second icon shift along the widget's height, in percent of it; 0 is centered.</summary>
	public double? SecondaryIconOffsetY { get; init; }

	/// <summary>Second icon opacity in percent.</summary>
	public double? SecondaryIconOpacity { get; init; }

	/// <summary>
	/// The colour the second icon is drawn in, as <c>#rrggbb</c>, with the same rules as
	/// <see cref="IconColor" />. An empty string returns it to its own colours.
	/// </summary>
	public string? SecondaryIconColor { get; init; }

	/// <summary>
	/// Whether the second icon is drawn in front of the first one (<c>front</c>, the default) or behind it
	/// (<c>behind</c>). A value the host does not know draws in front. Clearing
	/// <see cref="WidgetAppearanceProperty.SecondaryIconDisplay" /> returns it to <c>front</c>.
	/// </summary>
	public string? SecondaryIconPlacement { get; init; }

	/// <summary>
	/// Which appearance of the second icon to show, with the same keys and rules as
	/// <see cref="IconAppearance" />. On a button without a second icon it changes nothing, and a new
	/// <see cref="SecondaryIconId" /> drops the pin. An empty string, or clearing
	/// <see cref="WidgetAppearanceProperty.SecondaryIconAppearance" />, returns to automatic selection.
	/// </summary>
	public string? SecondaryIconAppearance { get; init; }

	public bool IsEmpty => Label is null
		&& BackgroundColor is null
		&& LabelColor is null
		&& IconId is null
		&& IconFit is null
		&& IconZoom is null
		&& IconOffsetX is null
		&& IconOffsetY is null
		&& IconOpacity is null
		&& IconColor is null
		&& IconAppearance is null
		&& FontFaceId is null
		&& FontSize is null
		&& TextAlign is null
		&& LabelPosition is null
		&& BorderStyle is null
		&& BorderColor is null
		&& AccentColor is null
		&& SecondaryIconId is null
		&& SecondaryIconFit is null
		&& SecondaryIconZoom is null
		&& SecondaryIconOffsetX is null
		&& SecondaryIconOffsetY is null
		&& SecondaryIconOpacity is null
		&& SecondaryIconColor is null
		&& SecondaryIconPlacement is null
		&& SecondaryIconAppearance is null;
}
