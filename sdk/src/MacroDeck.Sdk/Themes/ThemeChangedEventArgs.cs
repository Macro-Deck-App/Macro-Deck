namespace MacroDeck.Sdk.Themes;

/// <summary>Raised by <see cref="IThemeApi.Changed" />.</summary>
public sealed class ThemeChangedEventArgs(ThemeInfo theme) : EventArgs
{
	/// <summary>The theme now in use.</summary>
	public ThemeInfo Theme { get; } = theme ?? throw new ArgumentNullException(nameof(theme));
}
