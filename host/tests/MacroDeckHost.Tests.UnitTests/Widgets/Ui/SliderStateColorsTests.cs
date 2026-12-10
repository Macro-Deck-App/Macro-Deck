using System.Text.Json;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Testing;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Application.Variables.Colors;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using MacroDeckHost.Widgets.Slider;

namespace MacroDeckHost.Tests.UnitTests.Widgets.Ui;

[TestFixture]
public class SliderStateColorsTests
{
	private const string Configured = "#00ff00";
	private const string Muted = "#ff0000";
	private const string Loud = "#0000ff";

	private static readonly object[] _mutedState = [new { id = "m", name = "Muted", color = Muted }];

	[Test]
	public async Task A_slider_without_state_colours_renders_exactly_as_before()
	{
		var plain = await OpenAsync(new { color = Configured, showValue = true }, MutedVariable(true));
		var disabled = await OpenAsync(new
			{
				color = Configured,
				showValue = true,
				stateColorsEnabled = false,
				stateColors = _mutedState,
				stateColorMapping = Mapping(Rule("m", WhenMuted()))
			},
			MutedVariable(true));

		var plainTree = UiCanonicalJsonOf(plain.Session);
		var disabledTree = UiCanonicalJsonOf(disabled.Session);
		await plain.Session.DisposeAsync();
		await disabled.Session.DisposeAsync();

		Assert.That(disabledTree, Is.EqualTo(plainTree));
	}

	[Test]
	public async Task A_muted_slider_opens_in_the_state_colour_and_follows_the_variable_live()
	{
		var opened = await OpenAsync(MutedData(), MutedVariable(true));

		var atOpen = LevelColor(opened.Session);
		opened.Set("muted", "false");
		var unmuted = LevelColor(opened.Session);
		opened.Set("muted", "true");
		var mutedAgain = LevelColor(opened.Session);
		await opened.Session.DisposeAsync();

		Assert.Multiple(() =>
		{
			Assert.That(atOpen, Is.EqualTo(Muted));
			Assert.That(unmuted, Is.EqualTo(Configured));
			Assert.That(mutedAgain, Is.EqualTo(Muted));
		});
	}

	[Test]
	public async Task A_condition_on_the_sliders_own_widget_variable_follows_it_live()
	{
		var widgetId = Guid.NewGuid();
		var own = MutedVariable(false);
		own.Scope = VariableScope.Widget;
		own.ScopeRefId = widgetId.ToString();
		var opened = await OpenAsync(MutedData(), widgetId, own);

		var before = LevelColor(opened.Session);
		own.Value = "true";
		opened.Notifier.Publish("muted");
		var after = LevelColor(opened.Session);
		await opened.Session.DisposeAsync();

		Assert.Multiple(() =>
		{
			Assert.That(before, Is.EqualTo(Configured));
			Assert.That(after, Is.EqualTo(Muted));
		});
	}

	[Test]
	public async Task A_picked_state_wins_over_color_thresholds()
	{
		var opened = await OpenAsync(MutedData(true), MutedVariable(true));

		var muted = LevelColor(opened.Session);
		opened.Set("muted", "false");
		var thresholds = LevelColor(opened.Session);
		await opened.Session.DisposeAsync();

		Assert.Multiple(() =>
		{
			Assert.That(muted, Is.EqualTo(Muted));
			Assert.That(thresholds, Is.Not.EqualTo(Muted).And.Not.EqualTo(Configured));
		});
	}

	[Test]
	public async Task The_first_matching_rule_wins_and_a_rule_to_the_slider_colour_keeps_its_own_look()
	{
		var data = new
		{
			color = Configured,
			stateColorsEnabled = true,
			stateColors = new object[] { new { id = "m", color = Muted }, new { id = "l", color = Loud } },
			stateColorMapping = Mapping(Rule(SliderStateColors.DefaultStateId, WhenMuted()),
				Rule("l", Compare("volume", ">", 80)),
				Rule("m", Compare("volume", ">", 50)))
		};
		var opened = await OpenAsync(data, MutedVariable(true), Variable("volume", VariableType.Numeric, "90"));

		var mutedAndLoud = LevelColor(opened.Session);
		opened.Set("muted", "false");
		var loud = LevelColor(opened.Session);
		await opened.Session.DisposeAsync();

		Assert.Multiple(() =>
		{
			Assert.That(mutedAndLoud, Is.EqualTo(Configured));
			Assert.That(loud, Is.EqualTo(Loud));
		});
	}

