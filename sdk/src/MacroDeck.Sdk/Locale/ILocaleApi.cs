using System.Globalization;

namespace MacroDeck.Sdk.Locale;

/// <summary>
/// The user's language and clock preferences, for text an integration formats itself.
/// <para>
/// Handlers of <see cref="LanguageChanged" /> subscribed through <see cref="IIntegrationContext.Locale" /> are
/// released when Macro Deck shuts the integration down or initializes it again. Handlers run on a background
/// thread; one that throws is logged and does not affect the others.
/// </para>
/// </summary>
public interface ILocaleApi
{
	/// <summary>
	/// The time format the user currently wants. Ask again for each piece of text: the user can change
	/// the language, the time format setting or the operating system clock at any time.
	/// </summary>
	Task<TimeOfDayFormat> GetTimeOfDayFormatAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// The language set in Macro Deck, the one its interface shows: the user's choice, or the operating system's
	/// language when the setting follows the system. For text produced outside a UI session or handed on to
	/// another program; a UI surface states the culture of its own reader. A Macro Deck that predates it, and a
	/// context that does not implement it, answer the process's <see cref="CultureInfo.CurrentUICulture" />.
	/// </summary>
	Task<CultureInfo> GetLanguageAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(CultureInfo.CurrentUICulture);
	}

	/// <summary>
	/// Raised after the user changed the language set in Macro Deck, with the new one. Not raised for a change of
	/// the time format alone, and never by a Macro Deck that predates it.
	/// </summary>
	event EventHandler<LanguageChangedEventArgs>? LanguageChanged
	{
		add { }
		remove { }
	}
}
