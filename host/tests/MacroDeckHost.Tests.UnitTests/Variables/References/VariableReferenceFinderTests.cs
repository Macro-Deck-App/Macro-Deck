using System.Text.Json;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Application.Actions.Options;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Triggers;
using MacroDeckHost.Application.Triggers.Providers;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Application.Variables.References;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Variables.References;

[TestFixture]
internal sealed class VariableReferenceFinderTests
{
	private const string VariablesIntegration = "app.test.variables";

	private VariableRegistry _variables = null!;
	private FolderEntity _folder = null!;
	private ProfileEntity _profile = null!;
	private StubAutomationCache _automations = null!;
	private List<ScriptEntity> _scripts = null!;
	private VariableReferenceFinder _finder = null!;

	[SetUp]
	public void SetUp()
	{
		_variables = new VariableRegistry();
		_profile = new ProfileEntity { Id = Guid.NewGuid(), Name = "Streaming" };
		_folder = new FolderEntity { Id = Guid.NewGuid(), Name = "Home", Order = 0, ProfileId = _profile.Id };
		_automations = new StubAutomationCache();
		_scripts = [];

		var integrations = new FakeIntegrationRegistry();
		integrations.Add(new FakeIntegration
		{
			Id = VariablesIntegration,
			Actions =
			[
				new CapturingActionDefinition
				{
					Id = "set-variable",
					Parameters =
					[
						ActionParameter.Autocomplete("variable",
							"Variable",
							"Variable",
							optionsSourceId: VariableOptionsSourceIds.UserVariables),
						ActionParameter.Text("value", "Value")
					]
				}
			]
		});

		_finder = new VariableReferenceFinder(_variables,
			new FolderCacheWith(_folder),
			new ProfileCacheWith(_profile),
			_automations,
			new ScriptCacheWith(_scripts),
			integrations,
			new EventRegistry(integrations, [new CoreEventProvider()], Log.Logger),
			new VariableEventAudience(_variables));
	}

	[Test]
	public void An_unused_variable_has_no_references()
	{
		var target = Global("volume");
		AddWidget("""{"label":"{{ vars.volume_max }}"}""");

		Assert.That(_finder.Find(target, null), Is.Empty);
	}

	[Test]
	public void A_button_caption_template_is_a_reference_to_the_widget_with_its_place()
	{
		var target = Global("volume");
		var widget = AddWidget("""{"label":"Vol {{ vars.volume }}"}""");
		widget.PositionX = 2;
		widget.PositionY = 1;

		var site = _finder.Find(target, null).Single();

		Assert.That(site,
			Is.EqualTo(new VariableReferenceSite(VariableReferenceKind.Widget,
				widget.Id,
				null,
				_profile.Id,
				_folder.Id,
				WidgetTypeIds.ActionButton,
				2,
				1)));
	}

	[Test]
	public void A_static_widget_caption_names_the_widget()
	{
		var target = Global("scene");
		AddWidget(WithFlows("""{"label":"Go live"}""", Flow(SetVariable("scene"))));

		Assert.That(_finder.Find(target, null).Single().Name, Is.EqualTo("Go live"));
	}

	[Test]
	public void A_button_press_that_sets_the_variable_is_found_in_flows_stored_as_a_string()
	{
		var target = Global("scene");
		var widget = AddWidget(WithFlows("""{"label":"Go"}""", Flow(SetVariable("scene"))));

		Assert.That(_finder.Find(target, null).Select(site => site.Id), Is.EqualTo(new Guid?[] { widget.Id }));
	}

	[Test]
	public void A_typed_reference_in_a_button_condition_is_found()
	{
		var target = Global("live");
		var condition = """
						{"type":"condition","condition":{"kind":"compare","operator":"eq","left":{"$var":"live"},"right":"true"},"children":[]}
						""";
		var widget = AddWidget(WithFlows("{}", Flow(condition)));

		Assert.That(_finder.Find(target, null).Select(site => site.Id), Is.EqualTo(new Guid?[] { widget.Id }));
	}

