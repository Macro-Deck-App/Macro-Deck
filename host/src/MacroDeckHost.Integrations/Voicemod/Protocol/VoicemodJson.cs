using System.Text.Json;

namespace MacroDeckHost.Integrations.Voicemod.Protocol;

internal static class VoicemodJson
{
	public static JsonElement? Property(JsonElement element, string name)
	{
		if (element.ValueKind != JsonValueKind.Object)
		{
			return null;
		}

		if (element.TryGetProperty(name, out var exact))
		{
			return exact;
		}

		foreach (var property in element.EnumerateObject())
		{
			if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
			{
				return property.Value;
			}
		}

		return null;
	}

	public static string? String(JsonElement element, string name)
	{
		return Property(element, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
	}

	public static bool? Boolean(JsonElement element, string name)
	{
		return Property(element, name) switch
		{
			{ ValueKind: JsonValueKind.True } => true,
			{ ValueKind: JsonValueKind.False } => false,
			_ => null
		};
	}

	public static IEnumerable<JsonElement> Array(JsonElement element, string name)
	{
		return Property(element, name) is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray() : [];
	}
}
