using System.Text.Json.Nodes;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Domain.Widgets;

namespace MacroDeckHost.Tests.UnitTests.Widgets;

[TestFixture]
public class WidgetBatchEditJsonTests
{
	private const string Button = WidgetTypeIds.ActionButton;

	[Test]
	public void OnlyTheChangedProperty_ReachesATargetThatHoldsItsOwnValuesForTheRest()
	{
		var change = Diff(Button, """{"label":"Edited"}""", """{"label":"Edited","backgroundColor":"#ff0000"}""");
		var target = Parse("""{"label":"Mine","fontSize":20,"labelColor":"#00ff00","backgroundColor":"#111111"}""");

		Apply(Button, target, change);

		Assert.That(target.ToJsonString(),
			Is.EqualTo("""{"label":"Mine","fontSize":20,"labelColor":"#00ff00","backgroundColor":"#ff0000"}"""));
	}

	[Test]
	public void ClearedProperty_IsRemovedFromTheTarget()
	{
		var change = Diff(Button, """{"fontSize":14,"label":"A"}""", """{"label":"A"}""");
		var target = Parse("""{"fontSize":20,"label":"Mine"}""");

		Apply(Button, target, change);

		Assert.That(target.ToJsonString(), Is.EqualTo("""{"label":"Mine"}"""));
	}

	[Test]
	public void ZoomChangedAlone_LeavesTheOtherIconDisplaySettingsOfTheTarget()
	{
		var change = Diff(Button,
			"""{"iconDisplay":{"fit":"cover","zoom":100,"opacity":100}}""",
			"""{"iconDisplay":{"fit":"cover","zoom":150,"opacity":100}}""");
		var target = Parse("""{"iconDisplay":{"fit":"contain","zoom":80,"opacity":40,"offsetX":5}}""");

		Apply(Button, target, change);

		Assert.That(target["iconDisplay"]!.ToJsonString(),
			Is.EqualTo("""{"fit":"contain","zoom":150,"opacity":40,"offsetX":5}"""));
	}

	[Test]
	public void BorderColourChangedAlone_LeavesTheBorderStyleOfTheTarget()
	{
		var change = Diff(Button,
			"""{"border":{"style":"static","color":"#000000"}}""",
			"""{"border":{"style":"static","color":"#ffffff"}}""");
		var target = Parse("""{"border":{"style":"blink","color":"#123456"}}""");

		Apply(Button, target, change);

		Assert.That(target["border"]!.ToJsonString(), Is.EqualTo("""{"style":"blink","color":"#ffffff"}"""));
	}

	[TestCase("""{"label":"No icon"}""")]
	[TestCase("""{"label":"Other","icon":{"type":"custom","reference":"file.png","appearance":{"a":1}}}""")]
	public void ChangedIcon_LandsCompleteOnAMomentaryTarget(string targetData)
	{
		var change = Diff(Button,
			"""{"icon":{"type":"pack","reference":"pack/a"}}""",
			"""{"icon":{"type":"pack","reference":"pack/b"}}""");
		var target = Parse(targetData);

		Apply(Button, target, change);

		Assert.That(target["icon"]!.ToJsonString(), Is.EqualTo("""{"type":"pack","reference":"pack/b"}"""));
	}

	[Test]
	public void StyleChange_ReachesTheBaseEveryStateAndTheManualBackup()
	{
		var change = Diff(Button, """{"labelColor":"#000000"}""", """{"labelColor":"#ff0000"}""");
		var target = Parse("""
						   {"stateMode":true,"labelColor":"#111111",
						   "states":[{"id":"a","label":"A","appearance":{"labelColor":"#222222"}},{"id":"b","label":"B"}],
						   "manualStateBackup":{"states":[{"id":"m","label":"M","appearance":{"labelColor":"#333333"}}]}}
						   """);

		Apply(Button, target, change);

		Assert.Multiple(() =>
		{
			Assert.That(Text(target["labelColor"]), Is.EqualTo("#ff0000"));
			Assert.That(Text(target["states"]![0]!["appearance"]!["labelColor"]), Is.EqualTo("#ff0000"));
			Assert.That(Text(target["states"]![1]!["appearance"]!["labelColor"]), Is.EqualTo("#ff0000"));
			Assert.That(Text(target["manualStateBackup"]!["states"]![0]!["appearance"]!["labelColor"]),
				Is.EqualTo("#ff0000"));
		});
	}

