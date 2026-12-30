using MacroDeck.Sdk.Themes;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeck.Plugin.Testing.Tests.UnitTests;

[TestFixture]
public class FakeThemeApiTests
{
	[Test]
	public async Task A_plugin_under_the_harness_sees_the_theme_a_test_changes_to()
	{
		await using var harness = PluginTestHarness.Create(_ =>
		{
		});
		var injected = harness.Services.GetRequiredService<IThemeApi>();
		var seen = new List<string>();
		injected.Changed += (_, args) => seen.Add(args.Theme.Id);

		harness.Context.Theme.Change(new ThemeInfo { Id = "sunset", Name = "Sunset", AccentColor = "#ff7a18" });

		Assert.Multiple(() =>
		{
			Assert.That(seen.Single(), Is.EqualTo("sunset"));
			Assert.That(injected.Current!.AccentColor, Is.EqualTo("#ff7a18"));
		});
	}
}
