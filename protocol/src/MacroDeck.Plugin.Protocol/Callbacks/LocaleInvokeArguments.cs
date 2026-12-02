namespace MacroDeck.Plugin.Protocol.Callbacks;

/// <summary>
/// The result of <c>locale</c>/<c>time-of-day-format</c>: how the user wants a time of day written. A
/// culture the plugin cannot load, or an hour cycle it does not know, falls back to the plugin's current
/// culture and <c>h23</c>.
/// </summary>
public sealed record LocaleTimeOfDayFormatResult
{
	/// <summary>The culture name of the Macro Deck interface, for example <c>de-DE</c>.</summary>
	public string Culture { get; init; } = string.Empty;

	/// <summary><c>h12</c> or <c>h23</c>, spelled as in Unicode CLDR.</summary>
	public string HourCycle { get; init; } = string.Empty;
}

/// <summary>
/// The result of <c>locale</c>/<c>language</c>: the language set in Macro Deck, the one its interface shows. A
/// culture the plugin cannot load falls back to the plugin's current UI culture.
/// </summary>
public sealed record LocaleLanguageResult
{
	/// <summary>The culture name of the Macro Deck interface, for example <c>de-DE</c>.</summary>
	public string Culture { get; init; } = string.Empty;
}

/// <summary>
/// The <c>host.state</c> data for <see cref="HostApis.Locale" />, the same for every plugin: the language set in
/// Macro Deck. Sent on registration and whenever the user changes the language. A push whose revision is at or
/// below the last one applied in the same session is stale and ignored. An SDK that predates it ignores the push.
/// </summary>
public sealed record LocaleStateDto
{
	public long Revision { get; init; }

	/// <summary>The culture name of the Macro Deck interface, for example <c>de-DE</c>.</summary>
	public string Culture { get; init; } = string.Empty;
}