	[Test]
	public void StyleEditedOnOneStateOfTheEditedButton_ReachesEveryStateOfTheTarget()
	{
		var change = Diff(Button,
			"""{"stateMode":true,"states":[{"id":"a","label":"A","appearance":{"backgroundColor":"#000000"}}]}""",
			"""{"stateMode":true,"states":[{"id":"a","label":"A","appearance":{"backgroundColor":"#00ff00"}}]}""");
		var target = Parse(
			"""{"stateMode":true,"states":[{"id":"x","label":"X"},{"id":"y","label":"Y","appearance":{}}]}""");

		Apply(Button, target, change);

		Assert.Multiple(() =>
		{
			Assert.That(change.Skipped, Is.False);
			Assert.That(Text(target["states"]![0]!["appearance"]!["backgroundColor"]), Is.EqualTo("#00ff00"));
			Assert.That(Text(target["states"]![1]!["appearance"]!["backgroundColor"]), Is.EqualTo("#00ff00"));
		});
	}

	[Test]
	public void IconAndLabelText_AreNotWrittenToAButtonWithStates_AndThatIsReported()
	{
		var change = Diff(Button,
			"""{"label":"Old","icon":{"type":"pack","reference":"pack/a"}}""",
			"""{"label":"New","icon":{"type":"pack","reference":"pack/b"}}""");
		var target = Parse("""
						   {"stateMode":true,"states":[
						   {"id":"on","label":"On","appearance":{"label":"Live","icon":{"type":"pack","reference":"pack/on"}}},
						   {"id":"off","label":"Off","appearance":{"label":"Muted","icon":{"type":"pack","reference":"pack/off"}}}]}
						   """);
		var untouched = target.ToJsonString();

		var changed = WidgetBatchEditJson.Apply(Button, target, change, out var skipped);

		Assert.Multiple(() =>
		{
			Assert.That(changed, Is.False);
			Assert.That(skipped, Is.True);
			Assert.That(target.ToJsonString(), Is.EqualTo(untouched));
		});
	}

	[Test]
	public void IconStyle_GoesToTheStatesOfAStateButton_AndToTheBaseOfAMomentaryOne()
	{
		var change = Diff(Button, """{"iconColor":"#000000"}""", """{"iconColor":"#abcdef"}""");
		var stateButton = Parse("""{"stateMode":true,"states":[{"id":"a","label":"A"}]}""");
		var momentary = Parse("""{"label":"Plain"}""");

		Apply(Button, stateButton, change);
		Apply(Button, momentary, change);

		Assert.Multiple(() =>
		{
			Assert.That(stateButton.ContainsKey("iconColor"), Is.False);
			Assert.That(Text(stateButton["states"]![0]!["appearance"]!["iconColor"]), Is.EqualTo("#abcdef"));
			Assert.That(Text(momentary["iconColor"]), Is.EqualTo("#abcdef"));
		});
	}

	[Test]
	public void StateSetupProvidersAndExtraLabels_AreNeverWritten_AndThatIsReported()
	{
		var change = Diff(Button,
			"""{"label":"A","stateMode":false}""",
			"""
			{"label":"A","stateMode":true,"states":[{"id":"n","label":"New"}],"activeStateId":"n",
			"stateProvider":{"blockId":"b"},"iconProvider":{"blockId":"b"},"extraLabels":[{"id":"x","label":"Extra"}]}
			""");
		var target = Parse("""{"label":"Mine"}""");

		var changed = WidgetBatchEditJson.Apply(Button, target, change, out _);

		Assert.Multiple(() =>
		{
			Assert.That(change.Skipped, Is.True);
			Assert.That(change.IsEmpty, Is.True);
			Assert.That(changed, Is.False);
			Assert.That(target.ToJsonString(), Is.EqualTo("""{"label":"Mine"}"""));
		});
	}

