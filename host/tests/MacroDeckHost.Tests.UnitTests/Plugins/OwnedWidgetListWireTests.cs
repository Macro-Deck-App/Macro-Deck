using System.Text.Json;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Plugins.Capabilities.Callbacks;

namespace MacroDeckHost.Tests.UnitTests.Plugins;

[TestFixture]
public class OwnedWidgetListWireTests
{
	[Test]
	public void A_list_within_its_bound_is_answered_whole()
	{
		var widgets = Owned(3);

		var result = OwnedWidgetListWire.ToResult(widgets);

		Assert.Multiple(() =>
		{
			Assert.That(result.Widgets.Select(widget => widget.WidgetId),
				Is.EqualTo(widgets.Select(widget => widget.WidgetId)));
			Assert.That(result.Truncated, Is.False);
		});
	}

	[Test]
	public void A_list_over_its_bound_stays_within_it_and_says_it_was_cut()
	{
		var result = OwnedWidgetListWire.ToResult(Owned(5000));

		var bytes = JsonSerializer.SerializeToUtf8Bytes(result.Widgets, PluginProtocolJson.Options).Length;
		Assert.Multiple(() =>
		{
			Assert.That(result.Truncated, Is.True);
			Assert.That(bytes, Is.LessThanOrEqualTo(ProtocolLimits.MaxOwnedWidgetListBytes));
			Assert.That(result.Widgets, Is.Not.Empty);
		});
	}

	private static List<OwnedWidget> Owned(int count)
	{
		return
		[
			.. Enumerable.Range(0, count)
				.Select(_ => new OwnedWidget
				{
					WidgetId = Guid.NewGuid().ToString(), WidgetTypeId = "com.example.board::tile"
				})
		];
	}
}
