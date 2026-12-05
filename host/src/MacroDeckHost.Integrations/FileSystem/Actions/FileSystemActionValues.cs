using System.Globalization;
using System.Text.Json;

namespace MacroDeckHost.Integrations.FileSystem.Actions;

internal static class FileSystemActionValues
{
	public static string? ReadString(IReadOnlyDictionary<string, object> parameters, string name)
	{
		return parameters.GetValueOrDefault(name) switch
		{
			null => null,
			string text => text,
			JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
			JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
			JsonElement element => element.GetRawText(),
			IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
			var other => other.ToString()
		};
	}

	public static bool ReadBool(IReadOnlyDictionary<string, object> parameters, string name, bool fallback)
	{
		return parameters.GetValueOrDefault(name) switch
		{
			bool flag => flag,
			string text when bool.TryParse(text.Trim(), out var parsed) => parsed,
			JsonElement { ValueKind: JsonValueKind.True } => true,
			JsonElement { ValueKind: JsonValueKind.False } => false,
			JsonElement { ValueKind: JsonValueKind.String } element
				when bool.TryParse(element.GetString()?.Trim(), out var parsed) => parsed,
			_ => fallback
		};
	}

	public static string ReadChoice(
		IReadOnlyDictionary<string, object> parameters,
		string name,
		string fallback,
		params string[] allowed)
	{
		var value = ReadString(parameters, name)?.Trim();
		return value is not null && allowed.Contains(value, StringComparer.Ordinal) ? value : fallback;
	}
}
