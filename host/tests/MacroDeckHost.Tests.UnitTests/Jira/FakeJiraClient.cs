using System.Collections.Concurrent;
using MacroDeckHost.Integrations.Jira.Protocol;
using MacroDeckHost.Integrations.Jira.State;

namespace MacroDeckHost.Tests.UnitTests.Jira;

internal sealed class FakeJiraClient : IJiraClient
{
	public JiraFailure? Failure { get; set; }

	public JiraMyself Myself { get; set; } = new("account-1", "Alex Morgan");

	public ConcurrentDictionary<string, long> Counts { get; } = new(StringComparer.Ordinal);

	public ConcurrentDictionary<string, JiraException> RejectedQueries { get; } = new(StringComparer.Ordinal);

	public ConcurrentDictionary<string, JiraIssue> Issues { get; } = new(StringComparer.Ordinal);

	public ConcurrentDictionary<string, IReadOnlyList<JiraTransition>> Transitions { get; } =
		new(StringComparer.Ordinal);

	public List<JiraIssue> SearchResults { get; set; } = [];

	public List<JiraBoard> Boards { get; set; } = [];

	public JiraFailure? BoardsFailure { get; set; }

	public Dictionary<long, List<JiraSprint>> Sprints { get; } = [];

	public ConcurrentQueue<string> CountedJql { get; } = new();

	public ConcurrentQueue<string> SearchedJql { get; } = new();

	public ConcurrentQueue<(string Key, string TransitionId)> Transitioned { get; } = new();

	public ConcurrentQueue<(string Key, string AccountId)> Assigned { get; } = new();

	public ConcurrentQueue<JiraNewIssue> Created { get; } = new();

	public int MyselfCalls { get; private set; }

	public Task<JiraMyself> GetMyselfAsync(CancellationToken cancellationToken)
	{
		MyselfCalls++;
		ThrowIfFailing();
		return Task.FromResult(Myself);
	}

	public Task<IReadOnlyList<JiraIssue>> SearchAsync(string jql, int maxResults, CancellationToken cancellationToken)
	{
		ThrowIfFailing();
		SearchedJql.Enqueue(jql);
		return Task.FromResult<IReadOnlyList<JiraIssue>>([.. SearchResults.Take(maxResults)]);
	}

	public Task<long> CountAsync(string jql, CancellationToken cancellationToken)
	{
		ThrowIfFailing();
		CountedJql.Enqueue(jql);
		if (RejectedQueries.TryGetValue(jql, out var rejection))
		{
			throw rejection;
		}

		return Task.FromResult(Counts.GetValueOrDefault(jql));
	}

	public Task<JiraIssue> GetIssueAsync(string key, CancellationToken cancellationToken)
	{
		ThrowIfFailing();
		return Issues.TryGetValue(key, out var issue)
			? Task.FromResult(issue)
			: throw new JiraException(JiraFailure.NotFound, "missing");
	}

	public Task<IReadOnlyList<JiraTransition>> GetTransitionsAsync(string key, CancellationToken cancellationToken)
	{
		ThrowIfFailing();
		return Transitions.TryGetValue(key, out var transitions)
			? Task.FromResult(transitions)
			: throw new JiraException(JiraFailure.NotFound, "missing");
	}

	public Task TransitionAsync(string key, string transitionId, CancellationToken cancellationToken)
	{
		ThrowIfFailing();
		Transitioned.Enqueue((key, transitionId));
		return Task.CompletedTask;
	}

	public Task AssignAsync(string key, string accountId, CancellationToken cancellationToken)
	{
		ThrowIfFailing();
		if (!Issues.ContainsKey(key))
		{
			throw new JiraException(JiraFailure.NotFound, "missing");
		}

		Assigned.Enqueue((key, accountId));
		return Task.CompletedTask;
	}

	public Task<string> CreateIssueAsync(JiraNewIssue issue, CancellationToken cancellationToken)
	{
		ThrowIfFailing();
		Created.Enqueue(issue);
		return Task.FromResult("PROJ-200");
	}

	public Task<IReadOnlyList<JiraProject>> GetProjectsAsync(CancellationToken cancellationToken)
	{
		ThrowIfFailing();
		return Task.FromResult<IReadOnlyList<JiraProject>>([new JiraProject("10000", "PROJ", "Project")]);
	}

	public Task<IReadOnlyList<JiraNamedItem>> GetIssueTypesAsync(string project, CancellationToken cancellationToken)
	{
		ThrowIfFailing();
		return Task.FromResult<IReadOnlyList<JiraNamedItem>>(project == "PROJ"
			? [new JiraNamedItem("10001", "Task"), new JiraNamedItem("10002", "Bug")]
			: []);
	}

	public Task<IReadOnlyList<JiraNamedItem>> GetPrioritiesAsync(CancellationToken cancellationToken)
	{
		ThrowIfFailing();
		return Task.FromResult<IReadOnlyList<JiraNamedItem>>([new JiraNamedItem("3", "Medium")]);
	}

	public Task<IReadOnlyList<JiraBoard>> GetBoardsAsync(string? type, CancellationToken cancellationToken)
	{
		ThrowIfFailing();
		if (BoardsFailure is { } failure)
		{
			throw new JiraException(failure, "boards");
		}

		return Task.FromResult<IReadOnlyList<JiraBoard>>([
			.. Boards.Where(board => type is null || board.Type == type)
		]);
	}

	public Task<IReadOnlyList<JiraSprint>> GetActiveSprintsAsync(long boardId, CancellationToken cancellationToken)
	{
		ThrowIfFailing();
		return Sprints.TryGetValue(boardId, out var sprints)
			? Task.FromResult<IReadOnlyList<JiraSprint>>(sprints)
			: throw new JiraException(JiraFailure.NotFound, "board");
	}

	private void ThrowIfFailing()
	{
		if (Failure is { } failure)
		{
			throw new JiraException(failure, "failing");
		}
	}
}
