using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Application.Ui.Handlers;
using MacroDeckHost.Application.Ui.Transport.Messages.Settings;
using MacroDeckHost.Tests.UnitTests.Licensing;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Themes;

[TestFixture]
public class ThemeAppearanceTests
{
	private TestPaths _paths = null!;
	private AppPreferenceService _preferences = null!;
	private RecordingMediator _mediator = null!;
	private UpdateAppearanceSettingsRequestMessageHandler _update = null!;

	[SetUp]
	public void SetUp()
	{
		_paths = new TestPaths();
		var themes = ThemeTestFiles.Catalog(_paths);
		var fonts = new TestFontCatalog(Face("Tahoma"), Face("Inter"));
		_preferences = new AppPreferenceService(new CompanionLicenseServiceTests.MemoryPreferences(),
			new FakeBuildEnvironment(),
			new FakeHostListenerState(),
			TestColors.None,
			null,
			themes,
			fonts);
		_mediator = new RecordingMediator();
		_update = new UpdateAppearanceSettingsRequestMessageHandler(_preferences,
			_mediator,
			fonts,
			TestColors.None,
			themes);
	}

	[TearDown]
	public void TearDown()
	{
		_paths.Cleanup();
	}

	[Test]
	public async Task The_theme_supplies_accent_and_font_until_the_user_chooses()
	{
		var updated = await Update("dark", "#2196F3", "", BuiltInThemes.MacroDeck2);

		Assert.Multiple(() =>
		{
			Assert.That(updated.ThemeId, Is.EqualTo("macro-deck-2"));
			Assert.That(updated.AccentColor, Is.EqualTo("#007BFF"));
			Assert.That(updated.FontFamily, Is.EqualTo("Tahoma"));
			Assert.That(updated.FontFamilyOverride, Is.Empty);
			Assert.That(updated.Theme!.Id, Is.EqualTo("macro-deck-2"));
			Assert.That(_mediator.Published.OfType<AppearanceChangedNotification>().Single().Appearance.Theme!.Id,
				Is.EqualTo("macro-deck-2"));
		});
	}

	[Test]
	public async Task The_users_own_accent_and_font_win_over_the_theme()
	{
		await Update("dark", "#10b981", "Inter");

		var updated = await Update("dark", "#10b981", "Inter", BuiltInThemes.MacroDeck2);

		Assert.Multiple(() =>
		{
			Assert.That(updated.AccentColor, Is.EqualTo("#10b981"));
			Assert.That(updated.FontFamily, Is.EqualTo("Inter"));
			Assert.That(updated.FontFamilyOverride, Is.EqualTo("Inter"));
		});
	}

	[Test]
	public async Task Theme_defaults_a_client_sends_back_do_not_become_the_users_choice()
	{
		var themed = await Update("system", "#2196F3", "", BuiltInThemes.MacroDeck2);
		await Update("dark", themed.AccentColor, themed.FontFamily);

		var back = await Update("dark", themed.AccentColor, themed.FontFamily, BuiltInThemes.MacroDeck3);

		Assert.Multiple(() =>
		{
			Assert.That(back.AccentColor, Is.EqualTo("#2196F3"));
			Assert.That(back.FontFamily, Is.Empty);
		});
	}

	[Test]
	public async Task A_client_that_does_not_know_themes_keeps_the_chosen_one()
	{
		await Update("dark", null, null, BuiltInThemes.MacroDeck2);

		var updated = await Update("light", null, null);

		Assert.Multiple(() =>
		{
			Assert.That(updated.ThemeId, Is.EqualTo("macro-deck-2"));
			Assert.That(updated.ThemeMode, Is.EqualTo("light"), "the wanted mode stays stored");
		});
	}

	[Test]
	public async Task An_unknown_theme_leaves_the_current_one_active()
	{
		await Update("dark", null, null, BuiltInThemes.MacroDeck2);

		var updated = await Update("dark", null, null, "gone");

		Assert.That(updated.ThemeId, Is.EqualTo("macro-deck-2"));
	}

	[Test]
	public async Task An_accent_variable_that_does_not_resolve_shows_the_themes_accent()
	{
		await Update("dark", "{{ vars.missing | color }}", null, BuiltInThemes.MacroDeck2);

		var appearance = await _preferences.GetAppearance();

		Assert.That(appearance.AccentColor, Is.EqualTo("#007BFF"));
	}

	private static FontFaceInfo Face(string family)
	{
		return new FontFaceInfo(family, family, 400, 5, "upright", "Regular", true);
	}

	private async Task<UpdateAppearanceSettingsResponse> Update(
		string mode,
		string? accent,
		string? font,
		string? themeId = null)
	{
		return await _update.Handle(new UpdateAppearanceSettingsRequest
				{ ThemeMode = mode, AccentColor = accent, FontFamily = font, ThemeId = themeId },
			CancellationToken.None);
	}

	private sealed class FakeBuildEnvironment : IBuildEnvironment
	{
		public string Version => "0.0.0-test";

		public bool IsBeta => false;

		public BuildChannel Channel => BuildChannel.Production;
	}
}