	[Test]
	public void A_legacy_block_type_still_resolves_the_action_that_names_the_variable()
	{
		var target = Global("scene");
		var block = $$"""
					  {"type":"action","blockType":"{{VariablesIntegration}}.set-variable","parameters":[{"name":"variable","value":"scene"}]}
					  """;
		var automation = _automations.Add(Flow(block));

		Assert.That(_finder.Find(target, null).Select(site => site.Id), Is.EqualTo(new Guid?[] { automation.Id }));
	}

	[Test]
	public void A_text_parameter_that_happens_to_equal_the_name_is_not_a_reference()
	{
		var target = Global("scene");
		_automations.Add(Flow(Action(VariablesIntegration, "set-variable", ("variable", "other"), ("value", "scene"))));

		Assert.That(_finder.Find(target, null), Is.Empty);
	}

	[Test]
	public void An_action_whose_plugin_is_not_loaded_counts_any_parameter_equal_to_the_name()
	{
		var target = Global("scene");
		var automation = _automations.Add(Flow(Action("com.example.stopped", "write", ("target", "scene"))));

		Assert.That(_finder.Find(target, null).Select(site => site.Id), Is.EqualTo(new Guid?[] { automation.Id }));
	}

	[Test]
	public void A_variable_changed_trigger_watching_the_variable_is_found_on_a_widget_and_an_automation()
	{
		var target = Global("scene");
		var widget = AddWidget(WithFlows("{}", VariableChangedFlow("scene")));
		var automation = _automations.Add(VariableChangedFlow("scene"));

		Assert.That(_finder.Find(target, null).Select(site => site.Id),
			Is.EquivalentTo(new Guid?[] { widget.Id, automation.Id }));
	}

	[Test]
	public void Slider_and_gauge_bindings_name_the_variable_directly()
	{
		var target = Global("volume");
		var slider = AddWidget("""{"valueVariable":"volume"}""", WidgetTypeIds.Slider);
		var gauges = AddWidget("""{"gauges":[{"variable":"cpu"},{"variable":"volume"}]}""", WidgetTypeIds.Gauges);

		Assert.That(_finder.Find(target, null).Select(site => site.Id),
			Is.EquivalentTo(new Guid?[] { slider.Id, gauges.Id }));
	}

	[Test]
	public void A_slider_colouring_itself_by_a_condition_on_the_variable_is_a_reference()
	{
		var target = Global("muted");
		var slider = AddWidget("""
							   {"stateColorsEnabled":true,"stateColors":[{"id":"m","color":"#ff0000"}],
							    "stateColorMapping":{"rules":[{"id":"r","stateId":"m","when":{"kind":"compare",
							    "left":{"$var":"muted"},"operator":"==","right":true}}],"fallbackStateId":"default"}}
							   """,
			WidgetTypeIds.Slider);

		Assert.That(_finder.Find(target, null).Select(site => site.Id), Is.EquivalentTo(new Guid?[] { slider.Id }));
	}

	[Test]
	public void Colour_references_on_a_folder_a_profile_and_the_accent_are_found()
	{
		var target = Global("hue");
		_folder.BackgroundColor = "{{ vars.hue | color_lighten: 10 }}";
		_profile.DefaultBackgroundColor = "{{ vars.base | color_mix: vars.hue, 50 }}";

		var kinds = _finder.Find(target, "{{ vars.hue }}").Select(site => site.Kind);

		Assert.That(kinds,
			Is.EquivalentTo(new[]
			{
				VariableReferenceKind.Folder, VariableReferenceKind.Profile, VariableReferenceKind.Appearance
			}));
	}

	[Test]
	public void A_template_variable_reading_the_variable_is_a_reference()
	{
		var target = Global("price");
		var template = Global("price_label");
		template.TemplateSource = new VariableTemplateSource("{{ vars.price }} EUR");

		Assert.That(_finder.Find(target, null).Single(),
			Is.EqualTo(new VariableReferenceSite(VariableReferenceKind.Variable, template.Id, "price_label")));
	}

