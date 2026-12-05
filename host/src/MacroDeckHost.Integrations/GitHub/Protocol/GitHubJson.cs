using System.Globalization;
using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Protocol;

internal static class GitHubJson
{
	public static JsonElement Property(JsonElement element, string name)
	{
		return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
			? value
			: default;
	}

	public static JsonElement Path(JsonElement element, params string[] names)
	{
		var current = element;
		foreach (var name in names)
		{
			current = Property(current, name);
		}

		return current;
	}

	public static string? String(JsonElement element, string name)
	{
		var value = Property(element, name);
		return value.ValueKind switch
		{
			JsonValueKind.String => value.GetString(),
			JsonValueKind.Number => value.GetRawText(),
			_ => null
		};
	}

	public static string? NestedString(JsonElement element, string property, string name)
	{
		return String(Property(element, property), name);
	}

	public static long? Long(JsonElement element, string name)
	{
		var value = Property(element, name);
		return value.ValueKind switch
		{
			JsonValueKind.Number when value.TryGetInt64(out var number) => number,
			JsonValueKind.String when long.TryParse(value.GetString(),
				NumberStyles.Integer,
				CultureInfo.InvariantCulture,
				out var number) => number,
			_ => null
		};
	}

	public static bool Bool(JsonElement element, string name)
	{
		return Property(element, name).ValueKind == JsonValueKind.True;
	}

	public static DateTimeOffset? Date(JsonElement element, string name)
	{
		return String(element, name) is { } text
			&& DateTimeOffset.TryParse(text,
				CultureInfo.InvariantCulture,
				DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
				out var date)
				? date
				: null;
	}

	public static DateOnly? Day(JsonElement element, string name)
	{
		return String(element, name) is { } text
			&& DateOnly.TryParse(text[..Math.Min(10, text.Length)], CultureInfo.InvariantCulture, out var day)
				? day
				: null;
	}

	public static IEnumerable<JsonElement> Array(JsonElement element)
	{
		return element.ValueKind == JsonValueKind.Array ? element.EnumerateArray() : [];
	}

	public static IEnumerable<JsonElement> Array(JsonElement element, string name)
	{
		return Array(Property(element, name));
	}

	public static GitHubList<string> Logins(JsonElement items)
	{
		return GitHubList.From(Array(items).Select(item => String(item, "login")).OfType<string>());
	}

	public static GitHubList<GitHubLabel> Labels(JsonElement items)
	{
		return GitHubList.From(Array(items)
			.Select(item => item.ValueKind == JsonValueKind.String
				? new GitHubLabel(item.GetString() ?? string.Empty, string.Empty)
				: new GitHubLabel(String(item, "name") ?? string.Empty, String(item, "color") ?? string.Empty))
			.Where(label => label.Name.Length > 0));
	}

	public static string FirstLine(string? text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return string.Empty;
		}

		var end = text.IndexOfAny(['\r', '\n']);
		return end < 0 ? text : text[..end];
	}
}
