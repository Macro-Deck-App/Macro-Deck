using System.Collections;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MacroDeckHost.Integrations.Jira.Configuration;

internal sealed record JiraQueryDefinition(string Name, string Jql);

internal sealed record JiraBoardDefinition(long Id, string Name);

internal sealed partial class JiraWatchSettings : IEquatable<JiraWatchSettings>
{
	public const string ExampleIssueKey = "PROJ-123";

	public static readonly TimeSpan DefaultRefreshInterval = TimeSpan.FromSeconds(60);

	public static readonly TimeSpan MinimumRefreshInterval = TimeSpan.FromSeconds(30);

	public static readonly JiraWatchSettings Empty = new([], [], [], DefaultRefreshInterval);

	public JiraWatchSettings(
		IReadOnlyList<JiraQueryDefinition> queries,
		IReadOnlyList<string> issues,
		IReadOnlyList<JiraBoardDefinition> boards,
		TimeSpan refreshInterval)
	{
		Queries = queries;
		Issues = issues;
		Boards = boards;
		RefreshInterval = refreshInterval;
	}

	public IReadOnlyList<JiraQueryDefinition> Queries { get; }

	public IReadOnlyList<string> Issues { get; }

	public IReadOnlyList<JiraBoardDefinition> Boards { get; }

	public IReadOnlyList<long> BoardIds => [.. Boards.Select(board => board.Id)];

	public TimeSpan RefreshInterval { get; }

	public static JiraWatchSettings Read(
		string? queries,
		string? issues,
		string? boards,
		string? boardNames,
		string? refreshInterval)
	{
		var names = ParseBoardNames(boardNames);
		return new JiraWatchSettings(ParseQueries(queries) ?? [],
			[
				.. (ParseList(issues) ?? [])
				.Select(NormalizeIssueKey)
				.OfType<string>()
				.Distinct(StringComparer.Ordinal)
			],
			[
				.. ParseBoards(boards)
					.Select(id => new JiraBoardDefinition(id, names.GetValueOrDefault(id) ?? BoardValue(id)))
			],
			ParseRefreshInterval(refreshInterval) ?? DefaultRefreshInterval);
	}

	public static string? Text(JsonElement element)
	{
		return element.ValueKind switch
		{
			JsonValueKind.String => element.GetString(),
			JsonValueKind.Null or JsonValueKind.Undefined => null,
			_ => element.GetRawText()
		};
	}

	public static string? Text(object? value)
	{
		return value switch
		{
			null => null,
			string text => text,
			JsonElement element => Text(element),
			IReadOnlyDictionary<string, string> map => JsonSerializer.Serialize(map),
			IReadOnlyDictionary<string, object?> map => JsonSerializer.Serialize(map),
			IEnumerable sequence => JsonSerializer.Serialize(sequence),
			IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
			_ => value.ToString()
		};
	}

	public static IReadOnlyList<JiraQueryDefinition>? ParseQueries(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
		{
			return [];
		}

		try
		{
			using var document = JsonDocument.Parse(raw);
			var root = document.RootElement;
			var pairs = new List<JiraQueryDefinition>();
			switch (root.ValueKind)
			{
				case JsonValueKind.Object:
					foreach (var property in root.EnumerateObject())
					{
						pairs.Add(new JiraQueryDefinition(property.Name.Trim(),
							Text(property.Value)?.Trim() ?? string.Empty));
					}

					break;
				case JsonValueKind.Array:
					foreach (var item in root.EnumerateArray())
					{
						if (item.ValueKind != JsonValueKind.Object
							|| !item.TryGetProperty("key", out var key)
							|| key.ValueKind != JsonValueKind.String)
						{
							return null;
						}

						var value = item.TryGetProperty("value", out var jql) ? Text(jql) : null;
						pairs.Add(new JiraQueryDefinition(key.GetString()!.Trim(), value?.Trim() ?? string.Empty));
					}

					break;
				case JsonValueKind.Null:
					break;
				default:
					return null;
			}

			return pairs;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public static IReadOnlyList<string>? ParseList(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
		{
			return [];
		}

		var trimmed = raw.Trim();
		if (!trimmed.StartsWith('['))
		{
			return
			[
				.. trimmed.Split([',', ';', '\n', ' '],
					StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			];
		}

		try
		{
			using var document = JsonDocument.Parse(trimmed);
			if (document.RootElement.ValueKind != JsonValueKind.Array)
			{
				return null;
			}

			return
			[
				.. document.RootElement.EnumerateArray()
					.Select(Text)
					.OfType<string>()
					.Select(item => item.Trim())
					.Where(item => item.Length > 0)
			];
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public static string? NormalizeIssueKey(string? key)
	{
		var value = (key ?? string.Empty).Trim().ToUpperInvariant();
		return IssueKeyPattern().IsMatch(value) ? value : null;
	}

	public static long? ParseBoard(string? board)
	{
		return long.TryParse(board?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
			? id
			: null;
	}

	public static IReadOnlyList<long> ParseBoards(string? raw)
	{
		return [.. (ParseList(raw) ?? []).Select(ParseBoard).OfType<long>().Distinct()];
	}

	public static IReadOnlyDictionary<long, string> ParseBoardNames(string? raw)
	{
		var names = new Dictionary<long, string>();
		if (string.IsNullOrWhiteSpace(raw))
		{
			return names;
		}

		try
		{
			using var document = JsonDocument.Parse(raw);
			if (document.RootElement.ValueKind != JsonValueKind.Object)
			{
				return names;
			}

			foreach (var property in document.RootElement.EnumerateObject())
			{
				if (ParseBoard(property.Name) is { } id && Text(property.Value)?.Trim() is { Length: > 0 } name)
				{
					names[id] = name;
				}
			}
		}
		catch (JsonException)
		{
		}

		return names;
	}

	public static string SerializeBoards(IEnumerable<JiraBoardDefinition> boards)
	{
		return JsonSerializer.Serialize(boards.Select(board => BoardValue(board.Id)).ToList());
	}

	public static string SerializeBoardNames(IEnumerable<JiraBoardDefinition> boards)
	{
		return JsonSerializer.Serialize(boards.ToDictionary(board => BoardValue(board.Id), board => board.Name));
	}

	public static string BoardValue(long id)
	{
		return id.ToString(CultureInfo.InvariantCulture);
	}

	public static TimeSpan? ParseRefreshInterval(string? seconds)
	{
		if (!double.TryParse(seconds?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
			|| double.IsNaN(value)
			|| double.IsInfinity(value))
		{
			return null;
		}

		var interval = TimeSpan.FromSeconds(Math.Min(value, TimeSpan.FromDays(1).TotalSeconds));
		return interval < MinimumRefreshInterval ? MinimumRefreshInterval : interval;
	}

	public bool Equals(JiraWatchSettings? other)
	{
		return other is not null
			&& Queries.SequenceEqual(other.Queries)
			&& Issues.SequenceEqual(other.Issues, StringComparer.Ordinal)
			&& Boards.SequenceEqual(other.Boards)
			&& RefreshInterval == other.RefreshInterval;
	}

	public override bool Equals(object? obj)
	{
		return Equals(obj as JiraWatchSettings);
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(Queries.Count, Issues.Count, Boards.Count, RefreshInterval);
	}

	[GeneratedRegex("^[A-Z][A-Z0-9_]*-[0-9]+$")]
	private static partial Regex IssueKeyPattern();
}
