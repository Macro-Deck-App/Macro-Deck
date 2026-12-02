using System.Globalization;
using MacroDeck.Sdk.Locale;

namespace MacroDeck.Plugin.Testing.Fakes;

/// <summary>
/// <see cref="ILocaleApi" /> answering <see cref="TimeOfDayFormat" />, which defaults to the invariant culture
/// with a 24-hour clock, and <see cref="Language" />. Set them to the user preference a test needs, and call
/// <see cref="ChangeLanguage" /> to act out the user switching the language.
/// </summary>
public sealed class FakeLocaleApi : ILocaleApi
{
	private CultureInfo? _language;

	/// <summary>The format every call answers.</summary>
	public TimeOfDayFormat TimeOfDayFormat { get; set; } = new(CultureInfo.InvariantCulture, HourCycles.H23);

	/// <summary>
	/// The language <see cref="GetLanguageAsync" /> answers. Until set, the culture of <see cref="TimeOfDayFormat" />,
	/// as on a real Macro Deck, where both are the language of its interface. Setting it raises nothing.
	/// </summary>
	public CultureInfo Language
	{
		get => _language ?? TimeOfDayFormat.Culture;
		set => _language = value ?? throw new ArgumentNullException(nameof(value));
	}

	/// <inheritdoc />
	public event EventHandler<LanguageChangedEventArgs>? LanguageChanged;

	/// <inheritdoc />
	public Task<TimeOfDayFormat> GetTimeOfDayFormatAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(TimeOfDayFormat);
	}

	/// <inheritdoc />
	public Task<CultureInfo> GetLanguageAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(Language);
	}

	/// <summary>
	/// Sets <see cref="Language" /> and raises <see cref="LanguageChanged" /> synchronously with it, as Macro Deck
	/// does after the user picked another language. Raises nothing when the language stays the same.
	/// </summary>
	public void ChangeLanguage(CultureInfo language)
	{
		ArgumentNullException.ThrowIfNull(language);

		var previous = Language;
		Language = language;
		if (!Equals(previous, language))
		{
			LanguageChanged?.Invoke(this, new LanguageChangedEventArgs(language));
		}
	}
}
