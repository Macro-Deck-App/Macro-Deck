using System.Globalization;
using MacroDeck.Sdk.Logging;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.Protocol;
using MacroDeckHost.Integrations.Jira.State;
using MacroDeckHost.Integrations.Jira.Variables;
using Serilog;

namespace MacroDeckHost.Integrations.Jira.Connections;

internal sealed class JiraInstance : IAsyncDisposable
{
	public const string AssignedJql = "assignee = currentUser() AND statusCategory != Done";

	public const string AssignedListJql = AssignedJql + " ORDER BY updated DESC";

	public const int ListSize = 50;

	public static readonly TimeSpan FailureInterval = TimeSpan.FromSeconds(60);

	private static readonly ILogger _logger = IntegrationLog.For<JiraInstance>(JiraIntegration.IntegrationId);

	private readonly IJiraClient _client;
	private readonly Func<IReadOnlyList<JiraDemand>> _demands;
	private readonly Action<JiraSnapshot> _publish;
	private readonly CancellationTokenSource _stop = new();
	private readonly SemaphoreSlim _pollGate = new(1, 1);
	private readonly SemaphoreSlim _wake = new(0, 1);
	private readonly Lock _sync = new();

	private JiraSnapshot _snapshot;
	private TimeSpan? _backoff;
	private Task? _loop;

	public JiraInstance(
		string entryId,
		string title,
		string variableKey,
		JiraConnectionSettings settings,
		JiraWatchSettings watch,
		IJiraClient client,
		Func<IReadOnlyList<JiraDemand>> demands,
		Action<JiraSnapshot> publish)
	{
		Settings = settings;
		Watch = watch;
		_client = client;
		_demands = demands;
		_publish = publish;

		var layout = JiraVariables.Layout(variableKey, watch);
		_snapshot = new JiraSnapshot(entryId, title, variableKey, settings.Site, JiraConnection.Connecting)
		{
			Queries =
			[
				.. layout.Queries.Select(pair => new JiraQueryState(pair.Query.Name, pair.Query.Jql, pair.Slug, null))
			],
			Issues = [.. layout.Issues.Select(pair => new JiraTrackedIssueState(pair.Key, pair.Slug, null))],
			Boards =
			[
				.. layout.Boards.Select(pair
					=> new JiraBoardState(pair.Board.Id, pair.Board.Name, pair.Slug, null))
			]
		};
	}

	public JiraSnapshot Snapshot
	{
		get
		{
			lock (_sync)
			{
				return _snapshot;
			}
		}
	}

	public IJiraClient Client => _client;

	public JiraConnectionSettings Settings { get; }

	public JiraWatchSettings Watch { get; }

	public void Start()
	{
		_loop ??= Task.Run(RunAsync);
	}