	[Test]
	public void AddedAction_IsAppendedToTheSameTrigger_WithNewIds_AndExistingActionsStay()
	{
		var change = Diff(WidgetTypeIds.Slider,
			"""{"flows":[{"triggerId":"onShortPress","triggerType":"onShortPress","children":[{"id":"e1","label":"Edited own"}]}]}""",
			"""
			{"flows":[{"triggerId":"onShortPress","triggerType":"onShortPress","children":[
			{"id":"e1","label":"Edited own"},
			{"id":"n1","label":"Added","branches":[{"id":"br","children":[{"id":"n2","label":"Nested"}]}]}]}]}
			""");
		var target = Parse(
			"""{"color":"#00ff00","flows":[{"triggerId":"onShortPress","triggerType":"onShortPress","children":[{"id":"t1","label":"Target own"}]}]}""");

		Apply(WidgetTypeIds.Slider, target, change);

		var children = target["flows"]![0]!["children"]!.AsArray();
		var added = children[1]!;
		Assert.Multiple(() =>
		{
			Assert.That(change.Skipped, Is.False);
			Assert.That(target["flows"]!.AsArray(), Has.Count.EqualTo(1));
			Assert.That(children, Has.Count.EqualTo(2));
			Assert.That(children[0]!.ToJsonString(), Is.EqualTo("""{"id":"t1","label":"Target own"}"""));
			Assert.That(Text(added["label"]), Is.EqualTo("Added"));
			Assert.That(Text(added["id"]), Is.Not.EqualTo("n1"));
			Assert.That(Text(added["branches"]![0]!["id"]), Is.Not.EqualTo("br"));
			Assert.That(Text(added["branches"]![0]!["children"]![0]!["id"]), Is.Not.EqualTo("n2"));
			Assert.That(Text(target["color"]), Is.EqualTo("#00ff00"));
		});
	}

	[Test]
	public void AddedAction_KeepsTheStoredStringFormOfTheTargetsFlows()
	{
		var change = Diff(Button,
			"""{"flows":[]}""",
			"""{"flows":[{"triggerId":"onLongPress","triggerType":"onLongPress","children":[{"id":"n1","label":"Added"}]}]}""");
		var target = Parse(
			"""{"flows":"[{\"triggerId\":\"onShortPress\",\"triggerType\":\"onShortPress\",\"children\":[{\"id\":\"t1\"}]}]"}""");

		Apply(Button, target, change);

		var flows = JsonNode.Parse(Text(target["flows"])!)!.AsArray();
		Assert.Multiple(() =>
		{
			Assert.That(flows, Has.Count.EqualTo(2));
			Assert.That(flows[0]!["children"]!.ToJsonString(), Is.EqualTo("""[{"id":"t1"}]"""));
			Assert.That(Text(flows[1]!["triggerType"]), Is.EqualTo("onLongPress"));
			Assert.That(Text(flows[1]!["children"]![0]!["label"]), Is.EqualTo("Added"));
		});
	}

	[Test]
	public void ActionAddedToAnEventTrigger_OnlyJoinsAFlowForTheSameEvent()
	{
		var change = Diff(Button,
			"""{"flows":[]}""",
			"""
			{"flows":[{"triggerId":"ev1","triggerType":"onEvent","event":{"providerId":"p","eventId":"started"},
			"children":[{"id":"n1","label":"Added"}]}]}
			""");
		var target = Parse("""
						   {"flows":[{"triggerId":"ev1","triggerType":"onEvent","event":{"providerId":"p","eventId":"stopped"},
						   "children":[{"id":"t1"}]}]}
						   """);

		Apply(Button, target, change);

		var flows = target["flows"]!.AsArray();
		Assert.Multiple(() =>
		{
			Assert.That(flows, Has.Count.EqualTo(2));
			Assert.That(flows[0]!["children"]!.AsArray(), Has.Count.EqualTo(1));
			Assert.That(Text(flows[1]!["event"]!["eventId"]), Is.EqualTo("started"));
			Assert.That(Text(flows[1]!["triggerId"]), Is.Not.EqualTo("ev1"));
		});
	}

	[TestCase(
		"""{"flows":[{"triggerId":"onShortPress","triggerType":"onShortPress","children":[{"id":"e1","label":"Renamed"}]}]}""")]
	[TestCase("""{"flows":[{"triggerId":"onShortPress","triggerType":"onShortPress","children":[]}]}""")]
	[TestCase(
		"""{"flows":[{"triggerId":"onShortPress","triggerType":"onShortPress","children":[{"id":"e1","label":"Own","children":[{"id":"n1"}]}]}]}""")]
	public void ChangesToExistingActions_AreNotApplied_AndThatIsReported(string edited)
	{
		var change = Diff(Button,
			"""{"flows":[{"triggerId":"onShortPress","triggerType":"onShortPress","children":[{"id":"e1","label":"Own"}]}]}""",
			edited);

		Assert.Multiple(() =>
		{
			Assert.That(change.Skipped, Is.True);
			Assert.That(change.IsEmpty, Is.True);
		});
	}

