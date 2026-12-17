using System.Text.Json;
using MacroDeckHost.Rendering;

namespace MacroDeckHost.Tests.Rendering;

public sealed class TextFloorTests
{
	private const string Tree = """
								{"revision":1,"root":{"id":"row","type":"ui.stack",
									"properties":{"direction":"horizontal","fill":true},"children":[
									{"id":"label","type":"ui.text",
										"properties":{"text":"LABEL","size":{"basis":0.2},"minSize":{"basis":0.15}}},
									{"id":"value","type":"ui.text","properties":{"text":"100","size":{"basis":0.2},"digits":3}}]}}
								""";

	[TestCase("Volume level")]
	[TestCase("Volume levels")]
	public void A_digits_reading_beside_a_shrinking_label_stays_inside_its_row(string label)
	{
		using var document = JsonDocument.Parse(Tree.Replace("LABEL", label, StringComparison.Ordinal));

		var nodes = new TileRenderer(Fixtures.Fonts)
			.Layout(Fixtures.Input(document.RootElement.Clone(), 120, 120, 120))
			.Nodes;
		var row = nodes["row"].Box;
		var value = nodes["value"].Box;

		Assert.That(value.X + value.Width, Is.LessThanOrEqualTo(row.X + row.Width + 0.1));
	}
}
