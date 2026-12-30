using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Decks;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Notifications;
using MacroDeck.Sdk.Scripts;
using MacroDeck.Sdk.Themes;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;

namespace MacroDeck.Sdk.Tests.UnitTests.Themes;

[TestFixture]
public class IntegrationContextThemeTests
{
	private static readonly ThemePalette _darkPalette = Palette("#101010");
	private static readonly ThemePalette _lightPalette = Palette("#f0f0f0");

	[Test]
	public void A_context_written_before_themes_existed_still_builds_and_knows_no_theme()
	{
		IIntegrationContext context = new ContextWrittenBeforeThemes();

		context.Theme.Changed += (_, _) =>
		{
		};

		Assert.That(context.Theme.Current, Is.Null);
	}

	[TestCase(ThemeMode.Dark, true, true, "#101010")]
	[TestCase(ThemeMode.Light, true, true, "#f0f0f0")]
	[TestCase(ThemeMode.System, true, true, "#101010")]
	[TestCase(ThemeMode.Light, true, false, "#101010")]
	[TestCase(ThemeMode.Dark, false, true, "#f0f0f0")]
	public void The_palette_follows_the_mode_as_far_as_the_theme_has_it(
		ThemeMode mode,
		bool hasDark,
		bool hasLight,
		string expected)
	{
		var theme = new ThemeInfo
		{
			Id = "test",
			Name = "Test",
			AccentColor = "#ff0000",
			Mode = mode,
			Dark = hasDark ? _darkPalette : null,
			Light = hasLight ? _lightPalette : null
		};

		Assert.That(theme.Palette.Color(ThemeColorNames.BackgroundPrimary), Is.EqualTo(expected));
	}

	[Test]
	public void A_color_this_macro_deck_does_not_have_reads_as_null()
	{
		Assert.That(_darkPalette.Color("background.future"), Is.Null);
	}

	private static ThemePalette Palette(string background)
	{
		return new ThemePalette
		{
			Colors = new Dictionary<string, string> { [ThemeColorNames.BackgroundPrimary] = background }
		};
	}

	private sealed class ContextWrittenBeforeThemes : IIntegrationContext
	{
		public IVariableApi Variables => throw new NotSupportedException();

		public IUserVariableApi UserVariables => throw new NotSupportedException();

		public IIntegrationConfig Config => throw new NotSupportedException();

		public IDeckNavigator Deck => throw new NotSupportedException();

		public IScriptApi Scripts => throw new NotSupportedException();

		public IWidgetApi Widgets => throw new NotSupportedException();

		public IEventPublisher Events => throw new NotSupportedException();

		public IUserNotifier Notifications => throw new NotSupportedException();
	}
}
