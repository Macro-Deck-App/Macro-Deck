using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeckHost.Rendering;

namespace MacroDeckHost.Tests.Rendering;

public sealed class KeySliderTests
{
	private const int Key = 96;

	private static KeyCellInput Input(
		double level,
		bool vertical,
		int columns = 1,
		int rows = 1,
		string? nodeId = "track")
	{
		var properties = new JsonObject
		{
			["level"] = level,
			["fill"] = true,
			["thickness"] = new JsonObject { ["basis"] = 0.12 },
			["events"] = new JsonArray("change")
		};
		if (vertical)
		{
			properties["direction"] = "vertical";
		}

		var tree = new JsonObject
		{
			["revision"] = 1,
			["root"] = new JsonObject { ["id"] = "track", ["type"] = "ui.slider", ["properties"] = properties }
		};
		using var document = JsonDocument.Parse(tree.ToJsonString());
		return new KeyCellInput
		{
			KeyWidth = Key,
			KeyHeight = Key,
			Columns = columns,
			Rows = rows,
			Spacing = 8,
			Kind = KeyCellKind.Tile,
			Borders = false,
			Tree = document.RootElement.Clone(),
			SliderNodeId = nodeId,
			Theme = RenderTheme.Dark,
			Now = Fixtures.FixedNow,
			Fonts = Fixtures.Fonts,
			Localization = Fixtures.Catalog
		};
	}

	// The thumb is the only white the dark theme paints on a bare slider, and it is centred on the level.
	private static (double X, double Y)? ThumbCentre(byte[] rgba, int width, int height)
	{
		double sumX = 0, sumY = 0;
		var count = 0;
		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
			{
				var index = (y * width + x) * 4;
				if (rgba[index] > 230 && rgba[index + 1] > 230 && rgba[index + 2] > 230)
				{
					sumX += x + 0.5;
					sumY += y + 0.5;
					count++;
				}
			}
		}

		return count == 0 ? null : (sumX / count, sumY / count);
	}

	private static double Project((double X, double Y) point, KeySlider slider)
	{
		var dx = slider.EndX - slider.StartX;
		var dy = slider.EndY - slider.StartY;
		return ((point.X - slider.StartX) * dx + (point.Y - slider.StartY) * dy) / (dx * dx + dy * dy);
	}

	private static bool Inside((double X, double Y) point, KeySlider slider)
	{
		return point.X >= slider.Left
			&& point.X <= slider.Left + slider.Width
			&& point.Y >= slider.Top
			&& point.Y <= slider.Top + slider.Height;
	}

	[TestCase(0.3, false)]
	[TestCase(0.7, false)]
	[TestCase(0.3, true)]
	[TestCase(0.7, true)]
	public void A_touch_on_the_thumb_projects_to_the_level_the_slider_shows(double level, bool vertical)
	{
		var key = KeyCellComposer.Compose(Input(level, vertical)).Keys.Single();

		var slider = key.Slider!;
		var thumb = ThumbCentre(key.Pixels, key.Width, key.Height)!.Value;
		Assert.Multiple(() =>
		{
			Assert.That(Project(thumb, slider), Is.EqualTo(level).Within(0.03));
			Assert.That(Inside(thumb, slider), Is.True);
		});
	}

	[TestCase(0, false)]
	[TestCase(90, false)]
	[TestCase(180, false)]
	[TestCase(270, false)]
	[TestCase(0, true)]
	[TestCase(90, true)]
	[TestCase(180, true)]
	[TestCase(270, true)]
	public void The_geometry_follows_the_picture_when_it_is_mirrored_and_turned(int rotation, bool mirror)
	{
		foreach (var vertical in new[] { false, true })
		{
			var key = KeyCellComposer.Compose(Input(0.3, vertical)).Keys.Single();

			var encoded = KeyImageEncoder.Encode(key.Pixels,
				key.Width,
				key.Height,
				KeyImageFormat.Rgba,
				mirror,
				rotation);
			var slider = KeyImageEncoder.Transform(key.Slider!, key.Width, key.Height, mirror, rotation);
			var thumb = ThumbCentre(encoded.Data, encoded.Width, encoded.Height)!.Value;

			Assert.Multiple(() =>
			{
				Assert.That(Project(thumb, slider), Is.EqualTo(0.3).Within(0.03), $"vertical {vertical}");
				Assert.That(Inside(thumb, slider), Is.True, $"vertical {vertical}");
			});
		}
	}

	[Test]
	public void A_slider_spanning_two_keys_is_measured_across_both_pictures()
	{
		var keys = KeyCellComposer.Compose(Input(0.75, false, 2)).Keys;

		var second = keys.Single(key => key.Column == 1);
		var thumb = ThumbCentre(second.Pixels, second.Width, second.Height)!.Value;
		Assert.Multiple(() =>
		{
			Assert.That(keys.Select(key => key.Slider), Has.All.Not.Null);
			Assert.That(keys[0].Slider!.EndX, Is.GreaterThan(Key), "the end lies past the first picture");
			Assert.That(second.Slider!.StartX, Is.LessThan(0), "the start lies before the second picture");
			Assert.That(Project(thumb, second.Slider), Is.EqualTo(0.75).Within(0.03));
		});
	}

	[Test]
	public void A_pressed_picture_carries_the_same_geometry_as_the_resting_one()
	{
		var resting = KeyCellComposer.Compose(Input(0.4, false)).Keys.Single();
		var pressed = KeyCellComposer.Compose(Input(0.4, false) with { Pressed = true }).Keys.Single();

		Assert.That(pressed.Slider, Is.EqualTo(resting.Slider));
	}

	[TestCase(null)]
	[TestCase("missing")]
	public void A_picture_without_the_named_slider_carries_none(string? nodeId)
	{
		var key = KeyCellComposer.Compose(Input(0.4, false, nodeId: nodeId)).Keys.Single();

		Assert.That(key.Slider, Is.Null);
	}

	[Test]
	public void A_named_node_that_is_not_a_slider_carries_none()
	{
		using var document = JsonDocument.Parse(
			"""{"revision":1,"root":{"id":"mute","type":"ui.button","properties":{"events":["press"]}}}""");

		var key = KeyCellComposer.Compose(Input(0.4, false) with
			{
				Tree = document.RootElement.Clone(), SliderNodeId = "mute"
			})
			.Keys.Single();

		Assert.That(key.Slider, Is.Null);
	}
}