	[Test]
	public void FlowsStoredAsStringOnTheEditedWidget_AreNotAChangeByThemselves()
	{
		var change = Diff(Button,
			"""{"flows":"[{\"triggerId\":\"onShortPress\",\"triggerType\":\"onShortPress\",\"children\":[{\"id\":\"e1\"}]}]"}""",
			"""{"flows":[{"triggerId":"onShortPress","triggerType":"onShortPress","children":[{"id":"e1"}]}]}""");

		Assert.Multiple(() =>
		{
			Assert.That(change.IsEmpty, Is.True);
			Assert.That(change.Skipped, Is.False);
		});
	}

	[Test]
	public void ObjectThatNamesItsType_IsReplacedAsAWhole()
	{
		var change = Diff(WidgetTypeIds.Slider,
			"""{"icon":{"type":"pack","reference":"pack/a"}}""",
			"""{"icon":{"type":"pack","reference":"pack/b"}}""");
		var target = Parse("""{"icon":{"type":"custom","reference":"x.png","appearance":{"a":1}},"color":"#00ff00"}""");

		Apply(WidgetTypeIds.Slider, target, change);

		Assert.That(target.ToJsonString(),
			Is.EqualTo("""{"icon":{"type":"pack","reference":"pack/b"},"color":"#00ff00"}"""));
	}

	[Test]
	public void FieldChangedInsideANestedObject_LeavesTheOtherFieldsOfTheTarget()
	{
		var change = Diff(WidgetTypeIds.Slider,
			"""{"gauge":{"min":0,"max":100,"unit":"%","scale":{"step":1,"ticks":5}}}""",
			"""{"gauge":{"min":0,"max":200,"unit":"%","scale":{"step":1,"ticks":10}}}""");
		var target = Parse("""{"gauge":{"min":-50,"max":50,"unit":"C","scale":{"step":5,"ticks":2}}}""");

		Apply(WidgetTypeIds.Slider, target, change);

		Assert.Multiple(() =>
		{
			Assert.That(target.ToJsonString(),
				Is.EqualTo("""{"gauge":{"min":-50,"max":200,"unit":"C","scale":{"step":5,"ticks":10}}}"""));
			Assert.That(change.Skipped, Is.False);
		});
	}

	[Test]
	public void FieldChangedInsideANestedObject_ReachesATargetThatLacksTheObject()
	{
		var change = Diff(WidgetTypeIds.Slider, """{"gauge":{"max":100}}""", """{"gauge":{"max":200}}""");
		var target = Parse("""{"color":"#00ff00"}""");

		Apply(WidgetTypeIds.Slider, target, change);

		Assert.That(target.ToJsonString(), Is.EqualTo("""{"color":"#00ff00","gauge":{"max":200}}"""));
	}

	[TestCase("""{"gauges":[{"variable":"cpu","color":"#000000"}]}""",
		"""{"gauges":[{"variable":"cpu","color":"#ff0000"}]}""")]
	[TestCase("""{"gauges":[]}""", """{"gauges":[{"variable":"cpu"}]}""")]
	[TestCase("""{"gauges":[{"variable":"cpu"}]}""", """{}""")]
	[TestCase("""{"chart":{"thresholds":[1]}}""", """{"chart":{"thresholds":[1,2]}}""")]
	public void ChangedList_IsNotWrittenToTheTarget_AndThatIsReported(string baseline, string edited)
	{
		var change = Diff(WidgetTypeIds.Slider, baseline, edited);
		var target = Parse("""{"gauges":[{"variable":"ram","color":"#00ff00"}],"chart":{"thresholds":[9]}}""");

		Apply(WidgetTypeIds.Slider, target, change);

		Assert.Multiple(() =>
		{
			Assert.That(target.ToJsonString(),
				Is.EqualTo("""{"gauges":[{"variable":"ram","color":"#00ff00"}],"chart":{"thresholds":[9]}}"""));
			Assert.That(change.Skipped, Is.True);
		});
	}

