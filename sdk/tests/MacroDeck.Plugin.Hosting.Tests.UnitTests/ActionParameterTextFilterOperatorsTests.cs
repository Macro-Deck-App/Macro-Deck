using MacroDeck.Plugin.Hosting.Capabilities.Actions;
using MacroDeck.Sdk.Actions;

namespace MacroDeck.Plugin.Hosting.Tests.UnitTests;

[TestFixture]
public class ActionParameterTextFilterOperatorsTests
{
	[Test]
	public void An_event_parameter_announces_text_operators_only_when_the_plugin_decides()
	{
		var plain = ActionParameterMapper.ToDto(ActionParameter.DynamicChoice("scene"));
		var offered = ActionParameterMapper.ToDto(new ActionParameter
			{ Name = "scene", Type = ActionParameterType.DynamicChoice, TextFilterOperators = true });
		var withheld = ActionParameterMapper.ToDto(new ActionParameter
			{ Name = "pattern", Type = ActionParameterType.String, TextFilterOperators = false });

		Assert.Multiple(() =>
		{
			Assert.That(plain.TextFilterOperators, Is.Null);
			Assert.That(offered.TextFilterOperators, Is.True);
			Assert.That(withheld.TextFilterOperators, Is.False);
		});
	}
}
