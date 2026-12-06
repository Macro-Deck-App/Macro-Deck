using System.Text.Json;
using System.Text.RegularExpressions;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Identity;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Application.Actions;
using MacroDeckHost.Application.Actions.Options;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Scripts;
using MacroDeckHost.Application.Secrets.Approvals;
using MacroDeckHost.Application.Triggers;
using MacroDeckHost.Application.Triggers.Providers;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;

namespace MacroDeckHost.Application.Variables.References;

public interface IVariableReferenceFinder
{
	IReadOnlyList<VariableReferenceSite> Find(VariableEntity target, string? accentColorSource);

	IReadOnlyDictionary<Guid, int> CountAll(string? accentColorSource);
}

public sealed partial class VariableReferenceFinder(
	VariableRegistry registry,
	IFolderCache folderCache,
	IProfileCache profileCache,
	IAutomationCache automationCache,
	IScriptCache scriptCache,
	IIntegrationRegistry integrationRegistry,
	IEventRegistry eventRegistry,
	IVariableEventAudience eventAudience) : IVariableReferenceFinder
{
	private static readonly HashSet<string> _variableOptionsSources =
	[
		VariableOptionsSourceIds.Variables,
		VariableOptionsSourceIds.UserVariables,
		VariableOptionsSourceIds.EventVariables,
		VariableOptionsSourceIds.TemplateVariables
	];

	private static readonly HashSet<string> _bindingKeys = new(StringComparer.Ordinal)
	{
		"valueVariable",
		"subtitleVariable"
	};

	private const string GaugesKey = "gauges";
	private const string GaugeVariableKey = "variable";
	private const string FlowsKey = "flows";
	private const string EventKey = "event";
	private const string LabelKey = "label";
	private const string VariableParameter = "variable";

	public IReadOnlyList<VariableReferenceSite> Find(VariableEntity target, string? accentColorSource)
	{
		var sites = FindInOwners(target);
		sites.AddRange(FindTemplateVariables(target));

		if (target.Scope == VariableScope.Global && ColorUses(accentColorSource, target.Name))
		{
			sites.Add(new VariableReferenceSite(VariableReferenceKind.Appearance, null, null));
		}

		return sites;
	}

	public IReadOnlyDictionary<Guid, int> CountAll(string? accentColorSource)
	{
		var tokens = CollectNameTokens(accentColorSource);
		var widgetIds = folderCache.GetAllFolders()
			.SelectMany(folder => folder.Widgets)
			.Select(widget => widget.Id)
			.ToHashSet();

		var counts = new Dictionary<Guid, int>();
		foreach (var variable in registry.GetAll())
		{
			counts[variable.Id] = !VariableNames.IsValid(variable.Name) || tokens.Contains(variable.Name)
				? Find(variable, accentColorSource).Count
				: OwnerOnlyCount(variable, widgetIds);
		}

		return counts;
	}

	private static int OwnerOnlyCount(VariableEntity variable, HashSet<Guid> widgetIds)
	{
		return variable.Scope == VariableScope.Widget
			&& Guid.TryParse(variable.ScopeRefId, out var widgetId)
			&& widgetIds.Contains(widgetId)
				? 1
				: 0;
	}

	private HashSet<string> CollectNameTokens(string? accentColorSource)
	{
		var tokens = new HashSet<string>(StringComparer.Ordinal);
		AddTokens(accentColorSource, tokens);

		foreach (var profile in profileCache.GetAll())
		{
			AddTokens(profile.DefaultBackgroundColor, tokens);
		}

		foreach (var folder in folderCache.GetAllFolders())
		{
			AddTokens(folder.BackgroundColor, tokens);
			AddTokens(folder.ViewConfiguration, tokens);
			foreach (var widget in folder.Widgets)
			{
				AddTokens(widget.Data, tokens);
			}
		}

		foreach (var automation in automationCache.GetAll())
		{
			AddTokens(automation.Flows, tokens);
		}

		foreach (var script in scriptCache.GetAll())
		{
			AddTokens(script.Flows, tokens);
		}

		foreach (var variable in registry.GetAll())
		{
			AddTokens(variable.TemplateSource?.Template, tokens);
		}

		return tokens;
	}

	// Escaped JSON hides a name from a scan of the raw text (a quote stored as \u0027 runs into it), so
	// strings inside JSON, flows stored as a string included, are scanned again once decoded.
	private static void AddTokens(string? text, HashSet<string> tokens)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}

		foreach (Match match in NameToken().Matches(text))
		{
			tokens.Add(match.Value);
		}

		var trimmed = text.AsSpan().TrimStart();
		if (trimmed.IsEmpty || trimmed[0] is not ('{' or '['))
		{
			return;
		}

		try
		{
			using var document = JsonDocument.Parse(text);
			AddTokens(document.RootElement, tokens);
		}
		catch (JsonException)
		{
		}
	}

	private static void AddTokens(JsonElement element, HashSet<string> tokens)
	{
		switch (element.ValueKind)
		{
			case JsonValueKind.String:
				AddTokens(element.GetString(), tokens);
				break;
			case JsonValueKind.Array:
				foreach (var item in element.EnumerateArray())
				{
					AddTokens(item, tokens);
				}

				break;
			case JsonValueKind.Object:
				foreach (var property in element.EnumerateObject())
				{
					AddTokens(property.Value, tokens);
				}

				break;
		}
	}

	[GeneratedRegex("[A-Za-z0-9_]+", RegexOptions.CultureInvariant)]
	private static partial Regex NameToken();

	private List<VariableReferenceSite> FindInOwners(VariableEntity target)
	{
		var name = target.Name;
		var isGlobal = target.Scope == VariableScope.Global;
		var occurrence = new EventOccurrence(EventIds.VariableChanged,
			new Dictionary<string, object?> { [VariableParameter] = name },
			Variable: EventVariableSource.Of(target));
		var sites = new List<VariableReferenceSite>();

		if (isGlobal)
		{
			foreach (var profile in profileCache.GetAll().OrderBy(profile => profile.Order))
			{
				if (ColorUses(profile.DefaultBackgroundColor, name))
				{
					sites.Add(new VariableReferenceSite(VariableReferenceKind.Profile,
						profile.Id,
						profile.Name,
						profile.Id));
				}
			}
		}

		var calledScripts = new HashSet<Guid>();
		var scripts = scriptCache.GetAll();
		var scriptIds = scripts.Select(script => script.Id).ToHashSet();

		foreach (var folder in folderCache.GetAllFolders())
		{
			if (isGlobal && (ColorUses(folder.BackgroundColor, name) || JsonUses(folder.ViewConfiguration, name)))
			{
				sites.Add(new VariableReferenceSite(VariableReferenceKind.Folder,
					folder.Id,
					folder.Name,
					folder.ProfileId,
					folder.Id));
			}

			foreach (var widget in folder.Widgets)
			{
				var scopeSees = OwnerSees(target, VariableScope.Widget, widget.Id);
				var triggerSees = eventAudience.Reaches(EventTriggerOwner.ForWidget(widget.Id), occurrence);
				if (OwnsWidgetVariable(target, widget.Id)
					|| (scopeSees || triggerSees) && WidgetUses(widget.Data, name, scopeSees, triggerSees))
				{
					sites.Add(WidgetSite(folder, widget));
				}

				if (target.Scope == VariableScope.Widget && scopeSees)
				{
					calledScripts.UnionWith(ScriptReferences.Extract(widget.Data, scriptIds));
				}
			}
		}

		foreach (var automation in automationCache.GetAll())
		{
			var scopeSees = OwnerSees(target, VariableScope.Automation, automation.Id);
			var triggerSees = eventAudience.Reaches(EventTriggerOwner.ForAutomation(automation.Id), occurrence);
			if ((scopeSees || triggerSees) && FlowsUse(automation.Flows, name, scopeSees, triggerSees))
			{
				sites.Add(new VariableReferenceSite(VariableReferenceKind.Automation, automation.Id, automation.Name));
			}
		}

		foreach (var script in scripts)
		{
			if (ScriptSees(target, script, calledScripts) && FlowsUse(script.Flows, name, true, false))
			{
				sites.Add(new VariableReferenceSite(VariableReferenceKind.Script, script.Id, script.Name));
			}
		}

		return sites;
	}

	private bool OwnerSees(VariableEntity target, VariableScope ownerScope, Guid ownerId)
	{
		return target.Scope == VariableScope.Global
			? !HasLocal(ownerScope, ownerId, target.Name)
			: target.Scope == ownerScope && IsOwner(target, ownerId);
	}

	private bool ScriptSees(VariableEntity target, ScriptEntity script, HashSet<Guid> calledScripts)
	{
		return target.Scope switch
		{
			VariableScope.Global => !ScriptShadows(script, target.Name),
			VariableScope.Script => IsOwner(target, script.Id),
			VariableScope.Widget => script.RunsOnWidget
				&& calledScripts.Contains(script.Id)
				&& !ScriptShadows(script, target.Name),
			_ => false
		};
	}

	// A widget writes or shows some of its own variables without naming them, such as a slider's value or a
	// countdown's remaining time, so the owning widget always counts as using them.
	private static bool OwnsWidgetVariable(VariableEntity target, Guid widgetId)
	{
		return target.Scope == VariableScope.Widget && IsOwner(target, widgetId);
	}

	private static bool IsOwner(VariableEntity target, Guid ownerId)
	{
		return Guid.TryParse(target.ScopeRefId, out var id) && id == ownerId;
	}

	private IEnumerable<VariableReferenceSite> FindTemplateVariables(VariableEntity target)
	{
		foreach (var variable in registry.GetAll())
		{
			if (variable.Id == target.Id || variable.TemplateSource is not { } source)
			{
				continue;
			}

			var resolvesToTarget = target.Scope == VariableScope.Global
				? variable.Scope == VariableScope.Global
				|| !HasLocal(variable.Scope, variable.ScopeRefId, target.Name)
				: variable.Scope == target.Scope
				&& string.Equals(variable.ScopeRefId, target.ScopeRefId, StringComparison.OrdinalIgnoreCase);

			if (resolvesToTarget && TextUses(source.Template, target.Name))
			{
				yield return new VariableReferenceSite(VariableReferenceKind.Variable, variable.Id, variable.Name);
			}
		}
	}

	private static VariableReferenceSite WidgetSite(FolderEntity folder, WidgetEntity widget)
	{
		return new VariableReferenceSite(VariableReferenceKind.Widget,
			widget.Id,
			StaticLabel(widget.Data),
			folder.ProfileId,
			folder.Id,
			widget.Type,
			widget.PositionX,
			widget.PositionY);
	}

	private bool HasLocal(VariableScope scope, Guid ownerId, string name)
	{
		return HasLocal(scope, ownerId.ToString(), name);
	}

	private bool HasLocal(VariableScope scope, string? ownerRef, string name)
	{
		return scope != VariableScope.Global
			&& !string.IsNullOrWhiteSpace(ownerRef)
			&& registry.FindByName(scope, ownerRef, name) is not null;
	}

	private bool ScriptShadows(ScriptEntity script, string name)
	{
		return HasLocal(VariableScope.Script, script.Id, name)
			|| script.Inputs.Any(input => string.Equals(input.Name, name, StringComparison.Ordinal));
	}

	private bool WidgetUses(string? data, string name, bool scopeSees, bool triggerSees)
	{
		if (string.IsNullOrWhiteSpace(data))
		{
			return false;
		}

		try
		{
			using var document = JsonDocument.Parse(data);
			if (document.RootElement.ValueKind != JsonValueKind.Object)
			{
				return false;
			}

			foreach (var property in document.RootElement.EnumerateObject())
			{
				if (!property.NameEquals(FlowsKey)
					&& scopeSees
					&& (ElementUses(property.Value, name) || BindingUses(property, name)))
				{
					return true;
				}
			}
		}
		catch (JsonException)
		{
			return false;
		}

		return WidgetFlowsJson.TryExtract(data, out var flows) && FlowsUse(flows, name, scopeSees, triggerSees);
	}

	private static bool BindingUses(JsonProperty property, string name)
	{
		if (_bindingKeys.Contains(property.Name))
		{
			return IsName(property.Value, name);
		}

		return property.NameEquals(GaugesKey)
			&& property.Value.ValueKind == JsonValueKind.Array
			&& property.Value.EnumerateArray()
				.Any(gauge => gauge.ValueKind == JsonValueKind.Object
					&& gauge.TryGetProperty(GaugeVariableKey, out var variable)
					&& IsName(variable, name));
	}

	private bool FlowsUse(string? flowsJson, string name, bool scopeSees, bool triggerSees)
	{
		if (string.IsNullOrWhiteSpace(flowsJson))
		{
			return false;
		}

		try
		{
			using var document = JsonDocument.Parse(flowsJson);
			if (document.RootElement.ValueKind != JsonValueKind.Array)
			{
				return false;
			}

			foreach (var flow in document.RootElement.EnumerateArray())
			{
				if (flow.ValueKind != JsonValueKind.Object)
				{
					continue;
				}

				foreach (var property in flow.EnumerateObject())
				{
					if (scopeSees && ElementUses(property.Value, name)
						|| triggerSees && property.NameEquals(EventKey) && TriggerUses(property.Value, name))
					{
						return true;
					}
				}
			}
		}
		catch (JsonException)
		{
			return false;
		}

		return scopeSees
			&& FlowSecretBlocks.ActionBlocksOfFlows(flowsJson).Any(block => BlockUses(block.Content, name));
	}

	private bool BlockUses(FlowBlockContent block, string name)
	{
		var definition = block.IntegrationId is { } integrationId && block.ActionId is { } actionId
			? integrationRegistry.FindAction(integrationId, actionId)
			: null;

		return block.Parameters.Any(parameter
			=> IsName(parameter.Value, name) && NamesVariable(definition?.Parameters, parameter.Name));
	}

	private bool TriggerUses(JsonElement trigger, string name)
	{
		if (trigger.ValueKind != JsonValueKind.Object
			|| !FlowBlockContent.TryGetProperty(trigger, "parameters", out var parameters)
			|| parameters.ValueKind != JsonValueKind.Array)
		{
			return false;
		}

		var definition = QualifiedId.TryCreate(FlowBlockContent.StringProperty(trigger, "providerId"),
			FlowBlockContent.StringProperty(trigger, "eventId"),
			out var eventId)
			? eventRegistry.Find(eventId.ToString())
			: null;

		return parameters.EnumerateArray()
			.Any(parameter => FlowBlockContent.TryGetProperty(parameter, "value", out var value)
				&& IsName(value, name)
				&& NamesVariable(definition?.Definition.ConfigurationParameters,
					FlowBlockContent.StringProperty(parameter, "name")));
	}

	// An action or event that is not loaded (a stopped plugin) or no longer declares the parameter cannot
	// say whether it holds a variable name, so any exact match counts: a missed reference could lead to a delete.
	private static bool NamesVariable(IReadOnlyList<ActionParameter>? declared, string? parameterName)
	{
		var parameter = declared?.FirstOrDefault(candidate
			=> string.Equals(candidate.Name, parameterName, StringComparison.Ordinal));

		return parameter is null
			|| parameter.OptionsSourceId is { } source && _variableOptionsSources.Contains(source);
	}

	private static bool IsName(JsonElement value, string name)
	{
		return value.ValueKind == JsonValueKind.String
			&& string.Equals(value.GetString(), name, StringComparison.Ordinal);
	}

	private static bool JsonUses(string? json, string name)
	{
		if (string.IsNullOrWhiteSpace(json))
		{
			return false;
		}

		try
		{
			using var document = JsonDocument.Parse(json);
			return ElementUses(document.RootElement, name);
		}
		catch (JsonException)
		{
			return false;
		}
	}

	private static bool ElementUses(JsonElement element, string name)
	{
		var variables = new HashSet<string>(StringComparer.Ordinal);
		TemplateReferenceCollector.Collect(element, variables, new HashSet<string>(StringComparer.Ordinal));
		return variables.Contains(name);
	}

	private static bool TextUses(string? text, string name)
	{
		var variables = new HashSet<string>(StringComparer.Ordinal);
		TemplateReferenceCollector.CollectFromText(text, variables, new HashSet<string>(StringComparer.Ordinal));
		return variables.Contains(name);
	}

	private static bool ColorUses(string? value, string name)
	{
		return TextUses(value, name);
	}

	private static string? StaticLabel(string? data)
	{
		if (string.IsNullOrWhiteSpace(data))
		{
			return null;
		}

		try
		{
			using var document = JsonDocument.Parse(data);
			return document.RootElement.ValueKind == JsonValueKind.Object
				&& document.RootElement.TryGetProperty(LabelKey, out var label)
				&& label.ValueKind == JsonValueKind.String
				&& label.GetString() is { Length: > 0 } text
				&& !VariableTemplateRenderer.ContainsLiquid(text)
					? text
					: null;
		}
		catch (JsonException)
		{
			return null;
		}
	}
}