	[Test]
	public void ChangedList_DoesNotHoldBackAFieldChangedBesideIt()
	{
		var change = Diff(WidgetTypeIds.Slider,
			"""{"chart":{"max":100,"thresholds":[1]}}""",
			"""{"chart":{"max":200,"thresholds":[1,2]}}""");
		var target = Parse("""{"chart":{"max":50,"thresholds":[9]}}""");

		Apply(WidgetTypeIds.Slider, target, change);

		Assert.Multiple(() =>
		{
			Assert.That(target.ToJsonString(), Is.EqualTo("""{"chart":{"max":200,"thresholds":[9]}}"""));
			Assert.That(change.Skipped, Is.True);
		});
	}

	[Test]
	public void DifferentValuesOnTwoStates_CannotBothReachEveryState_AndThatIsReported()
	{
		var change = Diff(Button,
			"""{"stateMode":true,"states":[{"id":"a","label":"A"},{"id":"b","label":"B"}]}""",
			"""
			{"stateMode":true,"states":[
			{"id":"a","label":"A","appearance":{"backgroundColor":"#ff0000"}},
			{"id":"b","label":"B","appearance":{"backgroundColor":"#0000ff"}}]}
			""");

		Assert.That(change.Skipped, Is.True);
	}

	[Test]
	public void TheSameValueOnTheBaseAndOnAState_IsOneChange_AndNothingIsReported()
	{
		var change = Diff(Button,
			"""{"stateMode":true,"states":[{"id":"a","label":"A"}]}""",
			"""
			{"stateMode":true,"backgroundColor":"#ff0000",
			"states":[{"id":"a","label":"A","appearance":{"backgroundColor":"#ff0000"}}]}
			""");

		Assert.Multiple(() =>
		{
			Assert.That(change.Keys, Has.Count.EqualTo(1));
			Assert.That(change.Skipped, Is.False);
		});
	}

	[Test]
	public void ADifferentValueOnTheBaseAndOnAState_IsReported()
	{
		var change = Diff(Button,
			"""{"stateMode":true,"states":[{"id":"a","label":"A"}]}""",
			"""
			{"stateMode":true,"backgroundColor":"#ff0000",
			"states":[{"id":"a","label":"A","appearance":{"backgroundColor":"#0000ff"}}]}
			""");

		Assert.That(change.Skipped, Is.True);
	}

	[Test]
	public void ReorderedStates_AreNotApplied_AndThatIsReported()
	{
		var change = Diff(Button,
			"""{"stateMode":true,"states":[{"id":"a","label":"A"},{"id":"b","label":"B"}]}""",
			"""{"stateMode":true,"states":[{"id":"b","label":"B"},{"id":"a","label":"A"}]}""");

		Assert.Multiple(() =>
		{
			Assert.That(change.Keys, Is.Empty);
			Assert.That(change.Skipped, Is.True);
		});
	}

	[Test]
	public void PickingAnotherStateToStyle_IsNotAChangeThatWasLeftOut()
	{
		var change = Diff(Button,
			"""{"stateMode":true,"activeStateId":"a","states":[{"id":"a","label":"A"},{"id":"b","label":"B"}]}""",
			"""
			{"stateMode":true,"activeStateId":"b","states":[
			{"id":"a","label":"A"},{"id":"b","label":"B","appearance":{"backgroundColor":"#ff0000"}}]}
			""");
		var target = Parse("""{"stateMode":true,"states":[{"id":"x","label":"X"},{"id":"y","label":"Y"}]}""");

		var skipped = WidgetBatchEditJson.Apply(Button, target, change, out var leftOut) && leftOut;

		Assert.Multiple(() =>
		{
			Assert.That(change.Skipped, Is.False);
			Assert.That(skipped, Is.False);
			Assert.That(Text(target["states"]![0]!["appearance"]!["backgroundColor"]), Is.EqualTo("#ff0000"));
			Assert.That(Text(target["states"]![1]!["appearance"]!["backgroundColor"]), Is.EqualTo("#ff0000"));
			Assert.That(target.ContainsKey("activeStateId"), Is.False);
		});
	}

	private static WidgetBatchChange Diff(string type, string baseline, string edited)
	{
		return WidgetBatchEditJson.Diff(type, Parse(baseline), Parse(edited));
	}

	private static void Apply(string type, JsonObject target, WidgetBatchChange change)
	{
		WidgetBatchEditJson.Apply(type, target, change, out _);
	}

	private static JsonObject Parse(string json)
	{
		return JsonNode.Parse(json)!.AsObject();
	}

	private static string? Text(JsonNode? node)
	{
		return node?.GetValue<string>();
	}
}
