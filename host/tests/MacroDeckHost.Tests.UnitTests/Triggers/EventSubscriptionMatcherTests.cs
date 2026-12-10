using System.Globalization;
using System.Text.Json;
using MacroDeckHost.Application.Triggers;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Identity;
using MacroDeck.Sdk.Widgets;

namespace MacroDeckHost.Tests.UnitTests.Triggers;

[TestFixture]
public class EventSubscriptionMatcherTests
{
	private static readonly EventDefinitionDescriptor _sceneChanged = new(QualifiedId.Parse("obs::scene-changed"),
		"obs",
		"OBS Studio",
		true,
		new EventDefinition
		{
			Id = "scene-changed",
			Name = "Scene Changed",
			ConfigurationParameters = [ActionParameter.Text("sceneName", "Scene")],
			PayloadParameters = [ActionParameter.Text("sceneName", "Scene")]
		});

	private static readonly EventDefinitionDescriptor _valueChanged = new(QualifiedId.Parse("var::value-changed"),
		"var",
		"Variables",
		true,
		new EventDefinition
		{
			Id = "value-changed",
			Name = "Variable Changed",
			ConfigurationParameters = [ActionParameter.Number("value", "Value")],
			PayloadParameters = [ActionParameter.Number("value", "Value")]
		});

	private static readonly EventDefinitionDescriptor _targetedSceneChanged = new(
		QualifiedId.Parse("obs::scene-changed"),
		"obs",
		"OBS Studio",
		true,
		new EventDefinition
		{
			Id = "scene-changed",
			Name = "Scene Changed",
			ConfigurationParameters =
			[
				ActionParameter.Text("configuration", required: true),
				ActionParameter.Text("sceneName")
			],
			PayloadParameters =
			[
				ActionParameter.Text("configuration", required: true),
				ActionParameter.Text("sceneName")
			]
		});

	private static EventSubscriptionMatcher Matcher()
	{
		return new EventSubscriptionMatcher(new ActionConditionEvaluator(Renderer()));
	}

	private static VariableTemplateRenderer Renderer(params VariableEntity[] vars)
	{
		var registry = new VariableRegistry();
		foreach (var v in vars)
		{
			registry.Upsert(v);
		}

		return new VariableTemplateRenderer(registry);
	}

	private static VariableContext Context(
		IReadOnlyDictionary<string, object?> eventParameters,
		params VariableEntity[] vars)
	{
		return Renderer(vars)
			.CreateContextAsync(VariableScope.Global, null)
			.GetAwaiter()
			.GetResult()
			.WithEvent(eventParameters);
	}

	private static EventConfigurationValue Config(string json, string? op = null)
	{
		return new EventConfigurationValue(JsonElement.Parse(json), op);
	}

	private static EventSubscription Subscription(string? configuredScene, string? filterJson = null, string? op = null)
	{
		var configuration = new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal);
		if (configuredScene is not null)
		{
			configuration["sceneName"] = Config($"\"{configuredScene}\"", op);
		}

		JsonElement? filter = filterJson is null
			? null
			: JsonElement.Parse(filterJson);

