using System.Text.Json;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Serialization;

namespace MacroDeck.Plugin.Protocol.Tests.UnitTests.Callbacks;

[TestFixture]
public class WidgetDataAndVariableHistoryWireTests
{
	[Test]
	public void A_widget_data_request_and_answer_keep_their_shape()
	{
		var request = JsonSerializer.Serialize(new WidgetsGetDataArguments { WidgetId = "w1" },
			PluginProtocolJson.Options);
		using var data = JsonDocument.Parse("""{"account":"111"}""");
		var answer = JsonSerializer.Serialize(new WidgetDataDto
				{ WidgetId = "w1", WidgetTypeId = "com.example::chat", Data = data.RootElement },
			PluginProtocolJson.Options);

		Assert.Multiple(() =>
		{
			Assert.That(request, Is.EqualTo("""{"widgetId":"w1"}"""));
			Assert.That(answer,
				Is.EqualTo("""{"widgetId":"w1","widgetTypeId":"com.example::chat","data":{"account":"111"}}"""));
		});
	}

	[Test]
	public void A_widget_data_answer_carries_the_placement_as_an_optional_field()
	{
		using var data = JsonDocument.Parse("{}");
		var answer = JsonSerializer.Serialize(new WidgetDataDto
			{
				WidgetId = "w1",
				WidgetTypeId = "com.example::board",
				Data = data.RootElement,
				Placement = new WidgetGridPlacementDto
				{
					ProfileId = "p1",
					FolderId = "f1",
					Column = 3,
					Row = 1,
					ColumnSpan = 2,
					RowSpan = 1,
					FolderColumns = 8,
					FolderRows = 4,
					IsPinned = true
				}
			},
			PluginProtocolJson.Options);

		Assert.That(answer,
			Is.EqualTo(
				"""{"widgetId":"w1","widgetTypeId":"com.example::board","data":{},"placement":{"profileId":"p1","folderId":"f1","column":3,"row":1,"columnSpan":2,"rowSpan":1,"folderColumns":8,"folderRows":4,"isPinned":true}}"""));
	}

	[Test]
	public void An_answer_with_a_placement_still_reads_as_the_answer_an_older_plugin_knows()
	{
		const string newerHost
			= """{"widgetId":"w1","widgetTypeId":"com.example::board","data":{"a":1},"placement":{"profileId":"p1","folderId":"f1","column":0,"row":0,"columnSpan":1,"rowSpan":1,"folderColumns":5,"folderRows":3}}""";

		var older = JsonSerializer.Deserialize<WidgetDataDtoBeforePlacement>(newerHost, PluginProtocolJson.Options);

		Assert.Multiple(() =>
		{
			Assert.That(older?.WidgetId, Is.EqualTo("w1"));
			Assert.That(older?.Data.GetProperty("a").GetInt32(), Is.EqualTo(1));
		});
	}

	[Test]
	public void A_widget_data_write_keeps_its_shape()
	{
		using var data = JsonDocument.Parse("""{"count":2}""");

		var request = JsonSerializer.Serialize(new WidgetsSetDataArguments { WidgetId = "w1", Data = data.RootElement },
			PluginProtocolJson.Options);
		var parsed = JsonSerializer.Deserialize<WidgetsSetDataArguments>("""{"widgetId":"w1","data":{"count":2}}""",
			PluginProtocolJson.Options);

		Assert.Multiple(() =>
		{
			Assert.That(request, Is.EqualTo("""{"widgetId":"w1","data":{"count":2}}"""));
			Assert.That(parsed?.WidgetId, Is.EqualTo("w1"));
			Assert.That(parsed?.Data.GetProperty("count").GetInt32(), Is.EqualTo(2));
		});
	}

	[Test]
	public void An_answer_from_a_host_without_placement_reads_with_none()
	{
		const string olderHost = """{"widgetId":"w1","widgetTypeId":"com.example::board","data":{}}""";

		var answer = JsonSerializer.Deserialize<WidgetDataDto>(olderHost, PluginProtocolJson.Options);

		Assert.That(answer?.Placement, Is.Null);
	}

	[Test]
	public void The_history_operations_keep_their_shape()
	{
		var open = JsonSerializer.Serialize(new VariablesHistoryOpenArguments { Name = "viewer_count", Capacity = 40 },
			PluginProtocolJson.Options);
		var opened = JsonSerializer.Serialize(new VariablesHistoryOpenResult { WindowId = "w" },
			PluginProtocolJson.Options);
		var window = JsonSerializer.Serialize(new VariablesHistoryWindowArguments { WindowId = "w" },
			PluginProtocolJson.Options);
		var read = JsonSerializer.Serialize(new VariablesHistoryReadResult { Values = [1.5, null, 3] },
			PluginProtocolJson.Options);

		Assert.Multiple(() =>
		{
			Assert.That(open, Is.EqualTo("""{"name":"viewer_count","capacity":40}"""));
			Assert.That(opened, Is.EqualTo("""{"windowId":"w"}"""));
			Assert.That(window, Is.EqualTo("""{"windowId":"w"}"""));
			Assert.That(read, Is.EqualTo("""{"values":[1.5,null,3]}"""));
		});
	}

	private sealed record WidgetDataDtoBeforePlacement
	{
		public required string WidgetId { get; init; }

		public required string WidgetTypeId { get; init; }

		public required JsonElement Data { get; init; }
	}
}
