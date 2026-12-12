using MacroDeckHost.Application.Actions.Options;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Infrastructure.SystemIntegrations.Widgets;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Widgets;

namespace MacroDeckHost.Tests.UnitTests.Widgets;

[TestFixture]
public class WidgetActionTargetTests
{
	private const string SelfWidget = "22222222-2222-2222-2222-222222222222";
	private const string OtherWidget = "33333333-3333-3333-3333-333333333333";

	private static readonly string[] _iconFramingNumbers = ["iconZoom", "iconOffsetX", "iconOffsetY", "iconOpacity"];

	private FakeWidgetApi _widgets = null!;
	private WidgetIntegration _integration = null!;

	[SetUp]
	public async Task SetUp()
	{
		_widgets = new FakeWidgetApi();
		_integration = new WidgetIntegration();
		await _integration.InitializeAsync(new FakeIntegrationContext(_widgets));
	}

	[Test]
	public async Task SelfTarget_ResolvesToTheWidgetTheFlowBelongsTo()
	{
		await Execute("set-label",
			new Dictionary<string, object>
			{
				["widget"] = WidgetTargets.Self,
				["label"] = "Live"
			},
			SelfWidget);

		Assert.Multiple(() =>
		{
			Assert.That(_widgets.Applied.Single().WidgetId, Is.EqualTo(SelfWidget));
			Assert.That(_widgets.Applied.Single().Patch.Label, Is.EqualTo("Live"));
		});
	}

	[Test]
	public async Task ExplicitTarget_WinsOverTheOwningWidget()
	{
		await Execute("set-label",
			new Dictionary<string, object>
			{
				["widget"] = OtherWidget,
				["label"] = "Live"
			},
			SelfWidget);

		Assert.That(_widgets.Applied.Single().WidgetId, Is.EqualTo(OtherWidget));
	}

	[Test]
	public async Task SelfTarget_WithNoOwningWidget_DoesNothing()
	{
		await Execute("set-label",
			new Dictionary<string, object>
			{
				["widget"] = WidgetTargets.Self,
				["label"] = "Live"
			},
			null);

		Assert.That(_widgets.Applied, Is.Empty);
	}

	[Test]
	public async Task MissingTarget_FallsBackToTheOwningWidget()
	{
		await Execute("set-label",
			new Dictionary<string, object> { ["label"] = "Live" },
			SelfWidget);

		Assert.That(_widgets.Applied.Single().WidgetId, Is.EqualTo(SelfWidget));
	}

	[TestCase("current", WidgetStates.Current)]
	[TestCase("on", "on")]
	[TestCase("off", "off")]
	[TestCase("both", WidgetStates.All)]
	public async Task StateParameter_SelectsTheAppearanceToChange(string value, string expectedStateId)
	{
		await Execute("set-label",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["state"] = value,
				["label"] = "x"
			},
			SelfWidget);

