using System.Text.Json;
using MacroDeckHost.Application.Variables.References;
using MacroDeckHost.Application.Widgets;

namespace MacroDeckHost.Widgets.Slider;

public sealed record SliderStateColor(string Id, string Name, string? Color, string? IconColor);

public sealed record SliderStateColorRule(string Id, string StateId, JsonElement When);

public sealed class SliderStateColors : IEquatable<SliderStateColors>
{
	public const string EnabledKey = "stateColorsEnabled";
	public const string StatesKey = "stateColors";
	public const string MappingKey = "stateColorMapping";
	public const string DefaultStateId = "default";
	public const int MaxStates = ActionButtonStateModel.MaxStates;

	private SliderStateColors(
		IReadOnlyList<SliderStateColor> states,
		IReadOnlyList<SliderStateColorRule> rules,
		string fallbackStateId)
	{
		States = states;
		Rules = rules;
		FallbackStateId = fallbackStateId;
		VariableNames = CollectVariableNames(rules);
	}

	public IReadOnlyList<SliderStateColor> States { get; }

	public IReadOnlyList<SliderStateColorRule> Rules { get; }

	public string FallbackStateId { get; }

	public IReadOnlySet<string> VariableNames { get; }

	public static SliderStateColors? Read(JsonElement data)
	{
		if (data.ValueKind != JsonValueKind.Object
			|| !data.TryGetProperty(EnabledKey, out var enabled)
			|| enabled.ValueKind != JsonValueKind.True)
		{
			return null;
		}

		var states = ReadStates(data);

		if (!states.Any(state => state.Color is not null || state.IconColor is not null))
		{
			return null;
		}

		var (rules, fallback) = ReadMapping(data);

		return new SliderStateColors(states, rules, fallback);
	}

	public static List<SliderStateColor> ReadStates(JsonElement data)
	{
		var states = new List<SliderStateColor>();

		if (data.ValueKind != JsonValueKind.Object
			|| !data.TryGetProperty(StatesKey, out var stored)
			|| stored.ValueKind != JsonValueKind.Array)
		{
			return states;
		}

		var seen = new HashSet<string>(StringComparer.Ordinal) { DefaultStateId };

		foreach (var item in stored.EnumerateArray().Take(MaxStates))
		{
			if (item.ValueKind != JsonValueKind.Object
				|| ReadString(item, "id") is not { Length: > 0 } id
				|| !seen.Add(id))
			{
				continue;
			}

			states.Add(new SliderStateColor(id,
				ReadString(item, "name") ?? string.Empty,
				WidgetColor.Normalize(ReadString(item, "color")),
				WidgetColor.Normalize(ReadString(item, "iconColor"))));
		}

		return states;
	}

	public static (List<SliderStateColorRule> Rules, string FallbackStateId) ReadMapping(JsonElement data)
	{
		var rules = new List<SliderStateColorRule>();

		if (data.ValueKind != JsonValueKind.Object
			|| !data.TryGetProperty(MappingKey, out var mapping)
			|| mapping.ValueKind != JsonValueKind.Object)
		{
			return (rules, DefaultStateId);
		}

		if (mapping.TryGetProperty("rules", out var stored) && stored.ValueKind == JsonValueKind.Array)
		{
			foreach (var item in stored.EnumerateArray())
			{
				if (item.ValueKind != JsonValueKind.Object)
				{
					continue;
				}

				var when = item.TryGetProperty("when", out var condition)
					? condition.Clone()
					: JsonElement.Parse("{}");

				rules.Add(new SliderStateColorRule(ReadString(item, "id") ?? Guid.NewGuid().ToString("N"),
					ReadString(item, "stateId") ?? string.Empty,
					when));
			}
		}

		var fallback = ReadString(mapping, "fallbackStateId");

		return (rules, string.IsNullOrEmpty(fallback) ? DefaultStateId : fallback);
	}

	public SliderStateColor? Resolve(Func<JsonElement, bool> matches)
	{
		foreach (var rule in Rules)
		{
			if (rule.StateId == DefaultStateId)
			{
				if (matches(rule.When))
				{
					return null;
				}

				continue;
			}

			if (Find(rule.StateId) is { } state && matches(rule.When))
			{
				return state;
			}
		}

		return Find(FallbackStateId);
	}

	public bool Equals(SliderStateColors? other)
	{
		return other is not null
			&& string.Equals(FallbackStateId, other.FallbackStateId, StringComparison.Ordinal)
			&& States.SequenceEqual(other.States)
			&& Rules.Count == other.Rules.Count
			&& Rules.Zip(other.Rules)
				.All(pair => pair.First.Id == pair.Second.Id
					&& pair.First.StateId == pair.Second.StateId
					&& JsonElement.DeepEquals(pair.First.When, pair.Second.When));
	}

	public override bool Equals(object? obj)
	{
		return Equals(obj as SliderStateColors);
	}

	public override int GetHashCode()
	{
		var hash = new HashCode();
		hash.Add(FallbackStateId, StringComparer.Ordinal);

		foreach (var state in States)
		{
			hash.Add(state);
		}

		foreach (var rule in Rules)
		{
			hash.Add(rule.Id, StringComparer.Ordinal);
			hash.Add(rule.StateId, StringComparer.Ordinal);
		}

		return hash.ToHashCode();
	}

	private SliderStateColor? Find(string stateId)
	{
		return States.FirstOrDefault(state => state.Id == stateId);
	}

	private static HashSet<string> CollectVariableNames(IReadOnlyList<SliderStateColorRule> rules)
	{
		var names = new HashSet<string>(StringComparer.Ordinal);
		var events = new HashSet<string>(StringComparer.Ordinal);

		foreach (var rule in rules)
		{
			TemplateReferenceCollector.Collect(rule.When, names, events);
		}

		return names;
	}

	private static string? ReadString(JsonElement item, string name)
	{
		return item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
			? value.GetString()
			: null;
	}
}