	public async Task PollAsync(CancellationToken cancellationToken)
	{
		using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stop.Token);
		await _pollGate.WaitAsync(stopping.Token);
		try
		{
			var current = Snapshot;
			JiraSnapshot next;
			try
			{
				next = await FetchAsync(current, stopping.Token);
				_backoff = null;
			}
			catch (JiraException exception) when (exception.Failure == JiraFailure.RateLimited)
			{
				_backoff = exception.RetryAfter ?? JiraClient.DefaultRetryAfter;
				_logger.Information("Jira {Title} is rate limited; waiting {Delay}", current.Title, _backoff);
				next = current.IsConnected ? current : current.Disconnected(JiraConnection.RateLimited);
			}
			catch (JiraException exception)
			{
				_backoff = null;
				next = Failed(current, exception);
			}

			lock (_sync)
			{
				_snapshot = next;
			}

			_publish(next);
		}
		finally
		{
			_pollGate.Release();
		}
	}

	public void RequestPoll()
	{
		if (_wake.CurrentCount == 0)
		{
			try
			{
				_wake.Release();
			}
			catch (SemaphoreFullException)
			{
			}
			catch (ObjectDisposedException)
			{
			}
		}
	}

	public async ValueTask DisposeAsync()
	{
		await _stop.CancelAsync();

		if (_loop is not null)
		{
			try
			{
				await _loop;
			}
			catch (OperationCanceledException)
			{
			}
		}

		_stop.Dispose();
		_pollGate.Dispose();
		_wake.Dispose();
	}

	private async Task<JiraSnapshot> FetchAsync(JiraSnapshot current, CancellationToken cancellationToken)
	{
		var myself = await _client.GetMyselfAsync(cancellationToken);
		var assigned = await _client.CountAsync(AssignedJql, cancellationToken);

		var queries = new List<JiraQueryState>(current.Queries.Count);
		foreach (var query in current.Queries)
		{
			queries.Add(query with { Count = await TryCountAsync(query.Jql, cancellationToken) });
		}

		var issues = new List<JiraTrackedIssueState>(current.Issues.Count);
		foreach (var issue in current.Issues)
		{
			issues.Add(issue with { Issue = await TryIssueAsync(issue.Key, cancellationToken) });
		}

		var boards = new List<JiraBoardState>(current.Boards.Count);
		foreach (var board in current.Boards)
		{
			boards.Add(board with { Sprint = await SprintAsync(board.Id, cancellationToken) });
		}

		var next = current with
		{
			Connection = JiraConnection.Connected,
			AccountId = myself.AccountId,
			DisplayName = myself.DisplayName,
			AssignedCount = assigned,
			Queries = queries,
			Issues = issues,
			Boards = boards
		};

		var demands = new Dictionary<JiraDemand, JiraDemandResult>();
		foreach (var demand in _demands())
		{
			demands[demand] = await DemandAsync(next, demand, cancellationToken);
		}

		return next with { Demands = demands };
	}

	private async Task<JiraDemandResult> DemandAsync(
		JiraSnapshot snapshot,
		JiraDemand demand,
		CancellationToken cancellationToken)
	{
		try
		{
			switch (demand.Kind)
			{
				case JiraDemandKind.Assigned:
					return new JiraDemandResult
					{
						Count = snapshot.AssignedCount,
						Issues = await _client.SearchAsync(AssignedListJql, ListSize, cancellationToken)
					};
				case JiraDemandKind.Query:
					var configured = snapshot.Queries.FirstOrDefault(query
						=> string.Equals(query.Jql, demand.Value, StringComparison.Ordinal));
					return new JiraDemandResult
					{
						Count = configured?.Count ?? await _client.CountAsync(demand.Value, cancellationToken),
						Issues = await _client.SearchAsync(demand.Value, ListSize, cancellationToken)
					};
				case JiraDemandKind.Issue:
					var tracked = snapshot.Issues.FirstOrDefault(issue => issue.Key == demand.Value)?.Issue;
					return new JiraDemandResult
						{ Issue = tracked ?? await _client.GetIssueAsync(demand.Value, cancellationToken) };
				default:
					var boardId = JiraWatchSettings.ParseBoard(demand.Value);
					if (boardId is null)
					{
						return new JiraDemandResult { Failure = JiraFailure.NotFound };
					}

					return new JiraDemandResult
					{
						Sprint = snapshot.Boards.FirstOrDefault(board => board.Id == boardId)?.Sprint
							?? await SprintAsync(boardId.Value, cancellationToken)
					};
			}
		}
		catch (JiraException exception) when (exception.Failure is JiraFailure.NotFound
			or JiraFailure.Rejected
			or JiraFailure.Forbidden)
		{
			return new JiraDemandResult { Failure = exception.Failure };
		}
	}

	private async Task<long?> TryCountAsync(string jql, CancellationToken cancellationToken)
	{
		try
		{
			return await _client.CountAsync(jql, cancellationToken);
		}
		catch (JiraException exception) when (exception.Failure is JiraFailure.Rejected or JiraFailure.NotFound)
		{
			return null;
		}
	}

	private async Task<JiraIssue?> TryIssueAsync(string key, CancellationToken cancellationToken)
	{
		try
		{
			return await _client.GetIssueAsync(key, cancellationToken);
		}
		catch (JiraException exception) when (exception.Failure is JiraFailure.NotFound or JiraFailure.Forbidden)
		{
			return null;
		}
	}

	internal async Task<JiraSprintState> SprintAsync(long boardId, CancellationToken cancellationToken)
	{
		IReadOnlyList<JiraSprint> sprints;
		try
		{
			sprints = await _client.GetActiveSprintsAsync(boardId, cancellationToken);
		}
		catch (JiraException exception) when (exception.Failure is JiraFailure.NotFound or JiraFailure.Forbidden)
		{
			return JiraSprintState.Missing(boardId);
		}
		catch (JiraException exception) when (exception.Failure == JiraFailure.Rejected)
		{
			// A board without sprints, such as a Kanban board, answers 400 instead of an empty list.
			return new JiraSprintState(boardId, null, 0, 0, false);
		}

		var active = Select(sprints);
		if (active is null)
		{
			return new JiraSprintState(boardId, null, 0, 0, false);
		}

		var id = active.Id.ToString(CultureInfo.InvariantCulture);
		var total = await _client.CountAsync($"sprint = {id}", cancellationToken);
		var done = await _client.CountAsync($"sprint = {id} AND statusCategory = Done", cancellationToken);
		return new JiraSprintState(boardId, active, total, done, false);
	}

	internal static JiraSprint? Select(IReadOnlyList<JiraSprint> sprints)
	{
		return sprints.OrderBy(sprint => sprint.EndDate ?? DateTimeOffset.MaxValue)
			.ThenBy(sprint => sprint.Id)
			.FirstOrDefault();
	}

	private static JiraSnapshot Failed(JiraSnapshot current, JiraException exception)
	{
		var connection = exception.Failure switch
		{
			JiraFailure.Unauthorized => JiraConnection.Unauthorized,
			JiraFailure.Forbidden => JiraConnection.Forbidden,
			JiraFailure.Timeout => JiraConnection.Timeout,
			JiraFailure.Unreachable => JiraConnection.Unreachable,
			_ => JiraConnection.Incompatible
		};

		if (current.Connection != connection)
		{
			_logger.Warning("Jira {Title} is {Failure}: {Message}", current.Title, connection, exception.Message);
		}

		return current.Disconnected(connection);
	}

	private async Task RunAsync()
	{
		var token = _stop.Token;

		while (!token.IsCancellationRequested)
		{
			try
			{
				await PollAsync(token);
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
				return;
			}
#pragma warning disable CA1031 // The poll loop must survive any single failed poll.
			catch (Exception exception)
#pragma warning restore CA1031
			{
				_logger.Error(exception, "Polling Jira {Title} failed", Snapshot.Title);
			}

			var delay = Snapshot.IsConnected ? Watch.RefreshInterval : FailureInterval;
			if (_backoff is { } backoff && backoff > delay)
			{
				delay = backoff;
			}

			try
			{
				await _wake.WaitAsync(delay, token);
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
				return;
			}
		}
	}
}
