using System.Collections;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal static partial class GitHubActionValues
{
	[GeneratedRegex(@"\A[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})\z")]
	private static partial Regex OwnerPattern();

	public static string? Text(object? value)
	{
		var text = value switch
		{
			null => null,
			string plain => plain,
			bool flag => flag ? "true" : "false",
			JsonElement element => element.ValueKind switch
			{
				JsonValueKind.String => element.GetString(),
				JsonValueKind.Number => element.GetRawText(),
				JsonValueKind.True => "true",
				JsonValueKind.False => "false",
				_ => null
			},
			double number => number.ToString("R", CultureInfo.InvariantCulture),
			IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
			_ => null
		};
		return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
	}

	public static bool Flag(object? value)
	{
		return value switch
		{
			bool flag => flag,
			JsonElement { ValueKind: JsonValueKind.True } => true,
			_ => Text(value) is { } text
				&& (bool.TryParse(text, out var parsed) ? parsed : text == "1")
		};
	}

	public static long? Id(object? value)
	{
		switch (value)
		{
			case long integer:
				return integer > 0 ? integer : null;
			case int small:
				return small > 0 ? small : null;
			case double number when number >= 1 && number <= long.MaxValue && Math.Floor(number) == number:
				return (long)number;
		}

		var text = Text(value)?.TrimStart('#');
		return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed > 0
			? parsed
			: null;
	}

	public static IReadOnlyList<string> List(object? value)
	{
		IEnumerable<string?> items = value switch
		{
			JsonElement { ValueKind: JsonValueKind.Array } array => array.EnumerateArray().Select(item => Text(item)),
			string or JsonElement => (Text(value) ?? string.Empty).Split([',', ';', '\n']),
			IEnumerable sequence => sequence.Cast<object?>().Select(Text),
			_ => (Text(value) ?? string.Empty).Split([',', ';', '\n'])
		};
		return
		[
			.. items.Select(item => item?.Trim())
				.Where(item => !string.IsNullOrEmpty(item))
				.Select(item => item!)
				.Distinct(StringComparer.Ordinal)
		];
	}

	public static string? Owner(object? value)
	{
		var text = Text(value)?.TrimStart('@');
		return text is not null && OwnerPattern().IsMatch(text) ? text : null;
	}

	public static string? Login(object? value)
	{
		var text = Text(value);
		if (text is null)
		{
			return null;
		}

		return string.Equals(text, "@me", StringComparison.OrdinalIgnoreCase) ? "@me" : text.TrimStart('@');
	}

	public static string? Workflow(object? value)
	{
		var text = Text(value)?.Replace('\\', '/');
		if (text is null)
		{
			return null;
		}

		var name = text[(text.LastIndexOf('/') + 1)..];
		return name.Length == 0 ? null : name;
	}

	public static bool TryInputs(object? value, out IReadOnlyDictionary<string, string> inputs)
	{
		var result = new Dictionary<string, string>(StringComparer.Ordinal);
		inputs = result;
		switch (value)
		{
			case null:
				return true;
			case JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined }:
				return true;
			case JsonElement { ValueKind: JsonValueKind.String } text:
				return TryParseInputs(text.GetString(), result);
			case JsonElement element:
				return TryElementInputs(element, result);
			case string text:
				return TryParseInputs(text, result);
			case IEnumerable<KeyValuePair<string, object?>> pairs:
				foreach (var (name, item) in pairs)
				{
					if (InputValue(item) is not { } converted)
					{
						return false;
					}

					result[name] = converted;
				}

				return true;
			default:
				return false;
		}
	}

	private static bool TryParseInputs(string? text, Dictionary<string, string> result)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return true;
		}

		try
		{
			using var document = JsonDocument.Parse(text);
			return TryElementInputs(document.RootElement, result);
		}
		catch (JsonException)
		{
			return false;
		}
	}

	private static bool TryElementInputs(JsonElement element, Dictionary<string, string> result)
	{
		if (element.ValueKind != JsonValueKind.Object)
		{
			return false;
		}

		foreach (var property in element.EnumerateObject())
		{
			if (InputValue(property.Value) is not { } converted)
			{
				return false;
			}

			result[property.Name] = converted;
		}

		return true;
	}

	private static string? InputValue(object? value)
	{
		return value switch
		{
			string text => text,
			bool flag => flag ? "true" : "false",
			JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
			JsonElement { ValueKind: JsonValueKind.Number } element => element.GetRawText(),
			JsonElement { ValueKind: JsonValueKind.True } => "true",
			JsonElement { ValueKind: JsonValueKind.False } => "false",
			JsonElement => null,
			double number => number.ToString("R", CultureInfo.InvariantCulture),
			long or int or decimal => ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture),
			_ => null
		};
	}
}
