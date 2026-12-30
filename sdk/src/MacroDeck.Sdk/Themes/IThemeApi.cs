namespace MacroDeck.Sdk.Themes;

/// <summary>
/// Reads the theme the user chose in Macro Deck, so a view can depend on it. Reading needs no permission.
/// <para>
/// For a colour that only has to match the theme, name a role in the UI tree instead: every device resolves it in its
/// own light or dark mode. This API is for what a view decides itself, such as a drawn image or another layout.
/// </para>
/// <para>
/// Handlers of <see cref="Changed" /> subscribed through <see cref="IIntegrationContext.Theme" /> are released when
/// Macro Deck shuts the integration down or initializes it again. Handlers run on a background thread; one that
/// throws is logged and does not affect the others.
/// </para>
/// </summary>
public interface IThemeApi
{
	/// <summary>
	/// The theme in use, or <c>null</c> while it is not known: before Macro Deck has sent it, and always with a Macro
	/// Deck that predates themes.
	/// </summary>
	ThemeInfo? Current { get; }

	/// <summary>
	/// Raised after <see cref="Current" /> changed: another theme, an edited one, another mode, accent colour or font.
	/// </summary>
	event EventHandler<ThemeChangedEventArgs>? Changed;
}