		Assert.That(_widgets.Applied.Single().StateIds, Is.EqualTo(new[] { expectedStateId }));
	}

	[Test]
	public async Task UnfilledColor_LeavesThePropertyAlone()
	{
		await Execute("set-border",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["style"] = "blink",
				["color"] = string.Empty
			},
			SelfWidget);

		var patch = _widgets.Applied.Single().Patch;
		Assert.Multiple(() =>
		{
			Assert.That(patch.BorderStyle, Is.EqualTo("blink"));
			Assert.That(patch.BorderColor, Is.Null);
		});
	}

	[Test]
	public async Task UnfilledColor_OnSetBackgroundColor_LeavesThePropertyAloneAndClearsNothing()
	{
		await Execute("set-background-color",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["color"] = string.Empty
			},
			SelfWidget);

		var request = _widgets.Applied.Single();
		Assert.Multiple(() =>
		{
			Assert.That(request.Patch.BackgroundColor, Is.Null);
			Assert.That(request.ClearProperties, Is.Empty);
		});
	}

	[Test]
	public async Task ResetSentinel_OnSetBackgroundColor_ClearsRatherThanSettingTheSentinelAsAColor()
	{
		await Execute("set-background-color",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["color"] = WidgetAppearanceValues.Reset
			},
			SelfWidget);

		var request = _widgets.Applied.Single();
		Assert.Multiple(() =>
		{
			Assert.That(request.Patch.BackgroundColor, Is.Null);
			Assert.That(request.ClearProperties, Is.EqualTo(new[] { WidgetAppearanceProperty.BackgroundColor }));
		});
	}

	[Test]
	public async Task RealColor_OnSetBackgroundColor_StillSetsIt()
	{
		await Execute("set-background-color",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["color"] = "#abcdef"
			},
			SelfWidget);

		var request = _widgets.Applied.Single();
		Assert.Multiple(() =>
		{
			Assert.That(request.Patch.BackgroundColor, Is.EqualTo("#abcdef"));
			Assert.That(request.ClearProperties, Is.Empty);
		});
	}

	[Test]
	public void SetIconDisplayAction_DeclaresItsNumbersUnfilled()
	{
		var parameters = _integration.Actions.Single(a => a.Id == "set-icon-display").Parameters;

		Assert.Multiple(() =>
		{
			foreach (var name in _iconFramingNumbers)
			{
				var parameter = parameters.Single(p => p.Name == name);
				Assert.That(parameter.Type, Is.EqualTo(ActionParameterType.Number), name);
				Assert.That(parameter.DefaultValue, Is.EqualTo(WidgetActionParameters.Unchanged), name);
			}
		});
	}

	[Test]
	public async Task UnfilledIconFraming_LeavesEveryFramingPropertyAlone()
	{
		await Execute("set-icon-display",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["iconFit"] = string.Empty,
				["iconZoom"] = string.Empty,
				["iconOffsetX"] = string.Empty,
				["iconOffsetY"] = string.Empty,
				["iconOpacity"] = string.Empty
			},
			SelfWidget);

		var request = _widgets.Applied.Single();
		Assert.Multiple(() =>
		{
			Assert.That(request.Patch.IsEmpty, Is.True);
			Assert.That(request.ClearProperties, Is.Empty);
		});
	}

	[Test]
	public async Task FilledIconFraming_SetsOnlyWhatWasFilledIn()
	{
		await Execute("set-icon-display",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["iconFit"] = "cover",
				["iconZoom"] = 250d,
				["iconOffsetX"] = string.Empty,
				["iconOffsetY"] = -20d,
				["iconOpacity"] = 0d
			},
			SelfWidget);

		var patch = _widgets.Applied.Single().Patch;
		Assert.Multiple(() =>
		{
			Assert.That(patch.IconFit, Is.EqualTo("cover"));
			Assert.That(patch.IconZoom, Is.EqualTo(250));
			Assert.That(patch.IconOffsetX, Is.Null);
			Assert.That(patch.IconOffsetY, Is.EqualTo(-20));
			Assert.That(patch.IconOpacity, Is.EqualTo(0));
		});
	}

	[Test]
	public async Task ResetSentinel_OnSetIconDisplay_ClearsTheFramingAndWritesNothing()
	{
		await Execute("set-icon-display",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["iconFit"] = WidgetAppearanceValues.Reset,
				["iconZoom"] = 250d,
				["iconOpacity"] = 30d
			},
			SelfWidget);

		var request = _widgets.Applied.Single();
		Assert.Multiple(() =>
		{
			Assert.That(request.Patch.IsEmpty, Is.True);
			Assert.That(request.ClearProperties, Is.EqualTo(new[] { WidgetAppearanceProperty.IconDisplay }));
		});
	}

	[Test]
	public void SetBackgroundColorAction_ColorParameter_SupportsReset()
	{
		var color = _integration.Actions.Single(a => a.Id == "set-background-color")
			.Parameters.Single(p => p.Name == "color");

		Assert.That(color.SupportsReset, Is.True);
	}

	[Test]
	public async Task RealColor_OnSetIconColor_SetsTheIconColor()
	{
		await Execute("set-icon-color",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["color"] = "#ef4444"
			},
			SelfWidget);

		var request = _widgets.Applied.Single();
		Assert.Multiple(() =>
		{
			Assert.That(request.Patch.IconColor, Is.EqualTo("#ef4444"));
			Assert.That(request.ClearProperties, Is.Empty);
		});
	}

	[Test]
	public async Task ResetSentinel_OnSetIconColor_ClearsTheIconColor()
	{
		await Execute("set-icon-color",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["color"] = WidgetAppearanceValues.Reset
			},
			SelfWidget);

		var request = _widgets.Applied.Single();
		Assert.Multiple(() =>
		{
			Assert.That(request.Patch.IsEmpty, Is.True);
			Assert.That(request.ClearProperties, Is.EqualTo(new[] { WidgetAppearanceProperty.IconColor }));
		});
	}

	[TestCase("colorScheme=dark;motion=static")]
	[TestCase("variant=outlined")]
	[TestCase("default")]
	public async Task ChosenAppearance_OnSetIconAppearance_PinsIt(string appearance)
	{
		await Execute("set-icon-appearance",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["iconAppearance"] = appearance
			},
			SelfWidget);

		var request = _widgets.Applied.Single();
		Assert.Multiple(() =>
		{
			Assert.That(request.Patch.IconAppearance, Is.EqualTo(appearance));
			Assert.That(request.ClearProperties, Is.Empty);
		});
	}

	[Test]
	public async Task Automatic_OnSetIconAppearance_RemovesThePin()
	{
		await Execute("set-icon-appearance",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["iconAppearance"] = WidgetAppearanceValues.Reset
			},
			SelfWidget);

		var request = _widgets.Applied.Single();
		Assert.Multiple(() =>
		{
			Assert.That(request.Patch.IsEmpty, Is.True);
			Assert.That(request.ClearProperties, Is.EqualTo(new[] { WidgetAppearanceProperty.IconAppearance }));
		});
	}

	[Test]
	public void SetIconAppearance_PicksFromTheIconAppearanceOptionsSource_StartingAtAutomatic()
	{
		var parameter = _integration.Actions.Single(a => a.Id == "set-icon-appearance")
			.Parameters.Single(p => p.Name == "iconAppearance");

		Assert.Multiple(() =>
		{
			Assert.That(parameter.Type, Is.EqualTo(ActionParameterType.DynamicChoice));
			Assert.That(parameter.OptionsSourceId, Is.EqualTo(IconOptionsSourceIds.Appearances));
			Assert.That(parameter.DefaultValue, Is.EqualTo(WidgetAppearanceValues.Reset));
			Assert.That(parameter.Options!.Select(option => option.Value).First(),
				Is.EqualTo(WidgetAppearanceValues.Reset));
			Assert.That(parameter.Options!.Select(option => option.Value),
				Does.Contain("colorScheme=dark;motion=static"));
		});
	}

	[Test]
	public async Task NothingApplied_OnAnIconProviderButton_RefusesTheAppearanceLikeTheIcon()
	{
		await UseWidgets(new FakeOutcomeWidgetApi { ApplyResult = false });
		_widgets.Targets.Add(Target(SelfWidget,
			WidgetAppearanceProperty.IconAppearance,
			true));

		var result = await Execute("set-icon-appearance",
			new Dictionary<string, object> { ["widget"] = SelfWidget, ["iconAppearance"] = "colorScheme=dark" },
			SelfWidget);

		Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.PermissionDenied));
	}

	[Test]
	public async Task The_icon_actions_change_the_second_icon_when_it_is_picked()
	{
		var second = new Dictionary<string, object> { ["widget"] = SelfWidget, ["iconLayer"] = "secondary" };

		await Execute("set-icon", new Dictionary<string, object>(second) { ["iconId"] = "badge" }, SelfWidget);
		await Execute("set-icon-color", new Dictionary<string, object>(second) { ["color"] = "#ff0000" }, SelfWidget);
		await Execute("set-icon-appearance",
			new Dictionary<string, object>(second) { ["iconAppearance"] = "colorScheme=dark" },
			SelfWidget);
		await Execute("set-icon-display",
			new Dictionary<string, object>(second) { ["iconZoom"] = 40d, ["placement"] = "behind" },
			SelfWidget);

		var patches = _widgets.Applied.Select(request => request.Patch).ToList();
		Assert.That(patches,
			Is.EqualTo(new[]
			{
				new WidgetAppearancePatch { SecondaryIconId = "badge" },
				new WidgetAppearancePatch { SecondaryIconColor = "#ff0000" },
				new WidgetAppearancePatch { SecondaryIconAppearance = "colorScheme=dark" },
				new WidgetAppearancePatch { SecondaryIconZoom = 40, SecondaryIconPlacement = "behind" }
			}));
	}

	[TestCase("set-icon-color", "color", WidgetAppearanceProperty.SecondaryIconColor)]
	[TestCase("set-icon-appearance", "iconAppearance", WidgetAppearanceProperty.SecondaryIconAppearance)]
	[TestCase("set-icon-display", "iconFit", WidgetAppearanceProperty.SecondaryIconDisplay)]
	public async Task A_reset_on_the_second_icon_clears_only_the_second_icon(
		string actionId,
		string parameter,
		WidgetAppearanceProperty cleared)
	{
		await Execute(actionId,
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget, ["iconLayer"] = "secondary", [parameter] = WidgetAppearanceValues.Reset
			},
			SelfWidget);

		var request = _widgets.Applied.Single();
		Assert.Multiple(() =>
		{
			Assert.That(request.Patch.IsEmpty, Is.True);
			Assert.That(request.ClearProperties, Is.EqualTo(new[] { cleared }));
		});
	}

	[Test]
	public async Task A_flow_without_the_icon_choice_changes_the_first_icon_and_ignores_the_layer()
	{
		await Execute("set-icon-display",
			new Dictionary<string, object> { ["widget"] = SelfWidget, ["iconZoom"] = 40d, ["placement"] = "behind" },
			SelfWidget);

		Assert.That(_widgets.Applied.Single().Patch, Is.EqualTo(new WidgetAppearancePatch { IconZoom = 40 }));
	}

	[Test]
	public async Task An_icon_provider_never_refuses_a_change_to_the_second_icon()
	{
		await UseWidgets(new FakeOutcomeWidgetApi { ApplyResult = false });
		_widgets.Targets.Add(Target(SelfWidget, WidgetAppearanceProperty.SecondaryIcon, true));

		var result = await Execute("set-icon",
			new Dictionary<string, object>
				{ ["widget"] = SelfWidget, ["iconLayer"] = "secondary", ["iconId"] = "badge" },
			SelfWidget);

		Assert.That(result.ErrorCode, Is.Not.EqualTo(ActionErrorCodes.PermissionDenied));
	}

	[Test]
	public async Task A_second_icon_change_on_a_widget_without_one_is_reported_unsupported()
	{
		await UseWidgets(new FakeOutcomeWidgetApi { ApplyResult = false });
		_widgets.Targets.Add(Target(SelfWidget, WidgetAppearanceProperty.IconColor, false));

		var result = await Execute("set-icon-color",
			new Dictionary<string, object>
				{ ["widget"] = SelfWidget, ["iconLayer"] = "secondary", ["color"] = "#ff0000" },
			SelfWidget);

		Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
	}

	[TestCase("set-label-color")]
	[TestCase("set-icon-color")]
	[TestCase("set-border")]
	public void OtherWidgetColorParameters_SupportReset(string actionId)
	{
		var color = _integration.Actions.Single(a => a.Id == actionId)
			.Parameters.Single(p => p.Name == "color");

		Assert.That(color.SupportsReset, Is.True);
	}

	[TestCase("set-label", "label", "Live")]
	[TestCase("set-label-color", "color", "#ff0000")]
	[TestCase("set-font", "labelPosition", "top")]
	public async Task The_label_parameter_picks_which_label_the_action_changes(
		string actionId,
		string parameter,
		string value)
	{
		await Execute(actionId,
			new Dictionary<string, object> { ["widget"] = OtherWidget, [parameter] = value, ["labelNumber"] = "3" },
			SelfWidget);

		Assert.That(_widgets.Applied.Single().Patch.LabelNumber, Is.EqualTo(3));
	}

	[TestCase(null)]
	[TestCase("1")]
	public async Task A_flow_without_the_label_parameter_changes_the_primary_label(string? labelNumber)
	{
		var parameters = new Dictionary<string, object> { ["widget"] = OtherWidget, ["label"] = "Live" };
		if (labelNumber is not null)
		{
			parameters["labelNumber"] = labelNumber;
		}

		await Execute("set-label", parameters, SelfWidget);

		Assert.That(_widgets.Applied.Single().Patch.LabelNumber, Is.Null);
	}

	[Test]
	public void The_label_parameter_offers_every_label_a_button_can_have_and_starts_at_the_primary_one()
	{
		var parameter = _integration.Actions.Single(action => action.Id == "set-label")
			.Parameters.Single(candidate => candidate.Name == "labelNumber");

		Assert.Multiple(() =>
		{
			Assert.That(parameter.Options!.Select(option => option.Value), Is.EqualTo(new[] { "1", "2", "3", "4" }));
			Assert.That(parameter.DefaultValue, Is.EqualTo("1"));
			Assert.That(parameter.Required, Is.False);
		});
	}

	[Test]
	public async Task EmptyLabel_ClearsIt()
	{
		await Execute("set-label",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["label"] = string.Empty
			},
			SelfWidget);

		Assert.That(_widgets.Applied.Single().Patch.Label, Is.Empty);
	}

	[Test]
	public async Task Font_LeavesUnchangedFieldsAlone()
	{
		await Execute("set-font",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["fontFaceId"] = "inter-400-5-upright",
				["fontSize"] = 22d,
				["textAlign"] = string.Empty,
				["labelPosition"] = string.Empty
			},
			SelfWidget);

		var patch = _widgets.Applied.Single().Patch;
		Assert.Multiple(() =>
		{
			Assert.That(patch.FontFaceId, Is.EqualTo("inter-400-5-upright"));
			Assert.That(patch.FontSize, Is.EqualTo(22d));
			Assert.That(patch.LabelColor, Is.Null);
			Assert.That(patch.TextAlign, Is.Null);
			Assert.That(patch.LabelPosition, Is.Null);
		});
	}


	[Test]
	public void EveryAppearanceAction_AsksTheSameTwoQuestions()
	{
		// Scoped to the appearance actions specifically (set-label, set-background-color, ...) - the
		// explicit state actions added by issue #612 (set-state, toggle-state) ask a different question
		// (which state to become, not which to restyle) and are not appearance actions at all.
		var appearanceActions = _integration.Actions.OfType<WidgetAppearanceActionDefinition>().ToList();

		Assert.That(appearanceActions, Is.Not.Empty);
		Assert.Multiple(() =>
		{
			foreach (var action in appearanceActions)
			{
				var names = action.Parameters.Select(p => p.Name).ToList();
				Assert.That(names, Does.Contain("widget"), action.Id);
				Assert.That(names, Does.Contain("state"), action.Id);

				// A change is an edit now; there is no second write path left to choose (issue #312).
				Assert.That(names, Does.Not.Contain("persist"), action.Id);
			}
		});
	}

	[Test]
	public void LabelParameter_IsMultilineWithTheEditorPlaceholder()
	{
		var label = _integration.Actions.Single(a => a.Id == "set-label")
			.Parameters.Single(p => p.Name == "label");

		Assert.Multiple(() =>
		{
			Assert.That(label.Type, Is.EqualTo(ActionParameterType.String));
			Assert.That(label.Multiline, Is.True);
			Assert.That(TestLocalization.Resolve(label.Placeholder), Is.EqualTo("Button label"));
		});
	}

	[Test]
	public async Task Label_WithLineBreaksAndLiquid_RoundTripsUnchanged()
	{
		const string label = "Line one\nLine two\n{{ vars.system_cpu_usage_percent }}%";

		await Execute("set-label",
			new Dictionary<string, object>
			{
				["widget"] = SelfWidget,
				["label"] = label
			},
			SelfWidget);

		Assert.That(_widgets.Applied.Single().Patch.Label, Is.EqualTo(label));
	}

	[Test]
	public void TargetParameter_DefaultsToThisWidget()
	{
		var target = _integration.Actions[0].Parameters.Single(p => p.Name == "widget");

		Assert.Multiple(() =>
		{
			Assert.That(target.Type, Is.EqualTo(ActionParameterType.WidgetTarget));
			Assert.That(target.DefaultValue, Is.EqualTo(WidgetTargets.Self));
			Assert.That(target.OptionsSourceId, Is.EqualTo(WidgetOptionsSources.Widgets));
		});
	}

	[Test]
	public async Task ARepeatRunWithNothingToChange_OnAWidgetThatHasTheProperty_Succeeds()
	{
		_widgets.ApplyResult = false;
		_widgets.Targets.Add(Target(SelfWidget, WidgetAppearanceProperty.AccentColor));

		var result = await Execute("set-accent-color",
			new Dictionary<string, object> { ["widget"] = SelfWidget, ["color"] = "#ef4444" },
			SelfWidget);

		Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Succeeded));
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task NothingApplied_OnAnUnknownWidget_IsNotFound_AndOnOneWithoutTheProperty_IsUnsupported(
		bool reportsOutcomes)
	{
		await UseWidgets(reportsOutcomes ? new FakeOutcomeWidgetApi() : new FakeWidgetApi());
		_widgets.ApplyResult = false;
		_widgets.Targets.Add(Target(SelfWidget, WidgetAppearanceProperty.BackgroundColor));

		var unsupported = await Execute("set-accent-color",
			new Dictionary<string, object> { ["widget"] = SelfWidget, ["color"] = "#ef4444" },
			SelfWidget);
		var unknown = await Execute("set-accent-color",
			new Dictionary<string, object> { ["widget"] = OtherWidget, ["color"] = "#ef4444" },
			SelfWidget);

		Assert.Multiple(() =>
		{
			Assert.That(unsupported.Status, Is.EqualTo(ActionResultStatus.Failed));
			Assert.That(unsupported.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
			Assert.That(unknown.Status, Is.EqualTo(ActionResultStatus.Failed));
			Assert.That(unknown.ErrorCode, Is.EqualTo(ActionErrorCodes.NotFound));
		});
	}

	[Test]
	public async Task SetIconColor_OnAWidgetThatOffersTheIconColor_AppliesIt_AndOnOneThatDoesNot_IsUnsupported()
	{
		_widgets.Targets.Add(Target(SelfWidget, WidgetAppearanceProperty.IconColor));
		_widgets.Targets.Add(Target(OtherWidget, WidgetAppearanceProperty.AccentColor));

		var offered = await Execute("set-icon-color",
			new Dictionary<string, object> { ["widget"] = SelfWidget, ["color"] = "#ef4444" },
			SelfWidget);
		_widgets.ApplyResult = false;
		var unsupported = await Execute("set-icon-color",
			new Dictionary<string, object> { ["widget"] = OtherWidget, ["color"] = "#ef4444" },
			SelfWidget);

		Assert.Multiple(() =>
		{
			Assert.That(offered.Status, Is.EqualTo(ActionResultStatus.Succeeded));
			Assert.That(_widgets.Applied.First().Patch.IconColor, Is.EqualTo("#ef4444"));
			Assert.That(unsupported.Status, Is.EqualTo(ActionResultStatus.Failed));
			Assert.That(unsupported.ErrorCode, Is.EqualTo(ActionErrorCodes.InvalidParameter));
		});
	}

	[TestCase(WidgetAppearanceOutcome.Rejected, ActionErrorCodes.InvalidParameter)]
	[TestCase(WidgetAppearanceOutcome.WriteFailed, ActionErrorCodes.ProviderError)]
	public async Task ASupportedChangeThatWasNotStored_IsAFailure_NotARepeatRun(
		WidgetAppearanceOutcome outcome,
		string expectedCode)
	{
		var widgets = new FakeOutcomeWidgetApi { Outcome = outcome };
		await UseWidgets(widgets);
		widgets.Targets.Add(Target(SelfWidget, WidgetAppearanceProperty.Label));

		var result = await Execute("set-label",
			new Dictionary<string, object> { ["widget"] = SelfWidget, ["label"] = "Photos" },
			SelfWidget);

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Failed));
			Assert.That(result.ErrorCode, Is.EqualTo(expectedCode));
		});
	}

	[Test]
	public async Task NothingApplied_OnAnIconProviderButton_IsRefused_WhenTheApiReportsOutcomes()
	{
		await UseWidgets(new FakeOutcomeWidgetApi { ApplyResult = false });
		_widgets.Targets.Add(Target(SelfWidget, WidgetAppearanceProperty.Icon, true));

		var result = await Execute("set-icon",
			new Dictionary<string, object> { ["widget"] = SelfWidget, ["iconId"] = "pack.icon" },
			SelfWidget);

		Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.PermissionDenied));
	}

	private async Task UseWidgets(FakeWidgetApi widgets)
	{
		_widgets = widgets;
		_integration = new WidgetIntegration();
		await _integration.InitializeAsync(new FakeIntegrationContext(_widgets));
	}

	[Test]
	public async Task NothingApplied_OnAnIconProviderButton_IsStillRefusedRatherThanReportedDone()
	{
		_widgets.ApplyResult = false;
		_widgets.Targets.Add(Target(SelfWidget, WidgetAppearanceProperty.Icon, true));

		var result = await Execute("set-icon",
			new Dictionary<string, object> { ["widget"] = SelfWidget, ["iconId"] = "pack.icon" },
			SelfWidget);

		Assert.Multiple(() =>
		{
			Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Failed));
			Assert.That(result.ErrorCode, Is.EqualTo(ActionErrorCodes.PermissionDenied));
		});
	}

	private static WidgetTargetInfo Target(
		string widgetId,
		WidgetAppearanceProperty property,
		bool hasActiveIconProvider = false)
	{
		return new WidgetTargetInfo
		{
			Id = widgetId,
			Label = "Target",
			Location = "Main / Home",
			Type = "Widget",
			AppearanceProperties = [property],
			HasActiveIconProvider = hasActiveIconProvider
		};
	}

	private Task<ActionResult> Execute(string actionId, Dictionary<string, object> parameters, string? ownerWidgetId)
	{
		var action = _integration.Actions.Single(a => a.Id == actionId);
		return action.CreateExecutor()
			.ExecuteAsync(new ActionExecutionContext
			{
				Parameters = parameters,
				OwnerWidgetId = ownerWidgetId
			});
	}

	private class FakeWidgetApi : IWidgetApi
	{
		public List<WidgetAppearanceRequest> Applied { get; } = [];

#pragma warning disable CS0618 // Unused legacy field, kept as-is; not yet migrated to state ids.
		public List<(string WidgetId, WidgetStateSelector State)> Reset { get; } = [];
#pragma warning restore CS0618

		public bool ApplyResult { get; set; } = true;

		public List<WidgetTargetInfo> Targets { get; } = [];

		public IReadOnlyList<WidgetTargetInfo> GetWidgets()
		{
			return Targets;
		}

		public bool Exists(string widgetId)
		{
			return true;
		}

		public Task<bool> ApplyAsync(WidgetAppearanceRequest request, CancellationToken cancellationToken = default)
		{
			Applied.Add(request);
			return Task.FromResult(ApplyResult);
		}

		public Task<WidgetStateWriteResult> SetStateAsync(
			string widgetId,
			string stateId,
			CancellationToken cancellationToken = default)
		{
			return Task.FromResult(WidgetStateWriteResult.Failed(WidgetStateWriteError.NotFound));
		}

		public Task<WidgetStateWriteResult> AdvanceStateAsync(
			string widgetId,
			CancellationToken cancellationToken = default)
		{
			return Task.FromResult(WidgetStateWriteResult.Failed(WidgetStateWriteError.NotFound));
		}
	}

	private sealed class FakeOutcomeWidgetApi : FakeWidgetApi, IWidgetAppearanceOutcomeApi
	{
		public WidgetAppearanceOutcome? Outcome { get; init; }

		public async Task<WidgetAppearanceOutcome> ApplyWithOutcomeAsync(
			WidgetAppearanceRequest request,
			CancellationToken cancellationToken = default)
		{
			var applied = await ApplyAsync(request, cancellationToken);
			return Outcome ?? (applied ? WidgetAppearanceOutcome.Changed : WidgetAppearanceOutcome.Unchanged);
		}
	}

	private sealed class FakeIntegrationContext : IIntegrationContext
	{
		public FakeIntegrationContext(IWidgetApi widgets)
		{
			Widgets = widgets;
		}

		public IWidgetApi Widgets { get; }

		public MacroDeck.Sdk.Variables.IVariableApi Variables => throw new NotSupportedException();
		public MacroDeck.Sdk.Variables.IUserVariableApi UserVariables => throw new NotSupportedException();
		public MacroDeck.Sdk.ConfigFlow.IIntegrationConfig Config => throw new NotSupportedException();
		public MacroDeck.Sdk.Decks.IDeckNavigator Deck => throw new NotSupportedException();
		public MacroDeck.Sdk.Scripts.IScriptApi Scripts => throw new NotSupportedException();
		public MacroDeck.Sdk.Events.IEventPublisher Events => throw new NotSupportedException();
		public MacroDeck.Sdk.Notifications.IUserNotifier Notifications => throw new NotSupportedException();
	}
}
