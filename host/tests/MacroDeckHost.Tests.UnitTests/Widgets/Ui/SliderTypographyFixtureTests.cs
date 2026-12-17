using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Model.Serialization;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Widgets.Slider;

namespace MacroDeckHost.Tests.UnitTests.Widgets.Ui;

[TestFixture]
internal sealed class SliderTypographyFixtureTests
{
	private static readonly IReadOnlyList<UiEventHandler> _events =
	[
		UiEventHandler.On(UiComponentEvents.Adjust, _ => UiEventOutcome.Accepted),
		UiEventHandler.On(UiComponentEvents.Change, _ => UiEventOutcome.Accepted)
	];

	private static IEnumerable<TestCaseData> Sliders()
	{
		yield return new TestCaseData("default", Slider("Big font"), null).SetArgDisplayNames("default");
		yield return new TestCaseData("big", Slider("Big font") with { TextSizePercent = 40 }, null)
			.SetArgDisplayNames("big");
		yield return new TestCaseData("biglong", Slider("Volume of the music") with { TextSizePercent = 40 }, null)
			.SetArgDisplayNames("biglong");
		yield return new TestCaseData("vert", Slider("Vert") with { TextSizePercent = 25, IsVertical = true }, null)
			.SetArgDisplayNames("vert");
		yield return new TestCaseData("mid", Slider("Big font") with { TextSizePercent = 22 }, null)
			.SetArgDisplayNames("mid");
		yield return new TestCaseData("huge",
				Slider("Big font") with { TextSizePercent = 60 },
				new UiResource { ResourceId = "slider-icon" })
			.SetArgDisplayNames("huge");
	}

	[TestCaseSource(nameof(Sliders))]
	public async Task The_measured_slider_typography_tree_is_what_the_slider_builds(
		string scene,
		SliderWidgetData config,
		UiResource? icon)
	{
		var state = new UiState<SliderWidgetReadout>(new SliderWidgetReadout(true, 0, 100, 1, 100));
		var view = new UiView(new UiSurface { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared },
			SliderWidgetView.Build(config, state, icon, _events));
		var fixtureName = $"conformance-slider-typography-{scene}-tree.json";
		var path = Path.Combine(FixtureDirectory(), fixtureName);
		var built = UiCanonicalJson.Serialize(view.Tree);

		if (Environment.GetEnvironmentVariable("MACRODECK_UPDATE_GENERATED") == "1")
		{
			await File.WriteAllTextAsync(path, built + "\n");
		}

		Assert.That(built,
			Is.EqualTo((await File.ReadAllTextAsync(path)).Trim()),
			"The Slider changed: regenerate " + fixtureName + " with MACRODECK_UPDATE_GENERATED=1 and re-measure it.");
	}

	private static SliderWidgetData Slider(string label)
	{
		return new SliderWidgetData { Label = label, ShowLabel = true, ShowValue = true, ValueVariable = "volume" };
	}

	private static string FixtureDirectory()
	{
		var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
		while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "ui-model", "fixtures")))
		{
			directory = directory.Parent;
		}

		Assert.That(directory, Is.Not.Null, "the repository root carrying ui-model/fixtures was not found");

		return Path.Combine(directory!.FullName, "ui-model", "fixtures", "component-profile");
	}
}
