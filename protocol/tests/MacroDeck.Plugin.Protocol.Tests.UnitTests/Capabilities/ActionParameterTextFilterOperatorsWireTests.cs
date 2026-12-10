using System.Text.Json;
using MacroDeck.Plugin.Protocol.Capabilities.Actions;
using MacroDeck.Plugin.Protocol.Serialization;

namespace MacroDeck.Plugin.Protocol.Tests.UnitTests.Capabilities;

[TestFixture]
public class ActionParameterTextFilterOperatorsWireTests
{
	[Test]
	public void A_parameter_that_leaves_it_to_its_type_writes_no_member_for_it()
	{
		var json = JsonSerializer.Serialize(new ActionParameterDto { Name = "scene", Type = "DynamicChoice" },
			PluginProtocolJson.Options);

		Assert.That(json, Does.Not.Contain("textFilterOperators"));
	}

	[Test]
	public void A_parameter_from_an_older_plugin_leaves_it_to_its_type()
	{
		var dto = JsonSerializer.Deserialize<ActionParameterDto>("""{"name":"scene","type":"DynamicChoice"}""",
			PluginProtocolJson.Options)!;

		Assert.That(dto.TextFilterOperators, Is.Null);
	}

	[TestCase(true)]
	[TestCase(false)]
	public void An_explicit_choice_round_trips(bool offered)
	{
		var json = JsonSerializer.Serialize(new ActionParameterDto
				{ Name = "scene", Type = "DynamicChoice", TextFilterOperators = offered },
			PluginProtocolJson.Options);

		Assert.Multiple(() =>
		{
			Assert.That(json, Does.Contain($"\"textFilterOperators\":{(offered ? "true" : "false")}"));
			Assert.That(JsonSerializer.Deserialize<ActionParameterDto>(json, PluginProtocolJson.Options)!
					.TextFilterOperators,
				Is.EqualTo(offered));
		});
	}
}
