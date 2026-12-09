using System.Globalization;
using System.Text.Json;
using MacroDeckHost.Rendering;

namespace MacroDeckHost.Tests.Rendering;

public sealed class FirstFitTests
{
	private const string Red = "#ff0000";

	private const string Blue = "#0000ff";

	private const string Green = "#00ff00";

	private static readonly (byte R, byte G, byte B) _red = (255, 0, 0);

	private static readonly (byte R, byte G, byte B) _blue = (0, 0, 255);

	private static readonly (byte R, byte G, byte B) _green = (0, 255, 0);

	[Test]
	public void An_earlier_layout_whose_text_fits_is_drawn()
	{
		var tile = Render(Layout("first", Red, Text("first.text", "Hi", 0.1, 1)),
			Layout("last", Blue, Text("last.text", "Hi", 0.1, 1)));

		Assert.That(Background(tile), Is.EqualTo(_red));
	}

	[Test]
	public void An_earlier_layout_whose_single_line_text_is_cut_falls_through_to_the_next()
	{
		var tile = Render(Layout("first", Red, Text("first.text", "A caption far too wide for one key", 0.2, 1)),
			Layout("second", Green, Text("second.text", "Hi", 0.1, 1)),
			Layout("last", Blue, Text("last.text", "Hi", 0.1, 1)));

		Assert.That(Background(tile), Is.EqualTo(_green));
	}

	[Test]
	public void A_layout_whose_text_needs_more_lines_than_it_may_show_falls_through()
	{
		var tile = Render(Layout("first",
				Red,
				Text("first.text", "One two three four five six seven eight nine ten eleven twelve", 0.15, 2)),
			Layout("second", Green, Text("second.text", "Hi", 0.1, 1)),
			Layout("last", Blue, Text("last.text", "Hi", 0.1, 1)));

		Assert.That(Background(tile), Is.EqualTo(_green));
	}

	[Test]
	public void A_layout_whose_nested_stack_overflows_falls_through()
	{
		var column = $$"""
					   {"id":"first.column","type":"ui.stack","properties":{"fill":true},"children":[
					   	{{Text("first.column.a", "Hi", 0.6, 1)}},
					   	{{Text("first.column.b", "Hi", 0.6, 1)}}]}
					   """;
		var tile = Render(Layout("first", Red, column, "horizontal"),
			Layout("second", Green, Text("second.text", "Hi", 0.1, 1)),
			Layout("last", Blue, Text("last.text", "Hi", 0.1, 1)));

		Assert.That(Background(tile), Is.EqualTo(_green));
	}

	[Test]
	public void A_layout_that_is_a_text_is_judged_as_a_text()
	{
		var fitting = Render(Text("short", "Hi", 0.1, 1), Layout("last", Blue, Text("last.text", "Hi", 0.1, 1)));
		var cut = Render(Text("long", "A caption far too wide for one key", 0.2, 1),
			Layout("second", Green, Text("second.text", "Hi", 0.1, 1)),
			Layout("last", Blue, Text("last.text", "Hi", 0.1, 1)));

		Assert.Multiple(() =>
		{
			Assert.That(Background(fitting), Is.Not.EqualTo(_blue));
			Assert.That(Background(cut), Is.EqualTo(_green));
		});
	}

	[Test]
	public void The_last_layout_is_drawn_when_no_layout_fits()
	{
		var tile = Render(Layout("first", Red, Text("first.text", "A caption far too wide for one key", 0.2, 1)),
			Layout("last", Green, Text("last.text", "Another caption far too wide for one key", 0.2, 1)));

		Assert.That(Background(tile), Is.EqualTo(_green));
	}

	private static string Layout(string id, string background, string child, string direction = "vertical")
	{
		return $$"""
				 {"id":"{{id}}","type":"ui.stack","properties":{"direction":"{{direction}}","background":"{{background}}"},
				 "children":[{{child}}]}
				 """;
	}

	private static string Text(string id, string text, double size, int maxLines)
	{
		return $$$"""
				  {"id":"{{{id}}}","type":"ui.text","properties":{"text":"{{{text}}}","size":{"basis":{{{size.ToString(CultureInfo.InvariantCulture)}}}},"maxLines":{{{maxLines}}}}}
				  """;
	}

	private static TileRenderOutput Render(params string[] layouts)
	{
		using var document = JsonDocument.Parse($$$"""
												   {"revision":1,"root":{"id":"r","type":"ui.stack","children":[
												   	{"id":"group","type":"ui.first-fit","properties":{"fill":true},"children":[{{{string.Join(",", layouts)}}}]}]}}
												   """);

		return new TileRenderer(Fixtures.Fonts).Render(Fixtures.Input(document.RootElement.Clone(), 120, 120, 120));
	}

	private static (byte R, byte G, byte B) Background(TileRenderOutput output)
	{
		var index = (100 * output.PixelWidth + 100) * 4;
		return (output.Pixels[index], output.Pixels[index + 1], output.Pixels[index + 2]);
	}
}
