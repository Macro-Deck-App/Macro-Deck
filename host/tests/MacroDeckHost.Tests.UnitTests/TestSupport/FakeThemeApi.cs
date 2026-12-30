using MacroDeck.Sdk.Themes;

namespace MacroDeckHost.Tests.UnitTests.TestSupport;

internal sealed class FakeThemeApi : IThemeApi
{
	public ThemeInfo? Current { get; set; }

	public event EventHandler<ThemeChangedEventArgs>? Changed;

	public int SubscriberCount => Changed?.GetInvocationList().Length ?? 0;

	public void Change(ThemeInfo theme)
	{
		Current = theme;
		Changed?.Invoke(this, new ThemeChangedEventArgs(theme));
	}
}
