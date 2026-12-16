using MacroDeck.Ui.Components;
using MacroDeck.Ui.Model.Nodes;
using MacroDeckHost.Tests.UnitTests.Calendar;

namespace MacroDeckHost.Tests.UnitTests.Widgets;

internal static class ListRowText
{
	public static List<UiNode> Runs(UiNode list, string runKey)
	{
		return CalendarTree.Flatten(list)
			.Where(node => node.Id.EndsWith("." + runKey, StringComparison.Ordinal))
			.ToList();
	}

	public static void AssertOneSize(IReadOnlyList<UiNode> runs, int minimumRows)
	{
		Assert.Multiple(() =>
		{
			Assert.That(runs, Has.Count.GreaterThanOrEqualTo(minimumRows));
			Assert.That(runs.Select(run => run.Properties.ContainsKey(UiComponentProperties.MinSize)),
				Has.All.False,
				"a list row title may shrink by its own length");
			Assert.That(runs.Select(run => run.Properties[UiComponentProperties.Size].GetRawText()).Distinct(),
				Has.Exactly(1).Items);
		});
	}
}
