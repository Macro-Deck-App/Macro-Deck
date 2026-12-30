namespace MacroDeck.Sdk.Themes;

/// <summary>The <see cref="IThemeApi" /> of a context that knows no theme: never raises <see cref="Changed" />.</summary>
public sealed class UnsupportedThemeApi : IThemeApi
{
	public static readonly UnsupportedThemeApi Instance = new();

	private UnsupportedThemeApi()
	{
	}

	public ThemeInfo? Current => null;

	public event EventHandler<ThemeChangedEventArgs>? Changed
	{
		add { }
		remove { }
	}
}
