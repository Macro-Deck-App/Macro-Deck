using System.Text.Json;
using System.Text.RegularExpressions;

namespace MacroDeckHost.Application.Variables.References;

public static partial class TemplateReferenceCollector
{
	public static void Collect(JsonElement value, ISet<string> variables, ISet<string> events)
	{
		switch (value.ValueKind)
		{
			case JsonValueKind.String:
				CollectFromText(value.GetString(), variables, events);
				break;
			case JsonValueKind.Object:
				foreach (var property in value.EnumerateObject())
				{
					if (property.Value.ValueKind == JsonValueKind.String && property.Name is "$var" or "$event")
					{
						(property.Name == "$event" ? events : variables).Add(property.Value.GetString()
							?? string.Empty);
					}
					else
					{
						Collect(property.Value, variables, events);
					}
				}

				break;
			case JsonValueKind.Array:
				foreach (var item in value.EnumerateArray())
				{
					Collect(item, variables, events);
				}

				break;
		}
	}

	public static void CollectFromText(string? text, ISet<string> variables, ISet<string> events)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}

		foreach (Match match in LiquidReference().Matches(text))
		{
			var name = match.Groups["dotted"].Success
				? match.Groups["dotted"].Value
				: match.Groups["quoted"].Value;
			(match.Groups["root"].Value == "event" ? events : variables).Add(name);
		}
	}

	[GeneratedRegex(
		"""\b(?<root>vars|event)(?:\.(?<dotted>[A-Za-z_][A-Za-z0-9_]*)|\[\s*["'](?<quoted>[^"']+)["']\s*\])""")]
	private static partial Regex LiquidReference();
}
