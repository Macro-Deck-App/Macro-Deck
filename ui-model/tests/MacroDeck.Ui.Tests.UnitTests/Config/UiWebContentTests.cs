using MacroDeck.Ui.Config;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;

namespace MacroDeck.Ui.Tests.UnitTests.Config;

[TestFixture]
public class UiWebContentTests
{
	private static readonly string[] _pathOnly = ["path"];

	private static UiSurface ConfigSurface()
	{
		return new UiSurface { Kind = UiSurfaceKinds.Config, SessionMode = UiSessionModes.Exclusive };
	}

	[Test]
	public void A_web_content_element_carries_its_path_height_and_label()
	{
		using var view = new UiView(ConfigSurface(),
			new UiWebContent { Key = "device", Path = "/settings?tab=device", Height = 480, Label = "Device" });

		var node = view.Tree.Root;

		Assert.Multiple(() =>
		{
			Assert.That(node.Type, Is.EqualTo("web-content"));
			Assert.That(node.Properties["path"].GetString(), Is.EqualTo("/settings?tab=device"));
			Assert.That(node.Properties["height"].GetInt32(), Is.EqualTo(480));
			Assert.That(node.Properties["label"].GetString(), Is.EqualTo("Device"));
			Assert.That(node.Children, Is.Empty);
		});
	}

	[Test]
	public void An_element_authored_with_only_a_path_leaves_height_and_label_to_the_reader()
	{
		using var view = new UiView(ConfigSurface(), new UiWebContent { Key = "device", Path = "/settings" });

		Assert.That(view.Tree.Root.Properties.Keys, Is.EquivalentTo(_pathOnly));
	}

	[Test]
	public void A_fallback_travels_with_the_element_for_readers_that_cannot_draw_it()
	{
		using var view = new UiView(ConfigSurface(),
			new UiWebContent
			{
				Key = "device",
				Path = "/settings",
				Fallback = new UiProse { Key = "device-hint", Text = "Open the device page on this computer." }
			});

		Assert.That(view.Tree.Root.Fallback?.Type, Is.EqualTo("prose"));
	}
}