	[TestCase(null)]
	[TestCase("")]
	[TestCase("default")]
	[TestCase("gone")]
	public async Task Without_a_matching_rule_a_fallback_naming_no_state_keeps_the_sliders_own_colour(
		string? fallback)
	{
		var opened = await OpenAsync(new
			{
				color = Configured,
				stateColorsEnabled = true,
				stateColors = _mutedState,
				stateColorMapping = new { rules = new[] { Rule("m", WhenMuted()) }, fallbackStateId = fallback }
			},
			MutedVariable(false));

		var colour = LevelColor(opened.Session);
		await opened.Session.DisposeAsync();

		Assert.That(colour, Is.EqualTo(Configured));
	}

	[Test]
	public async Task Without_a_matching_rule_a_fallback_naming_a_state_applies_it()
	{
		var opened = await OpenAsync(new
			{
				color = Configured,
				stateColorsEnabled = true,
				stateColors = new object[] { new { id = "m", color = Muted }, new { id = "l", color = Loud } },
				stateColorMapping = new { rules = new[] { Rule("m", WhenMuted()) }, fallbackStateId = "l" }
			},
			MutedVariable(false));

		var colour = LevelColor(opened.Session);
		await opened.Session.DisposeAsync();

		Assert.That(colour, Is.EqualTo(Loud));
	}

	[Test]
	public void A_state_with_only_an_icon_colour_tints_the_icon_and_leaves_the_track_alone()
	{
		var host = Render(new { color = Configured, iconColor = "#111111" },
			new SliderStateColor("m", "Muted", null, Muted),
			out var stateColor);

		var picked = (host.ById("slider.track").Text("levelColor"), host.ById("slider.header.lead.icon").Text("tint"));
		stateColor.Value = null;
		var unpicked = (host.ById("slider.track").Text("levelColor"),
			host.ById("slider.header.lead.icon").Text("tint"));

		Assert.Multiple(() =>
		{
			Assert.That(picked, Is.EqualTo((Configured, Muted)));
			Assert.That(unpicked, Is.EqualTo((Configured, "#111111")));
		});
	}

	[Test]
	public void A_picked_state_wins_over_set_accent_color_and_the_accent_returns_once_it_is_no_longer_picked()
	{
		var config = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(new { color = Configured }));
		var accent = new UiState<string?>(config.Color);
		var stateColor = new UiState<SliderStateColor?>(new SliderStateColor("m", "Muted", Muted, null));
		var host = UiTestHost.Render(SliderWidgetView.Build(config,
				new UiState<SliderWidgetReadout>(new SliderWidgetReadout(true, 0, 100, 0, 42)),
				null,
				[],
				accentColor: accent,
				stateColor: stateColor),
			new UiSurface { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared });

		accent.Value = Loud;
		var picked = host.ById("slider.track").Text("levelColor");
		stateColor.Value = null;
		var unpicked = host.ById("slider.track").Text("levelColor");

