namespace MacroDeck.Sdk.Themes;

/// <summary>The colours of one mode of a theme.</summary>
public sealed record ThemePalette
{
	/// <summary>
	/// The colours by <see cref="ThemeColorNames" />, written as <c>#rrggbb</c>, or <c>#rrggbbaa</c> for a translucent
	/// one: the form every colour property of a UI tree accepts.
	/// </summary>
	public required IReadOnlyDictionary<string, string> Colors { get; init; }

	/// <summary>The colour with this name, or <c>null</c> when this Macro Deck does not have it.</summary>
	public string? Color(string name)
	{
		ArgumentNullException.ThrowIfNull(name);
		return Colors.GetValueOrDefault(name);
	}
}
