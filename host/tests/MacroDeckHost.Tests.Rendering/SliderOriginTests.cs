using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeckHost.Rendering.Dom;
using MacroDeckHost.Rendering.Fit;

namespace MacroDeckHost.Tests.Rendering;

public sealed class SliderOriginTests
{
	private const double Width = 200;

	private const double Thickness = 12;

	private static Element Slider(double level, double? origin, bool vertical = false)
	{
		var properties = new JsonObject
		{
			["level"] = level,
			["fill"] = true,
			["thickness"] = new JsonObject { ["basis"] = Thickness / Width }
		};
		if (origin is { } value)
		{
			properties["origin"] = value;
		}

		if (vertical)
		{
			properties["direction"] = "vertical";
		}

		var tree = new JsonObject
		{
			["revision"] = 1,
			["root"] = new JsonObject { ["id"] = "slider", ["type"] = "ui.slider", ["properties"] = properties }
		};
		using var document = JsonDocument.Parse(tree.ToJsonString());
		var input = Fixtures.Input(document.RootElement.Clone(), Width, Width, Width);
		var pipeline = TilePipeline.Resolve(input, Fixtures.Fonts, null);

		return pipeline.Surface.Descendants().First(element => element.NodeId == "slider");
	}

	private static Element Part(Element slider, string className)
	{
		return slider.Descendants().First(element => element.Classes.Contains(className));
	}

	private static Element? Mark(Element slider)
	{
		return slider.Children.FirstOrDefault(element => element.Classes.Contains("widget-slider-origin"));
	}

	private static double Number(Element element, string name)
	{
		return double.Parse(element.Style[name].TrimEnd('%', 'p', 'x'), CultureInfo.InvariantCulture);
	}

	[Test]
	public void A_level_below_the_origin_fills_back_from_the_origin_to_the_level()
	{
		var fill = Part(Slider(0.2, 0.5), "widget-slider-fill");

		Assert.Multiple(() =>
		{
			Assert.That(Number(fill, "left"), Is.EqualTo(20).Within(1e-6));
			Assert.That(Number(fill, "width"), Is.EqualTo(30).Within(1e-6));
		});
	}

	[Test]
	public void A_vertical_slider_fills_up_from_the_origin()
	{
		var fill = Part(Slider(0.75, 0.5, true), "widget-slider-fill");

		Assert.Multiple(() =>
		{
			Assert.That(Number(fill, "bottom"), Is.EqualTo(50).Within(1e-6));
			Assert.That(Number(fill, "height"), Is.EqualTo(25).Within(1e-6));
			Assert.That(fill.Style.ContainsKey("left"), Is.False);
		});
	}

	[Test]
	public void A_level_on_the_origin_paints_no_fill()
	{
		var fill = Part(Slider(0.5, 0.5), "widget-slider-fill");

		Assert.That(Number(fill, "width"), Is.Zero);
	}

	[Test]
	public void The_origin_tick_sits_under_the_thumb_centred_on_the_origin()
	{
		var slider = Slider(0.8, 0.25);
		var mark = Mark(slider)!;
		var inset = 0.28 * Thickness;

		Assert.Multiple(() =>
		{
			Assert.That(slider.Children.IndexOf(mark),
				Is.LessThan(slider.Children.IndexOf(Part(slider, "widget-slider-thumb"))));
			Assert.That(Number(mark, "width"), Is.EqualTo(0.2 * Thickness).Within(1e-6));
			Assert.That(Number(mark, "height"), Is.EqualTo(1.6 * Thickness).Within(1e-6));
			Assert.That(Number(mark, "left") + Number(mark, "width") / 2,
				Is.EqualTo(inset + 0.25 * (Width - 2 * inset)).Within(1e-6));
		});
	}

	[TestCase(null, TestName = "Absent")]
	[TestCase(0.0, TestName = "Zero")]
	[TestCase(-0.5, TestName = "Negative")]
	public void Without_an_origin_inside_the_track_the_slider_fills_from_the_start_with_no_tick(double? origin)
	{
		var slider = Slider(0.6, origin);
		var fill = Part(slider, "widget-slider-fill");

		Assert.Multiple(() =>
		{
			Assert.That(Mark(slider), Is.Null);
			Assert.That(fill.Style.ContainsKey("left"), Is.False);
			Assert.That(Number(fill, "width"), Is.EqualTo(60).Within(1e-6));
		});
	}

	[Test]
	public void An_origin_at_the_end_fills_back_from_the_end_without_a_tick()
	{
		var slider = Slider(0.4, 1);
		var fill = Part(slider, "widget-slider-fill");

		Assert.Multiple(() =>
		{
			Assert.That(Mark(slider), Is.Null);
			Assert.That(Number(fill, "left"), Is.EqualTo(40).Within(1e-6));
			Assert.That(Number(fill, "width"), Is.EqualTo(60).Within(1e-6));
		});
	}
}
