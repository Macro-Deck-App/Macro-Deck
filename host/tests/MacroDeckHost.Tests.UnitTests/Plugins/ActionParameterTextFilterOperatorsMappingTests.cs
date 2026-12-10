using System.Text.Json;
using MacroDeck.Plugin.Protocol.Capabilities.Actions;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Application.Plugins.Capabilities.Mapping;
using MacroDeckHost.Application.Ui.Transport.Messages.Actions;
using MacroDeckHost.Ui;
using ActionParameterType = MacroDeck.Sdk.Actions.ActionParameterType;

namespace MacroDeckHost.Tests.UnitTests.Plugins;

[TestFixture]
public class ActionParameterTextFilterOperatorsMappingTests
{
	[Test]
	public void A_parameter_from_a_plugin_that_predates_the_setting_leaves_it_to_its_type()
	{
		var parameter
			= ActionParameterMapper.ToDomain(new ActionParameterDto { Name = "scene", Type = "DynamicChoice" });

		Assert.That(parameter.TextFilterOperators, Is.Null);
	}

	[TestCase(true)]
	[TestCase(false)]
	public void A_plugin_parameter_keeps_its_choice_both_ways(bool offered)
	{
		var declared = new ActionParameter
			{ Name = "scene", Type = ActionParameterType.DynamicChoice, TextFilterOperators = offered };

		var dto = ActionParameterMapper.ToDto(declared);

		Assert.Multiple(() =>
		{
			Assert.That(dto.TextFilterOperators, Is.EqualTo(offered));
			Assert.That(ActionParameterMapper.ToDomain(dto).TextFilterOperators, Is.EqualTo(offered));
		});
	}

	[Test]
	public void The_editor_sees_the_setting_only_on_a_parameter_that_made_a_choice()
	{
		var plain = JsonSerializer.Serialize(ActionParameterDefMapper.Map(ActionParameter.DynamicChoice("scene")),
			UiWebSocketProtocol.Json);
		var withheld = JsonSerializer.Serialize(ActionParameterDefMapper.Map(new ActionParameter
				{ Name = "pattern", Type = ActionParameterType.String, TextFilterOperators = false }),
			UiWebSocketProtocol.Json);

		Assert.Multiple(() =>
		{
			Assert.That(plain, Does.Not.Contain("textFilterOperators"));
			Assert.That(withheld, Does.Contain("\"textFilterOperators\":false"));
		});
	}
}