	[Test]
	public void A_script_that_uses_the_variable_is_found()
	{
		var target = Global("count");
		var script = AddScript(Flow(SetVariable("count")));

		Assert.That(_finder.Find(target, null).Select(site => site.Id), Is.EqualTo(new Guid?[] { script.Id }));
	}

	[Test]
	public void Owners_with_their_own_variable_or_input_of_that_name_do_not_reference_the_global()
	{
		var target = Global("count");
		var widget = AddWidget("""{"label":"{{ vars.count }}"}""");
		Local("count", VariableScope.Widget, widget.Id);
		var automation = _automations.Add(Flow(SetVariable("count")));
		Local("count", VariableScope.Automation, automation.Id);
		var script = AddScript(Flow(SetVariable("count")));
		script.Inputs.Add(new ScriptInput { Name = "count" });

		Assert.That(_finder.Find(target, null), Is.Empty);
	}

	[Test]
	public void A_widget_variable_is_used_by_its_widget_and_by_scripts_that_run_on_it()
	{
		var onWidget = AddScript(Flow(SetVariable("slider_value")));
		onWidget.RunsOnWidget = true;
		var elsewhere = AddScript(Flow(SetVariable("slider_value")));
		var widget = AddWidget(WithFlows("""{"label":"{{ vars.slider_value }}"}""",
			Flow(Action("app.macro-deck.scripts", "run-script", ("script", onWidget.Id.ToString())))));
		AddWidget("""{"label":"{{ vars.slider_value }}"}""");
		var target = Local("slider_value", VariableScope.Widget, widget.Id);

		Assert.That(_finder.Find(target, null).Select(site => site.Id),
			Is.EquivalentTo(new Guid?[] { widget.Id, onWidget.Id }));
		Assert.That(elsewhere.Id, Is.Not.AnyOf(_finder.Find(target, null).Select(site => site.Id).ToArray()));
	}

	[Test]
	public void An_automation_variable_is_not_watched_by_its_own_trigger()
	{
		var automation = _automations.Add(VariableChangedFlow("step"));
		var target = Local("step", VariableScope.Automation, automation.Id);

		Assert.That(_finder.Find(target, null), Is.Empty);
	}

	[Test]
	public void A_widget_variable_is_watched_by_other_owners_triggers_while_no_global_has_its_name()
	{
		var owner = AddWidget("""{"label":"slider"}""", WidgetTypeIds.Slider);
		var target = Local("slider_value", VariableScope.Widget, owner.Id);
		var watcher = AddWidget(WithFlows("{}", VariableChangedFlow("slider_value")));
		var automation = _automations.Add(VariableChangedFlow("slider_value"));

		Assert.That(_finder.Find(target, null).Select(site => site.Id),
			Is.EquivalentTo(new Guid?[] { owner.Id, watcher.Id, automation.Id }));

		Global("slider_value");

		Assert.That(_finder.Find(target, null).Select(site => site.Id), Is.EqualTo(new Guid?[] { owner.Id }));
	}

	[Test]
	public void A_widget_variable_is_used_by_its_own_widget_even_where_nothing_names_it()
	{
		var slider = AddWidget("{}", WidgetTypeIds.Slider);
		var target = Local("slider_value", VariableScope.Widget, slider.Id);

		Assert.That(_finder.Find(target, null).Select(site => site.Id), Is.EqualTo(new Guid?[] { slider.Id }));
	}

	[Test]
	public void A_global_is_watched_by_an_automation_trigger_even_where_the_automation_has_its_own_variable()
	{
		var target = Global("count");
		var automation = _automations.Add(VariableChangedFlow("count"));
		Local("count", VariableScope.Automation, automation.Id);

		Assert.That(_finder.Find(target, null).Select(site => site.Id), Is.EqualTo(new Guid?[] { automation.Id }));
	}

