namespace MacroDeckHost.Integrations.Jira.State;

public enum JiraConnection
{
	Connecting,

	Connected,

	Unauthorized,

	Forbidden,

	Unreachable,

	Timeout,

	RateLimited,

	Incompatible
}

public enum JiraFailure
{
	Unauthorized,

	Forbidden,

	NotFound,

	RateLimited,

	Timeout,

	Unreachable,

	Incompatible,

	Rejected
}

public static class JiraStatusCategories
{
	public const string New = "new";

	public const string InProgress = "indeterminate";

	public const string Done = "done";
}

public sealed record JiraIssue(
	string Key,
	string Summary,
	string Status,
	string StatusCategory,
	string? Assignee,
	string? Priority = null,
	string? IssueType = null);

public sealed record JiraSprint(long Id, string Name, DateTimeOffset? EndDate);

public sealed record JiraSprintState(long BoardId, JiraSprint? Sprint, long? Total, long? Done, bool BoardMissing)
{
	public static JiraSprintState Missing(long boardId)
	{
		return new JiraSprintState(boardId, null, null, null, true);
	}
}

public sealed record JiraBoardState(long Id, string Name, string Slug, JiraSprintState? Sprint);

public sealed record JiraQueryState(string Name, string Jql, string Slug, long? Count);

public sealed record JiraTrackedIssueState(string Key, string Slug, JiraIssue? Issue);

public enum JiraDemandKind
{
	Assigned,

	Query,

	Issue,

	Board
}

public sealed record JiraDemand(JiraDemandKind Kind, string Value)
{
	public static readonly JiraDemand Assigned = new(JiraDemandKind.Assigned, string.Empty);
}

public sealed record JiraDemandResult
{
	public long? Count { get; init; }

	public IReadOnlyList<JiraIssue> Issues { get; init; } = [];

	public JiraIssue? Issue { get; init; }

	public JiraSprintState? Sprint { get; init; }

	public JiraFailure? Failure { get; init; }
}

public sealed record JiraSnapshot(
	string EntryId,
	string Title,
	string VariableKey,
	Uri Site,
	JiraConnection Connection)
{
	public string? AccountId { get; init; }

	public string? DisplayName { get; init; }

	public long? AssignedCount { get; init; }

	public IReadOnlyList<JiraQueryState> Queries { get; init; } = [];

	public IReadOnlyList<JiraTrackedIssueState> Issues { get; init; } = [];

	public IReadOnlyList<JiraBoardState> Boards { get; init; } = [];

	public IReadOnlyDictionary<JiraDemand, JiraDemandResult> Demands { get; init; } =
		new Dictionary<JiraDemand, JiraDemandResult>();

	public bool IsConnected => Connection == JiraConnection.Connected;

	public JiraSnapshot Disconnected(JiraConnection connection)
	{
		return new JiraSnapshot(EntryId, Title, VariableKey, Site, connection)
		{
			Queries = [.. Queries.Select(query => query with { Count = null })],
			Issues = [.. Issues.Select(issue => issue with { Issue = null })],
			Boards = [.. Boards.Select(board => board with { Sprint = null })]
		};
	}
}
