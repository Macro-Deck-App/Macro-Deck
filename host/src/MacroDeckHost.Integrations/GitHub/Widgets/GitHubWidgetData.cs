using System.Globalization;
using System.Text.Json;
using MacroDeckHost.Integrations.Ui;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubWidgetData
{
	private static readonly char[] _separators = [',', '\n', '\r', ';'];

	public static string? String(JsonElement data, string key)
	{
		return data.ValueKind == JsonValueKind.Object
			&& data.TryGetProperty(key, out var value)
			&& value.ValueKind == JsonValueKind.String
			&& value.GetString()?.Trim() is { Length: > 0 } text
				? text
				: null;
	}

	public static string Choice(JsonElement data, string key, IReadOnlyList<string> allowed, string fallback)
	{
		return String(data, key) is { } value && allowed.Contains(value, StringComparer.Ordinal) ? value : fallback;
	}

	public static IReadOnlyList<string> List(JsonElement data, string key)
	{
		if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty(key, out var value))
		{
			return [];
		}

		if (value.ValueKind == JsonValueKind.Array)
		{
			return
			[
				.. value.EnumerateArray()
					.Where(item => item.ValueKind == JsonValueKind.String)
					.Select(item => item.GetString()?.Trim())
					.OfType<string>()
					.Where(item => item.Length > 0)
					.Distinct(StringComparer.Ordinal)
			];
		}

		return value.ValueKind == JsonValueKind.String
			? [.. Split(value.GetString())]
			: [];
	}

	public static IReadOnlyList<string> Split(string? raw)
	{
		return raw is null
			? []
			:
			[
				.. raw.Split(_separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
					.Distinct(StringComparer.Ordinal)
			];
	}

	public static bool Bool(JsonElement data, string key, bool fallback)
	{
		if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty(key, out var value))
		{
			return fallback;
		}

		return value.ValueKind switch
		{
			JsonValueKind.True => true,
			JsonValueKind.False => false,
			JsonValueKind.String when bool.TryParse(value.GetString(), out var parsed) => parsed,
			_ => fallback
		};
	}

	public static int Int(JsonElement data, string key, int fallback, int minimum, int maximum)
	{
		if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty(key, out var value))
		{
			return fallback;
		}

		var parsed = value.ValueKind switch
		{
			JsonValueKind.Number when value.TryGetInt32(out var number) => number,
			JsonValueKind.String when int.TryParse(value.GetString(),
				NumberStyles.Integer,
				CultureInfo.InvariantCulture,
				out var number) => number,
			_ => (int?)null
		};
		return parsed is { } result ? Math.Clamp(result, minimum, maximum) : fallback;
	}

	public static string? Background(JsonElement data)
	{
		return WidgetBackgroundColor.Normalize(String(data, GitHubWidgetKeys.BackgroundColorKey));
	}

	public static string Color(JsonElement data, string key, string fallback)
	{
		return WidgetBackgroundColor.NormalizeColor(String(data, key)) ?? fallback;
	}
}