	[Test]
	public void An_automation_variable_used_as_a_trigger_setting_is_a_reference()
	{
		var flows = """
					[{"triggerId":"t1","triggerType":"onEvent","event":{"providerId":"obs","eventId":"scene-changed","parameters":[{"name":"scene","value":{"$var":"scene"}}]},"children":[]}]
					""";
		var automation = _automations.Add(flows);
		var target = Local("scene", VariableScope.Automation, automation.Id);

		Assert.That(_finder.Find(target, null).Select(site => site.Id), Is.EqualTo(new Guid?[] { automation.Id }));
	}

	[Test]
	public void Usage_counts_match_the_references_of_every_variable()
	{
		var used = Global("used");
		var unused = Global("unused");
		var escaped = Global("escaped");
		AddWidget("""{"label":"{{ vars.used }}"}""");
		_automations.Add(Flow(SetVariable("used")));
		AddWidget(WithFlows("{}", Flow(Action("app.unknown", "do", ("text", "{{ vars['escaped'] }}")))));
		var slider = AddWidget("{}", WidgetTypeIds.Slider);
		var own = Local("slider_value", VariableScope.Widget, slider.Id);

		var counts = _finder.CountAll(null);

		Assert.That(counts,
			Is.EquivalentTo(new Dictionary<Guid, int>
			{
				[used.Id] = 2,
				[unused.Id] = 0,
				[escaped.Id] = 1,
				[own.Id] = 1
			}));
	}

	[Test]
	public void A_name_that_only_shares_a_prefix_is_not_a_reference()
	{
		var target = Global("foo");
		AddWidget("""{"label":"{{ vars.foobar }}"}""");
		_automations.Add(Flow(SetVariable("foobar")));

		Assert.That(_finder.Find(target, null), Is.Empty);
	}

	private VariableEntity Global(string name)
	{
		return Register(name, VariableScope.Global, null);
	}

	private VariableEntity Local(string name, VariableScope scope, Guid owner)
	{
		return Register(name, scope, owner.ToString());
	}

	private VariableEntity Register(string name, VariableScope scope, string? scopeRefId)
	{
		var variable = new VariableEntity
		{
			Id = Guid.NewGuid(),
			Name = name,
			Scope = scope,
			ScopeRefId = scopeRefId,
			Type = VariableType.Text,
			Classification = VariableClassification.User
		};
		_variables.Upsert(variable);
		return variable;
	}

	private WidgetEntity AddWidget(string data, string type = WidgetTypeIds.ActionButton)
	{
		var widget = new WidgetEntity { Id = Guid.NewGuid(), FolderId = _folder.Id, Type = type, Data = data };
		_folder.Widgets.Add(widget);
		return widget;
	}

	private ScriptEntity AddScript(string flows)
	{
		var script = new ScriptEntity { Id = Guid.NewGuid(), Name = "Script", Flows = flows };
		_scripts.Add(script);
		return script;
	}

	private static string WithFlows(string data, string flows)
	{
		var bag = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(data)!;
		bag["flows"] = JsonSerializer.SerializeToElement(flows);
		return JsonSerializer.Serialize(bag);
	}

	private static string Flow(string block)
	{
		return $$"""[{"triggerId":"t1","triggerType":"onPress","children":[{{block}}]}]""";
	}

	private static string VariableChangedFlow(string variable)
	{
		return $$"""
				 [{"triggerId":"t1","triggerType":"onEvent","event":{"providerId":"{{CoreEventProvider.ProviderIdValue}}","eventId":"{{EventIds.VariableChanged}}","parameters":[{"name":"variable","value":"{{variable}}"}]},"children":[]}]
				 """;
	}

	private static string SetVariable(string variable)
	{
		return Action(VariablesIntegration, "set-variable", ("variable", variable), ("value", "1"));
	}

