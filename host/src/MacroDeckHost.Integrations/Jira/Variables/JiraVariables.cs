using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Sdk.Identity;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.State;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Variables;

namespace MacroDeckHost.Integrations.Jira.Variables;

internal enum JiraVariableKind
{
	IsReachable,

	AssignedCount,

	QueryCount,

	IssueStatus,

	IssueStatusCategory,

	IssueSummary,

	IssueAssignee,

	SprintName,

	SprintEnd,

	SprintTotal,

	SprintDone,

	SprintProgress,

	SprintDaysLeft
}

internal sealed record JiraVariableRef(string EntryId, JiraVariableKind Kind, string? Slug);

internal sealed record JiraVariableLayout(
	IReadOnlyList<(JiraQueryDefinition Query, string Slug)> Queries,
	IReadOnlyList<(string Key, string Slug)> Issues,
	IReadOnlyList<(JiraBoardDefinition Board, string Slug)> Boards);

internal static class JiraVariables
{
	public const string Prefix = "jira_";

	public const int MaximumKeyLength = 20;

	private const string QueryInfix = "_query_";

	private const string IssueInfix = "_issue_";

	private const string SprintInfix = "_sprint_";

	private const string LongestIssueSuffix = "_status_category";

	private const string LongestSprintSuffix = "_days_left";

	private const string QuerySuffix = "_count";

	private static readonly TimeSpan _refreshInterval = TimeSpan.FromSeconds(5);

	private static readonly IReadOnlyList<(string Suffix, JiraVariableKind Kind)> _issueFields =
	[
		("status", JiraVariableKind.IssueStatus),
		("status_category", JiraVariableKind.IssueStatusCategory),
		("summary", JiraVariableKind.IssueSummary),
		("assignee", JiraVariableKind.IssueAssignee)
	];

	private static readonly IReadOnlyList<(string Suffix, JiraVariableKind Kind)> _sprintFields =
	[
		("name", JiraVariableKind.SprintName),
		("end", JiraVariableKind.SprintEnd),
		("total", JiraVariableKind.SprintTotal),
		("done", JiraVariableKind.SprintDone),
		("progress", JiraVariableKind.SprintProgress),
		("days_left", JiraVariableKind.SprintDaysLeft)
	];

	public static JiraVariableLayout Layout(string variableKey, JiraWatchSettings watch)
	{
		ArgumentNullException.ThrowIfNull(watch);

		var queryRoom = MacroDeckId.MaxDeclaredLocalIdLength
			- Prefix.Length
			- variableKey.Length
			- QueryInfix.Length
			- QuerySuffix.Length;
		var issueRoom = MacroDeckId.MaxDeclaredLocalIdLength
			- Prefix.Length
			- variableKey.Length
			- IssueInfix.Length
			- LongestIssueSuffix.Length;

		var boardRoom = MacroDeckId.MaxDeclaredLocalIdLength
			- Prefix.Length
			- variableKey.Length
			- SprintInfix.Length
			- LongestSprintSuffix.Length;

		var querySlugs = Slugs(watch.Queries.Select(query => query.Name).ToList(), queryRoom);
		var issueSlugs = Slugs(watch.Issues, issueRoom);
		var boardSlugs = Slugs(watch.Boards.Select(board => board.Name).ToList(), boardRoom);

		return new JiraVariableLayout([.. watch.Queries.Zip(querySlugs)],
			[.. watch.Issues.Zip(issueSlugs)],
			[.. watch.Boards.Zip(boardSlugs)]);
	}

	internal static IReadOnlyList<string> Slugs(IReadOnlyList<string> names, int room)
	{
		var used = new HashSet<string>(StringComparer.Ordinal);
		var slugs = new List<string>(names.Count);
		for (var index = 0; index < names.Count; index++)
		{
			var sanitized = ConfigurationIdentityAllocator.Sanitize(names[index]);
			var baseSlug = sanitized.Length == 0 ? (index + 1).ToString(CultureInfo.InvariantCulture) : sanitized;
			var slug = Truncate(baseSlug, room);
			var suffix = 2;
			while (!used.Add(slug))
			{
				var tail = "_" + suffix.ToString(CultureInfo.InvariantCulture);
				slug = Truncate(baseSlug, room - tail.Length) + tail;
				suffix++;
			}

			slugs.Add(slug);
		}

		return slugs;
	}

