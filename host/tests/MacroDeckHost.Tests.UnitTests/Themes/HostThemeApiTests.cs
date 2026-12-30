using System.Reflection;
using MacroDeck.Sdk.Themes;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Tests.UnitTests.Themes;

[TestFixture]
public class HostThemeApiTests
{
	[Test]
	public void The_published_names_are_exactly_the_ones_a_resolved_theme_carries()
	{
		var theme = HostThemeApi.Describe(Appearance());

		Assert.Multiple(() =>
		{
			Assert.That(Names(typeof(ThemeColorNames)), Is.EquivalentTo(theme.Dark!.Colors.Keys));
			Assert.That(Names(typeof(ThemeColorNames)), Is.EquivalentTo(theme.Light!.Colors.Keys));
			Assert.That(Names(typeof(ThemeMetricNames)), Is.EquivalentTo(theme.Metrics.Keys));
			Assert.That(Names(typeof(ThemeLayoutNames)), Is.EquivalentTo(theme.Layout.Keys));
		});
	}

	[Test]
	public void The_users_own_accent_and_font_are_the_ones_reported()
	{
		var theme = HostThemeApi.Describe(Appearance("light", "#ff7a18", "Georgia"));

		Assert.Multiple(() =>
		{
			Assert.That(theme.AccentColor, Is.EqualTo("#ff7a18"));
			Assert.That(theme.FontFamily, Is.EqualTo("Georgia"));
			Assert.That(theme.Mode, Is.EqualTo(ThemeMode.Light));
			Assert.That(theme.Palette, Is.SameAs(theme.Light));
		});
	}

	[Test]
	public void Every_color_is_a_hex_literal_and_a_translucent_one_carries_its_alpha()
	{
		var variant = new ThemeVariant(new Dictionary<string, ThemeColor>
			{
				["background.primary"] = new("#112233", 1),
				["background.tile"] = new("#445566", 0.5)
			},
			new Dictionary<string, IReadOnlyList<ThemeShadowLayer>>(),
			new Dictionary<string, ThemeImage>());
		var resolved = BuiltInThemes.Default with
		{
			Variants = new Dictionary<string, ThemeVariant> { [ThemeModes.Dark] = variant }
		};

		var theme = HostThemeApi.Describe(new AppearanceSettings("light", "#0a0b0c", Theme: resolved));

		Assert.Multiple(() =>
		{
			Assert.That(theme.Light, Is.Null);
			Assert.That(theme.Palette.Color("background.primary"), Is.EqualTo("#112233"));
			Assert.That(theme.Palette.Color("background.tile"), Is.EqualTo("#44556680"));
		});
	}

	[Test]
	public void The_stored_theme_is_known_before_anything_changed()
	{
		Assert.That(Create(Appearance(accent: "#123456")).Current!.AccentColor, Is.EqualTo("#123456"));
	}

	[Test]
	public void Only_an_appearance_that_differs_raises_the_event()
	{
		var api = Create(Appearance());
		_ = api.Current;
		var accents = new List<string>();
		api.Changed += (_, args) => accents.Add(args.Theme.AccentColor);

		api.OnAppearanceChanged(Appearance());
		api.OnAppearanceChanged(Appearance(accent: "#00ff00"));
		api.OnAppearanceChanged(Appearance(accent: "#00ff00"));

		Assert.Multiple(() =>
		{
			Assert.That(accents, Is.EqualTo(new[] { "#00ff00" }));
			Assert.That(api.Current!.AccentColor, Is.EqualTo("#00ff00"));
		});
	}

	[Test]
	public void An_integration_that_was_shut_down_leaves_no_handler_behind()
	{
		var host = new FakeThemeApi();
		var integration = new InProcessThemeApi(host, Serilog.Core.Logger.None);
		integration.Changed += (_, _) =>
		{
		};

		integration.Dispose();

		Assert.That(host.SubscriberCount, Is.Zero);
	}

	[Test]
	public async Task A_throwing_handler_does_not_keep_the_change_from_the_others()
	{
		var host = new FakeThemeApi();
		using var integration = new InProcessThemeApi(host, Serilog.Core.Logger.None);
		var reached = new TaskCompletionSource<ThemeInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
		integration.Changed += (_, _) => throw new InvalidOperationException();
		integration.Changed += (_, args) => reached.TrySetResult(args.Theme);
		var theme = HostThemeApi.Describe(Appearance());

		host.Change(theme);

		Assert.That(await reached.Task.WaitAsync(TimeSpan.FromSeconds(5)), Is.SameAs(theme));
	}

	private static AppearanceSettings Appearance(string mode = "system", string accent = "#1e90ff", string font = "")
	{
		return new AppearanceSettings(mode, accent, font, Theme: BuiltInThemes.Default);
	}

	private static HostThemeApi Create(AppearanceSettings stored)
	{
		var services = new ServiceCollection()
			.AddSingleton<IAppPreferenceService>(new FakeLocalizationPreferences { Appearance = stored })
			.BuildServiceProvider();
		return new HostThemeApi(services.GetRequiredService<IServiceScopeFactory>());
	}

	private static IEnumerable<string> Names(Type type)
	{
		return type.GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => (string)field.GetValue(null)!);
	}
}
