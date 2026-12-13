using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Plugin.Protocol.Capabilities.ConfigFlow;
using MacroDeck.Plugin.Protocol.Serialization;

namespace MacroDeck.Plugin.Protocol.Tests.UnitTests.Capabilities;

[TestFixture]
public class ConfigFlowStepActionWireTests
{
	[Test]
	public void A_step_from_a_plugin_that_predates_actions_reads_as_having_none()
	{
		var step = JsonSerializer.Deserialize<ConfigFlowStepDto>("""{"stepId":"pick","fields":[]}""",
			PluginProtocolJson.Options)!;

		Assert.That(step.Actions, Is.Empty);
	}

	[Test]
	public void A_host_that_predates_actions_still_reads_a_step_that_declares_them()
	{
		var json = JsonSerializer.Serialize(new ConfigFlowStepDto
			{
				StepId = "pick",
				Fields = [],
				Actions = [new ConfigFlowStepActionDto { Id = "rescan", Label = "Search again" }]
			},
			PluginProtocolJson.Options);

		var previous = JsonSerializer.Deserialize<PreviousConfigFlowStepDto>(json, PluginProtocolJson.Options)!;

		Assert.That(previous.StepId, Is.EqualTo("pick"));
	}

	private sealed record PreviousConfigFlowStepDto
	{
		public required string StepId { get; init; }

		public LocalizedText? Title { get; init; }
	}
}
