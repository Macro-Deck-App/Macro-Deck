using System.Globalization;

namespace MacroDeck.Sdk.Locale;

/// <summary>Raised by <see cref="ILocaleApi.LanguageChanged" /> after the user changed the language.</summary>
public sealed class LanguageChangedEventArgs(CultureInfo language) : EventArgs
{
	/// <summary>The language now set in Macro Deck, as <see cref="ILocaleApi.GetLanguageAsync" /> answers it.</summary>
	public CultureInfo Language { get; } = language ?? throw new ArgumentNullException(nameof(language));
}