	public static IReadOnlyList<VariableDefinition> Declare(JiraSnapshot snapshot)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		var configuration = new VariableConfiguration(snapshot.EntryId, snapshot.Title);
		return
		[
			.. Definitions(snapshot.VariableKey,
					snapshot.Queries.Select(query => (query.Slug, (LocalizedText)query.Name)).ToList(),
					snapshot.Issues.Select(issue => (issue.Slug, (LocalizedText)issue.Key)).ToList(),
					snapshot.Boards.Select(board => (board.Slug, (LocalizedText)board.Name)).ToList())
				.Select(definition => definition with { Configuration = configuration })
		];
	}

	public static IReadOnlyList<VariableDefinition> Template()
	{
		return
		[
			.. Definitions(VariableNameTemplate.Placeholder("site"),
				[(VariableNameTemplate.Placeholder("query"), Strings.TemplateQuery())],
				[(VariableNameTemplate.Placeholder("issue"), Strings.TemplateIssue())],
				[(VariableNameTemplate.Placeholder("board"), Strings.TemplateBoard())])
		];
	}

	public static IReadOnlyDictionary<string, JiraVariableRef> Index(IEnumerable<JiraSnapshot> snapshots)
	{
		var index = new Dictionary<string, JiraVariableRef>(StringComparer.Ordinal);
		foreach (var snapshot in snapshots)
		{
			foreach (var (name, reference) in Names(snapshot.EntryId,
				snapshot.VariableKey,
				snapshot.Queries.Select(query => query.Slug),
				snapshot.Issues.Select(issue => issue.Slug),
				snapshot.Boards.Select(board => board.Slug)))
			{
				if (VariableDefinitionId.FromName(name) is { } id)
				{
					index[id] = reference;
				}
			}
		}

		return index;
	}

	public static IReadOnlySet<string> DefinitionIds(string variableKey, JiraWatchSettings watch)
	{
		var layout = Layout(variableKey, watch);
		return Names(string.Empty,
				variableKey,
				layout.Queries.Select(query => query.Slug),
				layout.Issues.Select(issue => issue.Slug),
				layout.Boards.Select(board => board.Slug))
			.Select(pair => VariableDefinitionId.FromName(pair.Name))
			.OfType<string>()
			.ToHashSet(StringComparer.Ordinal);
	}

	public static bool IsOwnDefinitionId(string definitionId)
	{
		return definitionId.Replace('-', '_').StartsWith(Prefix, StringComparison.Ordinal);
	}

	public static VariableReading Read(JiraSnapshot? snapshot, JiraVariableRef reference, DateTimeOffset now)
	{
		ArgumentNullException.ThrowIfNull(reference);

		if (snapshot is null)
		{
			return VariableReading.Unavailable;
		}

		if (reference.Kind == JiraVariableKind.IsReachable)
		{
			return VariableReading.Of(snapshot.IsConnected);
		}

		if (!snapshot.IsConnected)
		{
			return VariableReading.Unavailable;
		}

		var value = reference.Kind switch
		{
			JiraVariableKind.AssignedCount => snapshot.AssignedCount,
			JiraVariableKind.QueryCount => snapshot.Queries.FirstOrDefault(query => query.Slug == reference.Slug)
				?.Count,
			JiraVariableKind.IssueStatus => Issue(snapshot, reference)?.Status,
			JiraVariableKind.IssueStatusCategory => Issue(snapshot, reference)?.StatusCategory,
			JiraVariableKind.IssueSummary => Issue(snapshot, reference)?.Summary,
			JiraVariableKind.IssueAssignee => Issue(snapshot, reference) is { } issue
				? issue.Assignee ?? string.Empty
				: null,
			_ => Sprint(snapshot.Boards.FirstOrDefault(board => board.Slug == reference.Slug)?.Sprint,
				reference.Kind,
				now)
		};

		return value is null ? VariableReading.Unavailable : VariableReading.Of(value);
	}

	internal static double Progress(long total, long done)
	{
		return total <= 0 ? 0 : Math.Round(done * 100d / total, 1);
	}

	internal static long DaysLeft(DateTimeOffset end, DateTimeOffset now)
	{
		return Math.Max(0, (long)Math.Ceiling((end - now).TotalDays));
	}

	private static object? Sprint(JiraSprintState? state, JiraVariableKind kind, DateTimeOffset now)
	{
		if (state is null || state.BoardMissing)
		{
			return null;
		}

		if (state.Sprint is not { } sprint)
		{
			return kind switch
			{
				JiraVariableKind.SprintName => string.Empty,
				JiraVariableKind.SprintTotal => 0L,
				_ => null
			};
		}

		return kind switch
		{
			JiraVariableKind.SprintName => sprint.Name,
			JiraVariableKind.SprintEnd => sprint.EndDate?.ToString("o", CultureInfo.InvariantCulture) ?? string.Empty,
			JiraVariableKind.SprintTotal => state.Total,
			JiraVariableKind.SprintDone => state.Done,
			JiraVariableKind.SprintProgress => state is { Total: { } total, Done: { } done }
				? Progress(total, done)
				: null,
			JiraVariableKind.SprintDaysLeft => sprint.EndDate is { } end ? DaysLeft(end, now) : null,
			_ => null
		};
	}

	private static JiraIssue? Issue(JiraSnapshot snapshot, JiraVariableRef reference)
	{
		return snapshot.Issues.FirstOrDefault(issue => issue.Slug == reference.Slug)?.Issue;
	}

	private static IEnumerable<(string Name, JiraVariableRef Reference)> Names(
		string entryId,
		string variableKey,
		IEnumerable<string> querySlugs,
		IEnumerable<string> issueSlugs,
		IEnumerable<string> boardSlugs)
	{
		var root = Prefix + variableKey;
		yield return ($"{root}_is_reachable", new JiraVariableRef(entryId, JiraVariableKind.IsReachable, null));
		yield return ($"{root}_assigned_count", new JiraVariableRef(entryId, JiraVariableKind.AssignedCount, null));

		foreach (var slug in querySlugs)
		{
			yield return ($"{root}{QueryInfix}{slug}{QuerySuffix}",
				new JiraVariableRef(entryId, JiraVariableKind.QueryCount, slug));
		}

		foreach (var slug in issueSlugs)
		{
			foreach (var (suffix, kind) in _issueFields)
			{
				yield return ($"{root}{IssueInfix}{slug}_{suffix}", new JiraVariableRef(entryId, kind, slug));
			}
		}

		foreach (var slug in boardSlugs)
		{
			foreach (var (suffix, kind) in _sprintFields)
			{
				yield return ($"{root}{SprintInfix}{slug}_{suffix}", new JiraVariableRef(entryId, kind, slug));
			}
		}
	}

	private static IEnumerable<VariableDefinition> Definitions(
		string variableKey,
		IReadOnlyList<(string Slug, LocalizedText Name)> queries,
		IReadOnlyList<(string Slug, LocalizedText Key)> issues,
		IReadOnlyList<(string Slug, LocalizedText Name)> boards)
	{
		var root = Prefix + variableKey;
		yield return Define($"{root}_is_reachable", VariableType.Boolean, Strings.IsReachable());
		yield return Define($"{root}_assigned_count", VariableType.Numeric, Strings.AssignedCount(), 0);

		foreach (var (slug, name) in queries)
		{
			yield return Define($"{root}{QueryInfix}{slug}{QuerySuffix}",
				VariableType.Numeric,
				Strings.QueryCount(name),
				0);
		}

		foreach (var (slug, key) in issues)
		{
			var issueRoot = $"{root}{IssueInfix}{slug}";
			yield return Define($"{issueRoot}_status", VariableType.Text, Strings.IssueStatus(key));
			yield return Define($"{issueRoot}_status_category", VariableType.Text, Strings.IssueStatusCategory(key));
			yield return Define($"{issueRoot}_summary", VariableType.Text, Strings.IssueSummary(key));
			yield return Define($"{issueRoot}_assignee", VariableType.Text, Strings.IssueAssignee(key));
		}

		foreach (var (slug, name) in boards)
		{
			var sprintRoot = $"{root}{SprintInfix}{slug}";
			yield return Define($"{sprintRoot}_name", VariableType.Text, Strings.SprintName(name));
			yield return Define($"{sprintRoot}_end", VariableType.Text, Strings.SprintEnd(name));
			yield return Define($"{sprintRoot}_total", VariableType.Numeric, Strings.SprintTotal(name), 0);
			yield return Define($"{sprintRoot}_done", VariableType.Numeric, Strings.SprintDone(name), 0);
			var progress = Define($"{sprintRoot}_progress", VariableType.Numeric, Strings.SprintProgress(name), 1);
			yield return progress with { Unit = "%", SemanticKind = VariableSemanticKinds.Percentage };
			yield return Define($"{sprintRoot}_days_left", VariableType.Numeric, Strings.SprintDaysLeft(name), 0);
		}
	}

	private static VariableDefinition Define(
		string name,
		VariableType type,
		LocalizedText label,
		int? decimalPlaces = null)
	{
		return VariableDefinition.Eager(name, type, decimalPlaces, _refreshInterval) with { DisplayName = label };
	}

	private static string Truncate(string value, int room)
	{
		return value.Length <= room ? value : value[..Math.Max(1, room)].TrimEnd('_');
	}
}