		return new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			"obs::scene-changed",
			configuration,
			filter);
	}

	private static Dictionary<string, object?> Payload(string sceneName)
	{
		return new Dictionary<string, object?>(StringComparer.Ordinal) { ["sceneName"] = sceneName };
	}

	private static EventOccurrence Occurrence(string sceneName, EventTarget? target = null)
	{
		return new EventOccurrence("obs::scene-changed", Payload(sceneName), target);
	}

	private static EventSubscription NumericSubscription(JsonElement configuredValue, string? op = null)
	{
		var configuration = new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal)
		{
			["value"] = new(configuredValue, op)
		};

		return new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			"var::value-changed",
			configuration,
			null);
	}

	private static Dictionary<string, object?> NumericPayload(double value)
	{
		return new Dictionary<string, object?>(StringComparer.Ordinal) { ["value"] = value };
	}

	private static EventOccurrence NumericOccurrence(double value, EventTarget? target = null)
	{
		return new EventOccurrence("var::value-changed", NumericPayload(value), target);
	}

	// B2-B5: state operator filters on the "sceneName" payload parameter, configured by operator alone (no
	// configured value).
	private static EventSubscription StateFilterSubscription(string op, string configuredJson = "null")
	{
		var configuration = new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal)
		{
			["sceneName"] = Config(configuredJson, op)
		};

		return new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			"obs::scene-changed",
			configuration,
			null);
	}

	private static Dictionary<string, object?> Omitted()
	{
		return new Dictionary<string, object?>(StringComparer.Ordinal);
	}

	private const string EditorCombo = """{"modifiers":["Ctrl","Shift"],"key":"F3"}""";

	private const string ReorderedCombo = """{"key":"F3","modifiers":["Shift","Ctrl"]}""";

	private static readonly EventDefinitionDescriptor _hotkeyPressed = new(QualifiedId.Parse("hotkey::pressed"),
		"hotkey",
		"Hotkey",
		true,
		new EventDefinition
		{
			Id = "pressed",
			Name = "Hotkey Pressed",
			ConfigurationParameters = [ActionParameter.KeyboardCombo("combo", "Combo")],
			PayloadParameters = [ActionParameter.KeyboardCombo("combo", "Combo")]
		});

	private static EventSubscription ComboSubscription(string configuredJson, string? op = null)
	{
		return new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			"hotkey::pressed",
			new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal)
			{
				["combo"] = Config(configuredJson, op)
			},
			null);
	}

	private static bool ComboMatches(string configuredJson, object? published, string? op = null)
	{
		return Matcher()
			.Matches(ComboSubscription(configuredJson, op),
				_hotkeyPressed,
				Context(new Dictionary<string, object?>(StringComparer.Ordinal) { ["combo"] = published }));
	}

	[TestCase(EditorCombo)]
	[TestCase(ReorderedCombo)]
	[TestCase("""{"key":"F3","modifiers":["Ctrl","Shift"]}""")]
	[TestCase("""{"modifiers":["Shift","Ctrl"],"key":"F3"}""")]
	[TestCase("""{"key":"f3","modifiers":["ctrl","shift"]}""")]
	public void A_combo_trigger_matches_the_same_combo_published_in_any_order(string published)
	{
		Assert.That(ComboMatches(EditorCombo, published), Is.True);
	}

	[Test]
	public void A_combo_configured_as_a_json_string_is_not_quick_rejected_for_a_reordered_combo()
	{
		var subscription = ComboSubscription(JsonSerializer.Serialize(EditorCombo));
		var occurrence = new EventOccurrence("hotkey::pressed",
			new Dictionary<string, object?>(StringComparer.Ordinal) { ["combo"] = ReorderedCombo });

		Assert.Multiple(() =>
		{
			Assert.That(EventSubscriptionMatcher.QuickReject(subscription, occurrence), Is.False);
			Assert.That(Matcher().Matches(subscription, _hotkeyPressed, Context(occurrence.Parameters)), Is.True);
		});
	}

	[Test]
	public void A_combo_configured_with_modifiers_in_click_order_matches_the_recorded_order()
	{
		Assert.That(ComboMatches("""{"modifiers":["Shift","Ctrl"],"key":"F3"}""", EditorCombo), Is.True);
	}

	[Test]
	public void A_combo_trigger_matches_a_combo_published_as_a_structured_value()
	{
		var element = JsonElement.Parse(ReorderedCombo);
		var dictionary = new Dictionary<string, object?>
		{
			["key"] = "F3",
			["modifiers"] = new List<object?> { "Shift", "Ctrl" }
		};

		Assert.Multiple(() =>
		{
			Assert.That(ComboMatches(EditorCombo, element), Is.True);
			Assert.That(ComboMatches(EditorCombo, dictionary), Is.True);
		});
	}

	[TestCase("""{"modifiers":["Ctrl","Shift"],"key":"F4"}""")]
	[TestCase("""{"modifiers":["Ctrl"],"key":"F3"}""")]
	[TestCase("""{"modifiers":["Ctrl","Shift","Alt"],"key":"F3"}""")]
	[TestCase("{}")]
	[TestCase("""{"foo":1}""")]
	[TestCase("Ctrl+Shift+F3")]
	public void A_combo_trigger_does_not_match_a_different_combo(string published)
	{
		Assert.That(ComboMatches(EditorCombo, published), Is.False);
	}

	[Test]
	public void A_not_equal_combo_trigger_compares_combos_regardless_of_order()
	{
		Assert.Multiple(() =>
		{
			Assert.That(ComboMatches(EditorCombo, ReorderedCombo, "!="), Is.False);
			Assert.That(ComboMatches(EditorCombo, """{"modifiers":["Ctrl"],"key":"F3"}""", "!="), Is.True);
		});
	}

	[TestCase("""{"modifiers":["Ctrl"],"key":"Minus"}""", """{"modifiers":["Ctrl"],"key":"-"}""")]
	[TestCase("""{"modifiers":["Ctrl"],"key":"-"}""", """{"modifiers":["Ctrl"],"key":"Minus"}""")]
	[TestCase("""{"modifiers":["Meta"],"key":"F3"}""", """{"modifiers":["Cmd"],"key":"F3"}""")]
	[TestCase("""{"modifiers":["Win"],"key":"F3"}""", """{"modifiers":["Command"],"key":"F3"}""")]
	[TestCase("""{"modifiers":["Alt"],"key":"Escape"}""", """{"modifiers":["Option"],"key":"Esc"}""")]
	[TestCase("""{"modifiers":["Ctrl","Shift"],"key":"Enter"}""",
		"""{"modifiers":["shift","Control"],"key":"Return"}""")]
	[TestCase("""{"modifiers":["AltGr"],"key":"q"}""", """{"modifiers":["Alt"],"key":"Q"}""")]
	[TestCase("""{"modifiers":["Ctrl"],"key":"5"}""", """{"modifiers":["Ctrl"],"key":"D5"}""")]
	[TestCase("""{"modifiers":["Hyper"],"key":"LaunchMail"}""", """{"modifiers":["hyper"],"key":"launchmail"}""")]
	public void A_combo_trigger_matches_the_same_combo_spelled_with_equivalent_names(
		string configured,
		string published)
	{
		Assert.That(ComboMatches(configured, published), Is.True);
	}

	[TestCase("""{"modifiers":["Ctrl"],"key":"Minus"}""", """{"modifiers":["Ctrl"],"key":"="}""")]
	[TestCase("""{"modifiers":["Ctrl"],"key":"Minus"}""", """{"modifiers":["RightCtrl"],"key":"-"}""")]
	[TestCase("""{"modifiers":["Ctrl"],"key":"Minus"}""", """{"modifiers":["Ctrl","Hyper"],"key":"Minus"}""")]
	[TestCase("""{"modifiers":["Hyper"],"key":"LaunchMail"}""", """{"modifiers":["Hyper"],"key":"LaunchApp1"}""")]
	public void A_combo_trigger_does_not_match_a_different_key_behind_a_known_name(string configured, string published)
	{
		Assert.That(ComboMatches(configured, published), Is.False);
	}

	[Test]
	public void A_not_equal_combo_trigger_treats_equivalent_names_as_the_same_combo()
	{
		Assert.That(ComboMatches("""{"modifiers":["Ctrl"],"key":"Minus"}""",
				"""{"modifiers":["Ctrl"],"key":"-"}""",
				"!="),
			Is.False);
	}

	[Test]
	public void A_hotkey_trigger_matches_the_same_hotkey_spelled_with_equivalent_names()
	{
		var hotkey = new EventDefinitionDescriptor(QualifiedId.Parse("hotkey::held"),
			"hotkey",
			"Hotkey",
			true,
			new EventDefinition
			{
				Id = "held",
				Name = "Hotkey Held",
				ConfigurationParameters = [ActionParameter.Hotkey("hotkey", "Hotkey")],
				PayloadParameters = [ActionParameter.Hotkey("hotkey", "Hotkey")]
			});
		var subscription = new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			"hotkey::held",
			new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal)
			{
				["hotkey"] = Config("""{"modifiers":["Ctrl"],"key":"Minus","code":"Minus"}""")
			},
			null);

		Assert.That(Matcher()
				.Matches(subscription,
					hotkey,
					Context(new Dictionary<string, object?>(StringComparer.Ordinal)
					{
						["hotkey"] = """{"modifiers":["Control"],"key":"-"}"""
					})),
			Is.True);
	}

	[Test]
	public void A_text_parameter_holding_combo_json_is_still_compared_verbatim()
	{
		var subscription = new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			"obs::scene-changed",
			new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal)
			{
				["sceneName"] = Config(EditorCombo)
			},
			null);

		Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Payload(ReorderedCombo))), Is.False);
	}

	[Test]
	public void IsNotEmpty_filter_matches_only_a_non_empty_delivered_parameter()
	{
		var subscription = StateFilterSubscription("isNotEmpty");

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Payload("Live"))), Is.True);
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Payload(""))), Is.False);
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Omitted())), Is.False);
		});
	}

	[Test]
	public void IsEmpty_filter_matches_only_an_empty_delivered_parameter()
	{
		var subscription = StateFilterSubscription("isEmpty");

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Payload("Live"))), Is.False);
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Payload(""))), Is.True);
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Omitted())), Is.False);
		});
	}

	[Test]
	public void IsNotAvailable_filter_matches_only_an_omitted_parameter()
	{
		var subscription = StateFilterSubscription("isNotAvailable");

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Payload("Live"))), Is.False);
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Payload(""))), Is.False);
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Omitted())), Is.True);
		});
	}

	// B3 - isolated and named for the behaviour it changes: an isNotAvailable filter matches an occurrence
	// that omits the parameter entirely, where an equality filter on the same shape never would.
	[Test]
	public void IsNotAvailable_filter_matches_when_the_occurrence_omits_the_parameter_entirely()
	{
		var subscription = StateFilterSubscription("isNotAvailable");

		Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Omitted())), Is.True);
	}

	[Test]
	public void An_equality_filter_does_not_match_when_the_occurrence_omits_the_parameter()
	{
		var subscription = Subscription("Live");

		Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Omitted())), Is.False);
	}

	// B4 - a state operator on a different parameter must not rescue a subscription that failed the
	// required-configuration guard.
	[Test]
	public void A_state_filter_on_a_different_parameter_does_not_rescue_a_missing_required_configuration()
	{
		var configuration = new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal)
		{
			["sceneName"] = Config("null", "isNotAvailable")
		};
		var subscription = new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			"obs::scene-changed",
			configuration,
			null);

		Assert.That(Matcher().Matches(subscription, _targetedSceneChanged, Context(Omitted())), Is.False);
	}

	// B5 - Matches and QuickReject must not drift: whenever Matches is true, QuickReject must be false.
	[Test]
	public void QuickReject_never_rejects_an_occurrence_that_Matches_a_state_filter()
	{
		string[] stateOperators = ["isEmpty", "isNotEmpty", "isAvailable", "isNotAvailable"];
		(string Label, string Json)[] configuredShapes = [("absent", "null"), ("leftover literal", "\"Live\"")];
		(string Label, Dictionary<string, object?> Payload)[] occurrenceShapes =
		[
			("present Live", new Dictionary<string, object?>(StringComparer.Ordinal) { ["sceneName"] = "Live" }),
			("present empty", new Dictionary<string, object?>(StringComparer.Ordinal) { ["sceneName"] = "" }),
			("absent", Omitted())
		];

		foreach (var op in stateOperators)
		{
			foreach (var (configuredLabel, configuredJson) in configuredShapes)
			{
				foreach (var (occurrenceLabel, payload) in occurrenceShapes)
				{
					var subscription = StateFilterSubscription(op, configuredJson);
					var matches = Matcher().Matches(subscription, _sceneChanged, Context(payload));
					var occurrence = new EventOccurrence("obs::scene-changed", payload, null);
					var quickReject = EventSubscriptionMatcher.QuickReject(subscription, occurrence);

					if (matches)
					{
						Assert.That(quickReject,
							Is.False,
							$"{op} / configured={configuredLabel} / occurrence={occurrenceLabel}: "
							+ "Matches was true but QuickReject rejected it");
					}
				}
			}
		}

		// The load-bearing row, spelled out as literals: a leftover literal "Live" configured under isEmpty,
		// with an occurrence that actually delivers "" - Matches must fire and QuickReject must not have
		// pre-emptively rejected it based on the stale literal.
		var literalSubscription = StateFilterSubscription("isEmpty", "\"Live\"");
		var literalOccurrence = Occurrence("");
		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(literalSubscription, _sceneChanged, Context(Payload(""))), Is.True);
			Assert.That(EventSubscriptionMatcher.QuickReject(literalSubscription, literalOccurrence), Is.False);
		});
	}

	[Test]
	public void An_unset_configuration_parameter_matches_every_occurrence()
	{
		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(Subscription(null), _sceneChanged, Context(Payload("Live"))), Is.True);
			Assert.That(Matcher().Matches(Subscription(""), _sceneChanged, Context(Payload("Break"))), Is.True);
		});
	}

	[Test]
	public void A_configured_parameter_narrows_to_a_matching_occurrence()
	{
		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(Subscription("Live"), _sceneChanged, Context(Payload("Live"))), Is.True);
			Assert.That(Matcher().Matches(Subscription("Live"), _sceneChanged, Context(Payload("Break"))), Is.False);
		});
	}

	[Test]
	public void A_required_target_never_treats_a_legacy_empty_selection_as_a_wildcard()
	{
		var aId = Guid.NewGuid().ToString("D");
		var bId = Guid.NewGuid().ToString("D");

		EventSubscription Targeted(string? configuration)
		{
			var values = new Dictionary<string, EventConfigurationValue>();
			if (configuration is not null)
			{
				values["configuration"] = Config($"\"{configuration}\"");
			}

			values["sceneName"] = Config("\"\"");
			return new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
				"t1",
				"obs::scene-changed",
				values,
				null);
		}

		var aPayload = new Dictionary<string, object?>
		{
			["configuration"] = aId,
			["sceneName"] = "Live"
		};
		var bPayload = new Dictionary<string, object?>
		{
			["configuration"] = bId,
			["sceneName"] = "Break"
		};

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(Targeted(null), _targetedSceneChanged, Context(aPayload)), Is.False);
			Assert.That(Matcher().Matches(Targeted(string.Empty), _targetedSceneChanged, Context(aPayload)), Is.False);
			Assert.That(Matcher().Matches(Targeted(aId), _targetedSceneChanged, Context(aPayload)), Is.True);
			Assert.That(Matcher().Matches(Targeted(aId), _targetedSceneChanged, Context(bPayload)), Is.False);
		});
	}

	[Test]
	public void A_configuration_parameter_may_be_a_variable_reference()
	{
		var target = new VariableEntity
		{
			Id = Guid.NewGuid(),
			Name = "target_scene",
			Scope = VariableScope.Global,
			Type = VariableType.Text,
			Classification = VariableClassification.User,
			Value = "Live"
		};

		var configuration = new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal)
		{
			["sceneName"] = Config("""{"$var":"target_scene"}""")
		};
		var subscription = new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			"obs::scene-changed",
			configuration,
			null);

		var matcher = new EventSubscriptionMatcher(new ActionConditionEvaluator(Renderer(target)));

		Assert.That(matcher.Matches(subscription, _sceneChanged, Context(Payload("Live"), target)), Is.True);
	}

	[Test]
	public void A_filter_expression_is_evaluated_with_the_payload_in_scope()
	{
		const string filter =
			"""{"kind":"compare","id":"c1","left":{"$event":"sceneName"},"operator":"startsWith","right":"Br"}""";

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(Subscription(null, filter), _sceneChanged, Context(Payload("Break"))),
				Is.True);
			Assert.That(Matcher().Matches(Subscription(null, filter), _sceneChanged, Context(Payload("Live"))),
				Is.False);
		});
	}

	[Test]
	public void A_configured_parameter_and_a_filter_must_both_hold()
	{
		const string filter =
			"""{"kind":"compare","id":"c1","left":{"$event":"sceneName"},"operator":"==","right":"Break"}""";

		Assert.That(Matcher().Matches(Subscription("Live", filter), _sceneChanged, Context(Payload("Live"))),
			Is.False);
	}

	[Test]
	public void A_configuration_parameter_with_no_matching_payload_parameter_does_not_filter()
	{
		var descriptor = _sceneChanged with
		{
			Definition = new EventDefinition
			{
				Id = "scene-changed",
				Name = "Scene Changed",
				ConfigurationParameters = [ActionParameter.Text("everySeconds")],
				PayloadParameters = []
			}
		};

		var configuration = new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal)
		{
			["everySeconds"] = Config("30")
		};
		var subscription = new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			"obs::scene-changed",
			configuration,
			null);

		Assert.That(Matcher().Matches(subscription, descriptor, Context(Payload("Live"))), Is.True);
	}

	[Test]
	public void QuickReject_rejects_a_literal_that_cannot_match()
	{
		Assert.That(EventSubscriptionMatcher.QuickReject(Subscription("Live"), Occurrence("Break")), Is.True);
	}

	[Test]
	public void QuickReject_accepts_a_matching_or_unfiltered_subscription()
	{
		Assert.Multiple(() =>
		{
			Assert.That(EventSubscriptionMatcher.QuickReject(Subscription("Live"), Occurrence("Live")), Is.False);
			Assert.That(EventSubscriptionMatcher.QuickReject(Subscription(null), Occurrence("Break")), Is.False);
			Assert.That(EventSubscriptionMatcher.QuickReject(Subscription(""), Occurrence("Break")), Is.False);
		});
	}

	[TestCase(null)]
	[TestCase("==")]
	[TestCase(">")]
	[TestCase("<")]
	public void QuickReject_never_rejects_a_variable_reference(string? op)
	{
		var configuration = new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal)
		{
			["sceneName"] = Config("""{"$var":"target_scene"}""", op)
		};
		var subscription = new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			"obs::scene-changed",
			configuration,
			null);

		Assert.That(EventSubscriptionMatcher.QuickReject(subscription, Occurrence("Break")), Is.False);
	}

	[Test]
	public void QuickReject_never_rejects_a_targeted_occurrence()
	{
		var target = new EventTarget(EventTriggerOwner.ForWidget(Guid.NewGuid()), "t1");
		var occurrence = Occurrence("Break", target);

		Assert.That(EventSubscriptionMatcher.QuickReject(Subscription("Live"), occurrence), Is.False);
	}

	[Test]
	public void QuickReject_never_rejects_a_liquid_template()
	{
		var target = new VariableEntity
		{
			Id = Guid.NewGuid(),
			Name = "target_scene",
			Scope = VariableScope.Global,
			Type = VariableType.Text,
			Classification = VariableClassification.User,
			Value = "Live"
		};

		var subscription = Subscription("{{ vars.target_scene }}");
		var matcher = new EventSubscriptionMatcher(new ActionConditionEvaluator(Renderer(target)));

		Assert.Multiple(() =>
		{
			Assert.That(EventSubscriptionMatcher.QuickReject(subscription, Occurrence("Live")), Is.False);
			Assert.That(matcher.Matches(subscription, _sceneChanged, Context(Payload("Live"), target)), Is.True);

			Assert.That(EventSubscriptionMatcher.QuickReject(subscription, Occurrence("Break")), Is.False);
			Assert.That(matcher.Matches(subscription, _sceneChanged, Context(Payload("Break"), target)), Is.False);
		});
	}

	[Test]
	public void QuickReject_ignores_configuration_that_is_not_a_payload_parameter()
	{
		var configuration = new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal)
		{
			["expression"] = Config("\"0 9 * * *\"")
		};
		var subscription = new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			"time::cron",
			configuration,
			null);

		Assert.That(EventSubscriptionMatcher.QuickReject(subscription, Occurrence("Break")), Is.False);
	}

	[TestCase("==", 50, 50, true)]
	[TestCase("==", 50, 60, false)]
	[TestCase("!=", 50, 60, true)]
	[TestCase("!=", 50, 50, false)]
	[TestCase(">", 50, 60, true)]
	[TestCase(">", 50, 50, false)]
	[TestCase(">", 50, 40, false)]
	[TestCase("<", 50, 40, true)]
	[TestCase("<", 50, 50, false)]
	[TestCase(">=", 50, 50, true)]
	[TestCase(">=", 50, 49, false)]
	[TestCase("<=", 50, 50, true)]
	[TestCase("<=", 50, 51, false)]
	public void Matches_and_QuickReject_agree_on_every_operator(
		string op,
		double configured,
		double actual,
		bool shouldMatch)
	{
		foreach (var configuredAsString in new[] { false, true })
		{
			var configuredJson = configuredAsString
				? $"\"{configured.ToString(CultureInfo.InvariantCulture)}\""
				: configured.ToString(CultureInfo.InvariantCulture);
			var configuredValue = JsonElement.Parse(configuredJson);

			var subscription = NumericSubscription(configuredValue, op);
			var occurrence = NumericOccurrence(actual);
			var context = Context(NumericPayload(actual));

			Assert.Multiple(() =>
			{
				Assert.That(Matcher().Matches(subscription, _valueChanged, context),
					Is.EqualTo(shouldMatch),
					$"Matches disagreed for {op} (configured as string: {configuredAsString})");
				Assert.That(EventSubscriptionMatcher.QuickReject(subscription, occurrence),
					Is.EqualTo(!shouldMatch),
					$"QuickReject disagreed for {op} (configured as string: {configuredAsString})");
			});
		}
	}

	[Test]
	public void Configured_greater_than_fifty_fires_for_the_payload_being_greater_not_the_configured_value()
	{
		var subscription = NumericSubscription(JsonElement.Parse("50"), ">");

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(subscription, _valueChanged, Context(NumericPayload(60))), Is.True);
			Assert.That(Matcher().Matches(subscription, _valueChanged, Context(NumericPayload(40))), Is.False);
		});
	}

	[Test]
	public void An_absent_operator_still_means_equality()
	{
		var subscription = NumericSubscription(JsonElement.Parse("50"));

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(subscription, _valueChanged, Context(NumericPayload(50))), Is.True);
			Assert.That(Matcher().Matches(subscription, _valueChanged, Context(NumericPayload(60))), Is.False);
			Assert.That(EventSubscriptionMatcher.QuickReject(subscription, NumericOccurrence(50)), Is.False);
			Assert.That(EventSubscriptionMatcher.QuickReject(subscription, NumericOccurrence(60)), Is.True);
		});
	}

	[Test]
	[SetCulture("de-DE")]
	public void A_filter_reads_a_payload_number_as_invariant_text()
	{
		var subscription = Subscription(null,
			"""{ "kind": "compare", "left": { "$event": "value" }, "operator": "contains", "right": "1.5" }""");

		Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(NumericPayload(1.5))), Is.True);
	}

	[Test]
	[SetCulture("de-DE")]
	public void A_filter_reads_a_numeric_variable_as_its_stored_text()
	{
		var subscription = Subscription(null,
			"""{ "kind": "compare", "left": { "$var": "threshold" }, "operator": "contains", "right": "1.50" }""");
		var threshold = new VariableEntity
		{
			Id = Guid.NewGuid(),
			Name = "threshold",
			Scope = VariableScope.Global,
			Type = VariableType.Numeric,
			Classification = VariableClassification.User,
			Value = "1.50"
		};

		Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Payload("Live"), threshold)), Is.True);
	}

	[TestCase(">")]
	[TestCase("<")]
	[TestCase(">=")]
	public void An_unset_value_matches_every_occurrence_whatever_the_operator(string op)
	{
		var subscription = NumericSubscription(JsonElement.Parse("\"\""), op);

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(subscription, _valueChanged, Context(NumericPayload(1))), Is.True);
			Assert.That(EventSubscriptionMatcher.QuickReject(subscription, NumericOccurrence(1)), Is.False);
		});
	}

	[Test]
	public void An_unknown_operator_falls_back_to_equality_rather_than_never_firing()
	{
		var configuration = new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal)
		{
			["value"] = new(JsonElement.Parse("50"), "≥")
		};
		var subscription = new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			"var::value-changed",
			configuration,
			null);

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(subscription, _valueChanged, Context(NumericPayload(50))), Is.True);
			Assert.That(Matcher().Matches(subscription, _valueChanged, Context(NumericPayload(60))), Is.False);
		});
	}

	[Test]
	public void A_greater_than_operator_against_a_non_numeric_payload_falls_back_to_an_ordinal_string_compare()
	{
		var subscription = Subscription("Live", op: ">");

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Payload("Zulu"))), Is.True);
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Payload("Break"))), Is.False);
		});
	}

	private static readonly EventDefinitionDescriptor _itemOpened = new(QualifiedId.Parse("feeds::item-opened"),
		"feeds",
		"Feeds",
		true,
		new EventDefinition
		{
			Id = "item-opened",
			Name = "Item Opened",
			ConfigurationParameters = [ActionParameter.WidgetTarget("widget", "Widget")],
			PayloadParameters = [ActionParameter.Text("widget", "Widget")]
		});

	private static EventSubscription WidgetSubscription(string configuredWidget, string? op = null)
	{
		var configuration = new Dictionary<string, EventConfigurationValue>(StringComparer.Ordinal)
		{
			["widget"] = Config(JsonSerializer.Serialize(configuredWidget), op)
		};

		return new EventSubscription(EventTriggerOwner.ForWidget(Guid.NewGuid()),
			"t1",
			"feeds::item-opened",
			configuration,
			null);
	}

	private static Dictionary<string, object?> WidgetPayload(Guid widgetId)
	{
		return new Dictionary<string, object?>(StringComparer.Ordinal) { ["widget"] = widgetId.ToString() };
	}

	[Test]
	public void This_widget_matches_an_event_from_the_widget_whose_flow_is_listening_and_no_other()
	{
		var own = Guid.NewGuid();
		var other = Guid.NewGuid();
		var subscription = WidgetSubscription(WidgetTargets.Self);

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(subscription, _itemOpened, Context(WidgetPayload(own)), own), Is.True);
			Assert.That(Matcher().Matches(subscription, _itemOpened, Context(WidgetPayload(other)), own), Is.False);
			Assert.That(EventSubscriptionMatcher.QuickReject(subscription,
					new EventOccurrence("feeds::item-opened", WidgetPayload(own), null)),
				Is.False);
		});
	}

	[Test]
	public void This_widget_compares_widget_ids_regardless_of_their_spelling()
	{
		var own = Guid.NewGuid();
		var payload = new Dictionary<string, object?>(StringComparer.Ordinal)
		{
			["widget"] = own.ToString("B").ToUpperInvariant()
		};

		var matched = Matcher().Matches(WidgetSubscription(WidgetTargets.Self), _itemOpened, Context(payload), own);

		Assert.That(matched, Is.True);
	}

	[Test]
	public void An_automation_left_on_the_default_widget_runs_for_every_widget()
	{
		var subscription = WidgetSubscription(WidgetTargets.Self);

		var matched = Matcher().Matches(subscription, _itemOpened, Context(WidgetPayload(Guid.NewGuid())));

		Assert.That(matched, Is.True);
	}

	[Test]
	public void A_widget_picked_by_id_still_matches_only_that_widget()
	{
		var picked = Guid.NewGuid();
		var subscription = WidgetSubscription(picked.ToString());

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(subscription, _itemOpened, Context(WidgetPayload(picked)), Guid.NewGuid()),
				Is.True);
			Assert.That(Matcher().Matches(subscription, _itemOpened, Context(WidgetPayload(Guid.NewGuid())), picked),
				Is.False);
		});
	}

	[Test]
	public void A_text_parameter_holding_the_self_sentinel_is_compared_as_text()
	{
		var subscription = Subscription(WidgetTargets.Self);

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Payload("$self")), Guid.NewGuid()),
				Is.True);
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Payload("Live")), Guid.NewGuid()),
				Is.False);
		});
	}

	[TestCase("contains", "Music", "Music Scene", true)]
	[TestCase("contains", "Music", "Late Night Music", true)]
	[TestCase("contains", "Music", "Gameplay", false)]
	[TestCase("contains", "music", "Music Scene", false)]
	[TestCase("startsWith", "Som", "Something - App", true)]
	[TestCase("startsWith", "Som", "The Something", false)]
	[TestCase("startsWith", "som", "Something - App", false)]
	public void A_text_operator_filter_matches_part_of_the_delivered_text(
		string op,
		string configured,
		string delivered,
		bool expected)
	{
		var subscription = Subscription(configured, op: op);

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(subscription, _sceneChanged, Context(Payload(delivered))),
				Is.EqualTo(expected));
			Assert.That(EventSubscriptionMatcher.QuickReject(subscription, Occurrence(delivered)),
				Is.EqualTo(!expected));
		});
	}

	[Test]
	public void A_text_operator_filter_matches_digits_as_text()
	{
		var subscription = NumericSubscription(JsonElement.Parse("\"12\""), "startsWith");

		Assert.Multiple(() =>
		{
			Assert.That(Matcher().Matches(subscription, _valueChanged, Context(NumericPayload(123))), Is.True);
			Assert.That(Matcher().Matches(subscription, _valueChanged, Context(NumericPayload(312))), Is.False);
		});
	}
}
