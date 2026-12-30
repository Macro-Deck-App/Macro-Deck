using MacroDeck.Sdk.Themes;

namespace MacroDeck.Plugin.Testing.Fakes;

/// <summary>
/// <see cref="IThemeApi" /> whose theme a test chooses with <see cref="Change" />. It starts without one, like a
/// plugin that has not heard from Macro Deck yet.
/// </summary>
public sealed class FakeThemeApi : IThemeApi
{
	/// <summary>The theme <see cref="IThemeApi.Current" /> answers. Setting it raises nothing.</summary>
	public ThemeInfo? Current { get; set; }

	/// <inheritdoc />
	public event EventHandler<ThemeChangedEventArgs>? Changed;

	/// <summary>The number of handlers currently subscribed to <see cref="Changed" />.</summary>
	public int SubscriberCount => Changed?.GetInvocationList().Length ?? 0;

	/// <summary>
	/// Sets <see cref="Current" /> and raises <see cref="Changed" /> before it returns, as Macro Deck does after the
	/// user picked another theme.
	/// </summary>
	public void Change(ThemeInfo theme)
	{
		ArgumentNullException.ThrowIfNull(theme);

		Current = theme;
		Changed?.Invoke(this, new ThemeChangedEventArgs(theme));
	}
}