		Assert.Multiple(() =>
		{
			Assert.That(picked, Is.EqualTo(Muted));
			Assert.That(unpicked, Is.EqualTo(Loud));
		});
	}

	[Test]
	public void A_colour_only_save_keeps_a_slider_with_state_colours_equal_but_a_mapping_change_does_not()
	{
		var stored = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(MutedData()));
		var resaved = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(MutedData()));
		var remapped = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(MutedData(muted: false)));

		Assert.Multiple(() =>
		{
			Assert.That(stored with { Color = "#123456" }, Is.EqualTo(resaved with { Color = "#123456" }));
			Assert.That(remapped, Is.Not.EqualTo(stored));
		});
	}

	[Test]
	public void A_state_colour_may_come_from_a_color_variable()
	{
		var registry = new VariableRegistry();
		registry.Upsert(Variable("alert", VariableType.Color, "#ab0000"));
		var data = JsonSerializer.Serialize(new
		{
			stateColorsEnabled = true,
			stateColors = new object[] { new { id = "m", color = "{{ vars.alert | color }}" } },
			stateColorMapping = Mapping(Rule("m", WhenMuted()))
		});

		var resolved = new ColorReferenceResolver(registry).ResolveData(data, null);
		var config = SliderWidgetData.Parse(JsonElement.Parse(resolved!));

		Assert.That(config.StateColors!.States[0].Color, Is.EqualTo("#ab0000"));
	}

	[Test]
	public void The_state_fields_appear_only_while_colour_by_state_is_on()
	{
		var host = RenderConfig(new { });

		var offMapping = host.FindById(SliderStateColors.MappingKey);
		host.ById(SliderStateColors.EnabledKey).Change(true);

		Assert.Multiple(() =>
		{
			Assert.That(offMapping, Is.Null);
			Assert.That(host.FindById(SliderStateColors.MappingKey), Is.Not.Null);
			Assert.That(AddButton(host), Is.Not.Null);
		});
	}

	[Test]
	public void The_mapping_offers_default_after_the_states_and_a_fresh_mapping_falls_back_to_it()
	{
		var host = RenderConfig(new { stateColorsEnabled = true, stateColors = _mutedState });

		var mapping = host.ById(SliderStateColors.MappingKey);
		var options = mapping.Property(UiConfigProperties.States)!.Value.EnumerateArray()
			.Select(option => option.GetProperty("value").GetString())
			.ToList();
		var fallback = mapping.Property(UiConfigProperties.Value)!.Value.GetProperty("fallbackStateId").GetString();

		Assert.Multiple(() =>
		{
			Assert.That(options, Is.EqualTo(new[] { "m", SliderStateColors.DefaultStateId }));
			Assert.That(fallback, Is.EqualTo(SliderStateColors.DefaultStateId));
		});
	}

	[Test]
	public void An_edited_mapping_is_what_the_editor_stores()
	{
		var host = RenderConfig(new { stateColorsEnabled = true, stateColors = _mutedState });
		var edited = JsonSerializer.SerializeToElement(new
			{ rules = new[] { Rule("m", WhenMuted()) }, fallbackStateId = "m" });

		host.ById(SliderStateColors.MappingKey).Change(edited);
		var stored = host.ById(SliderStateColors.MappingKey).Property(UiConfigProperties.Value)!.Value;

		Assert.Multiple(() =>
		{
			Assert.That(stored.GetProperty("fallbackStateId").GetString(), Is.EqualTo("m"));
			Assert.That(stored.GetProperty("rules")[0].GetProperty("stateId").GetString(), Is.EqualTo("m"));
		});
	}

	[Test]
	public void Deleting_a_state_drops_its_rules_and_returns_its_fallback_to_the_slider_colour()
	{
		var host = RenderConfig(new
		{
			stateColorsEnabled = true,
			stateColors = new object[] { new { id = "m", color = Muted }, new { id = "l", color = Loud } },
			stateColorMapping = new
			{
				rules = new[] { Rule("m", WhenMuted()), Rule("l", Compare("volume", ">", 80)) },
				fallbackStateId = "m"
			}
		});

		host.ByType("button").Single(button => button.Id.Contains("name-m", StringComparison.Ordinal)).Activate();
		var mapping = host.ById(SliderStateColors.MappingKey).Property(UiConfigProperties.Value)!.Value;

		Assert.Multiple(() =>
		{
			Assert.That(mapping.GetProperty("rules")
					.EnumerateArray()
					.Select(rule => rule.GetProperty("stateId").GetString()),
				Is.EqualTo(new[] { "l" }));
			Assert.That(mapping.GetProperty("fallbackStateId").GetString(),
				Is.EqualTo(SliderStateColors.DefaultStateId));
		});
	}

	[Test]
	public void Deleting_asks_first_only_for_a_state_the_mapping_uses()
	{
		var host = RenderConfig(new
		{
			stateColorsEnabled = true,
			stateColors = new object[] { new { id = "m", color = Muted }, new { id = "l", color = Loud } },
			stateColorMapping = Mapping(Rule("m", WhenMuted()))
		});

		var asks = host.ByType("button")
			.Where(button => button.Id.EndsWith(".delete", StringComparison.Ordinal))
			.ToDictionary(button => button.Id.Contains("name-m", StringComparison.Ordinal) ? "m" : "l",
				button => button.Property(UiConfigProperties.ConfirmMessage) is not null);

		Assert.That(asks, Is.EquivalentTo(new Dictionary<string, bool> { ["m"] = true, ["l"] = false }));
	}

	[Test]
	public void Adding_states_stops_at_the_cap()
	{
		var states = Enumerable.Range(0, SliderStateColors.MaxStates - 1)
			.Select(index => new { id = $"s{index}", color = Muted })
			.ToArray();
		var host = RenderConfig(new { stateColorsEnabled = true, stateColors = states });

		AddButton(host)!.Activate();
		var full = AddButton(host);
		var stored = host.ById(SliderStateColors.StatesKey).Property(UiConfigProperties.Value)!.Value;

		Assert.Multiple(() =>
		{
			Assert.That(full, Is.Null);
			Assert.That(stored.GetArrayLength(), Is.EqualTo(SliderStateColors.MaxStates));
		});
	}

	[Test]
	public void The_stored_state_keys_validate_against_the_slider_schema()
	{
		var provider = new WidgetDataSchemaProvider(new WidgetTypeRegistry(new RecordingMediator()));
		Assert.That(provider.TryGet(WidgetTypeIds.Slider, out var schema), Is.True);

		var errors = WidgetDataSchema.Validate(schema!, JsonSerializer.SerializeToElement(MutedData()));

		Assert.That(errors, Is.Empty);
	}

	private static object MutedData(bool thresholdsEnabled = false, bool muted = true)
	{
		return new
		{
			color = Configured,
			thresholdsEnabled,
			stateColorsEnabled = true,
			stateColors = _mutedState,
			stateColorMapping = Mapping(Rule("m", WhenMuted(muted)))
		};
	}

	private static object Mapping(params object[] rules)
	{
		return new { rules, fallbackStateId = SliderStateColors.DefaultStateId };
	}

	private static object Rule(string stateId, object when)
	{
		return new { id = $"rule-{stateId}", stateId, when };
	}

	private static Dictionary<string, object> WhenMuted(bool muted = true)
	{
		return Compare("muted", "==", muted);
	}

	private static Dictionary<string, object> Compare(string variable, string op, object right)
	{
		return new Dictionary<string, object>
		{
			["kind"] = "compare",
			["left"] = new Dictionary<string, string> { ["$var"] = variable },
			["operator"] = op,
			["right"] = right
		};
	}

	private static VariableEntity MutedVariable(bool muted)
	{
		return Variable("muted", VariableType.Boolean, muted ? "true" : "false");
	}

	private static VariableEntity Variable(string name, VariableType type, string value)
	{
		return new VariableEntity
		{
			Id = Guid.NewGuid(),
			Name = name,
			Scope = VariableScope.Global,
			Type = type,
			Classification = VariableClassification.User,
			Value = value,
			UpdatedAt = DateTime.UtcNow
		};
	}

	private static Task<OpenedSlider> OpenAsync(object data, params VariableEntity[] variables)
	{
		return OpenAsync(data, Guid.NewGuid(), variables);
	}

	private static async Task<OpenedSlider> OpenAsync(object data, Guid widgetId, params VariableEntity[] variables)
	{
		var registry = new VariableRegistry();

		foreach (var variable in variables)
		{
			registry.Upsert(variable);
		}

		var notifier = new VariableChangeNotifier();
		var provider = SliderWidgetSessionTests.ProviderWith(registry, notifier);
		var surface = new UiSurface
		{
			Kind = UiSurfaceKinds.Widget,
			SessionMode = UiSessionModes.Shared,
			Attributes = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
			{
				[UiWidgetSurfaceAttributes.Data] = JsonSerializer.SerializeToElement(data),
				[UiWidgetSurfaceAttributes.WidgetId] = JsonSerializer.SerializeToElement(widgetId.ToString())
			}
		};

		var session = await provider.CreateSessionAsync(new UiSessionRequest { Surface = surface, UiModelVersion = 1 },
			CancellationToken.None);

		return new OpenedSlider(session!, registry, notifier);
	}

	private static string? LevelColor(IUiSession session)
	{
		return Walk(session.BuildTree().Root)
			.Single(node => node.Type == UiComponents.Slider)
			.Properties
			.TryGetValue("levelColor", out var color)
			? color.GetString()
			: null;
	}

	private static string UiCanonicalJsonOf(IUiSession session)
	{
		return MacroDeck.Ui.Model.Serialization.UiCanonicalJson.Serialize(session.BuildTree().Root);
	}

	private static IEnumerable<UiNode> Walk(UiNode node)
	{
		return node.Children.SelectMany(Walk).Prepend(node);
	}

	private static UiTestHost Render(
		object data,
		SliderStateColor picked,
		out UiState<SliderStateColor?> stateColor)
	{
		var config = SliderWidgetData.Parse(JsonSerializer.SerializeToElement(data));
		var state = new UiState<SliderWidgetReadout>(new SliderWidgetReadout(true, 0, 100, 0, 42));
		stateColor = new UiState<SliderStateColor?>(picked);
		var element = SliderWidgetView.Build(config,
			state,
			new UiResource { ResourceId = "icon-1" },
			[],
			stateColor: stateColor);

		return UiTestHost.Render(element,
			new UiSurface { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared });
	}

	private static UiTestNode? AddButton(UiTestHost host)
	{
		return host.ByType("button")
			.SingleOrDefault(button => button.Id.EndsWith(".addStateColor", StringComparison.Ordinal));
	}

	private static UiTestHost RenderConfig(object data)
	{
		return UiTestHost.Render(SliderWidgetConfigView.Build(JsonSerializer.SerializeToElement(data),
			new VariableRegistry(),
			new Devices.Surfaces.StubIconPackCache(),
			new TestFontCatalog()));
	}

	private sealed record OpenedSlider(IUiSession Session, VariableRegistry Registry, VariableChangeNotifier Notifier)
	{
		public void Set(string name, string value)
		{
			Registry.FindByName(VariableScope.Global, null, name)!.Value = value;
			Notifier.Publish(name);
		}
	}
}
