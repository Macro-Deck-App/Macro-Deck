using System.Text.Json;
using MacroDeck.Plugin.Protocol.Capabilities.Actions;
using MacroDeck.Plugin.Protocol.Serialization;

namespace MacroDeck.Plugin.Protocol.Tests.UnitTests.Capabilities;

[TestFixture]
public class ActionExecuteTriggerAndBlockWireTests
{
	[Test]
	public void Trigger_type_and_block_id_travel_as_camel_case_fields_and_round_trip()
	{
		var json = JsonSerializer.Serialize(new ActionExecuteArguments
			{
				OwnerWidgetId = "widget-1",
				TriggerType = "onTouchStart",
				BlockId = "block-1"
			},
			PluginProtocolJson.Options);
		var node = JsonDocument.Parse(json).RootElement;
		var back = JsonSerializer.Deserialize<ActionExecuteArguments>(json, PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(node.GetProperty("triggerType").GetString(), Is.EqualTo("onTouchStart"));
			Assert.That(node.GetProperty("blockId").GetString(), Is.EqualTo("block-1"));
			Assert.That(back.TriggerType, Is.EqualTo("onTouchStart"));
			Assert.That(back.BlockId, Is.EqualTo("block-1"));
		});
	}

	[Test]
	public void An_execute_outside_a_flow_leaves_both_fields_off_the_wire()
	{
		var node = JsonDocument
			.Parse(JsonSerializer.Serialize(new ActionExecuteArguments(), PluginProtocolJson.Options))
			.RootElement;

		Assert.Multiple(() =>
		{
			Assert.That(node.TryGetProperty("triggerType", out _), Is.False);
			Assert.That(node.TryGetProperty("blockId", out _), Is.False);
		});
	}

	[Test]
	public void Arguments_from_a_host_that_predates_the_fields_read_as_none()
	{
		var old = JsonSerializer.Deserialize<ActionExecuteArguments>(
			"""{"parameters":{},"ownerWidgetId":"widget-1","scriptId":"script-1"}""",
			PluginProtocolJson.Options)!;

		Assert.Multiple(() =>
		{
			Assert.That(old.OwnerWidgetId, Is.EqualTo("widget-1"));
			Assert.That(old.TriggerType, Is.Null);
			Assert.That(old.BlockId, Is.Null);
		});
	}

	[Test]
	public void A_plugin_that_predates_the_fields_reads_new_arguments_and_skips_them()
	{
		var json = JsonSerializer.Serialize(new ActionExecuteArguments
			{
				OwnerWidgetId = "widget-1",
				TriggerType = "onTouchEnd",
				BlockId = "block-1"
			},
			PluginProtocolJson.Options);

		var old = JsonSerializer.Deserialize<PreviousActionExecuteArguments>(json, PluginProtocolJson.Options);

		Assert.That(old?.OwnerWidgetId, Is.EqualTo("widget-1"));
	}

	private sealed record PreviousActionExecuteArguments
	{
		public IReadOnlyDictionary<string, JsonElement> Parameters { get; init; }
			= new Dictionary<string, JsonElement>(StringComparer.Ordinal);

		public string? OriginClientId { get; init; }

		public string? OwnerWidgetId { get; init; }

		public string? ScriptId { get; init; }

		public string? AutomationId { get; init; }
	}
}