	private static string Action(string integrationId, string actionId, params (string Name, string Value)[] parameters)
	{
		return JsonSerializer.Serialize(new
		{
			type = "action",
			integrationId,
			actionId,
			parameters = parameters.Select(parameter => new { name = parameter.Name, value = parameter.Value })
		});
	}

	private sealed class FolderCacheWith(FolderEntity folder) : IFolderCache
	{
		public List<FolderEntity> GetAllFolders()
		{
			return [folder];
		}

		public FolderEntity? GetFolderById(Guid id)
		{
			return folder.Id == id ? folder : null;
		}

		public Task InitializeCache()
		{
			throw new NotSupportedException();
		}

		public List<FolderEntity> GetFoldersByParentId(Guid? parentId)
		{
			throw new NotSupportedException();
		}

		public List<FolderEntity> GetFoldersByProfileId(Guid profileId)
		{
			throw new NotSupportedException();
		}

		public Task AddOrUpdate(FolderEntity folder)
		{
			throw new NotSupportedException();
		}

		public Task AddOrUpdateRange(IReadOnlyCollection<FolderEntity> folders)
		{
			throw new NotSupportedException();
		}

		public Task<FolderSubtreeRemoval> RemoveSubtree(Guid rootId)
		{
			throw new NotSupportedException();
		}

		public void AddWidget(Guid folderId, WidgetEntity widget)
		{
			throw new NotSupportedException();
		}

		public void AddWidgets(Guid folderId, IReadOnlyList<WidgetEntity> widgets)
		{
			throw new NotSupportedException();
		}

		public void UpdateWidget(Guid folderId, WidgetEntity widget)
		{
			throw new NotSupportedException();
		}

		public void UpdateWidgets(Guid folderId, IReadOnlyList<WidgetEntity> widgets)
		{
			throw new NotSupportedException();
		}

		public void UpdateWidgetPositions(Guid folderId, IReadOnlyList<WidgetPlacement> placements)
		{
			throw new NotSupportedException();
		}

		public void RemoveWidget(Guid folderId, Guid widgetId)
		{
			throw new NotSupportedException();
		}

		public void RemoveWidgets(Guid folderId, IReadOnlyList<Guid> widgetIds)
		{
			throw new NotSupportedException();
		}

		public void ReplaceWidgets(Guid folderId, IReadOnlyList<Guid> removeIds, IReadOnlyList<WidgetEntity> addWidgets)
		{
			throw new NotSupportedException();
		}
	}

	private sealed class ProfileCacheWith(ProfileEntity profile) : IProfileCache
	{
		public bool HadUnreadableProfiles => false;

		public List<ProfileEntity> GetAll()
		{
			return [profile];
		}

		public ProfileEntity? GetById(Guid id)
		{
			return profile.Id == id ? profile : null;
		}

		public Task InitializeCache()
		{
			throw new NotSupportedException();
		}

		public Task AddOrUpdate(ProfileEntity profile)
		{
			throw new NotSupportedException();
		}

		public Task<IReadOnlyList<ProfileEntity>> ApplyOrders(IReadOnlyDictionary<Guid, int> orders)
		{
			throw new NotSupportedException();
		}

		public Task AddOrUpdateAggregate(ProfileEntity profile, IReadOnlyCollection<FolderEntity> folders)
		{
			throw new NotSupportedException();
		}

		public Task<IReadOnlyList<FolderEntity>> Remove(Guid id)
		{
			throw new NotSupportedException();
		}
	}

	private sealed class ScriptCacheWith(List<ScriptEntity> scripts) : IScriptCache
	{
		public List<ScriptEntity> GetAll()
		{
			return scripts.ToList();
		}

		public ScriptEntity? GetById(Guid id)
		{
			return scripts.FirstOrDefault(script => script.Id == id);
		}

		public Task InitializeCache()
		{
			throw new NotSupportedException();
		}

		public Task AddOrUpdate(ScriptEntity script)
		{
			throw new NotSupportedException();
		}

		public Task Remove(Guid id)
		{
			throw new NotSupportedException();
		}
	}
}
