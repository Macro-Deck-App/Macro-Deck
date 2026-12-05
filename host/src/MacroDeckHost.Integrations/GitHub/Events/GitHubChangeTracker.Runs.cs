using System.Globalization;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Events;

internal sealed partial class GitHubChangeTracker
{
	private const int MaximumTrackedAttempts = 2000;

	private const int RunningRank = 1;

	private const int CompletedRank = 2;

	private static readonly TimeSpan _watchLifetime = TimeSpan.FromHours(24);

	private readonly Dictionary<(string EntryId, string Repository), RunLedger> _ledgers = [];
	private readonly Dictionary<(string EntryId, GitHubDemand Demand), RunWatch> _watches = [];

	public bool WatchRun(string entryId, string repository, long runId)
	{
		ArgumentNullException.ThrowIfNull(entryId);
		ArgumentNullException.ThrowIfNull(repository);

		if (!_ledgers.TryGetValue(LedgerKey(entryId, repository), out var ledger))
		{
			return false;
		}

		var attempts = ledger.Tracks.Where(pair => pair.Key.RunId == runId).ToList();
		int? target = null;
		if (attempts.Count > 0)
		{
			var latest = attempts.MaxBy(pair => pair.Key.Attempt);
			target = latest.Value.Rank == CompletedRank ? latest.Key.Attempt + 1 : latest.Key.Attempt;
		}

		var key = (entryId, GitHubTriggerDemands.Run(repository, runId));
		var watch = new RunWatch(repository, target, ledger.LastDate, _time.GetUtcNow() + _watchLifetime);
		if (_watches.TryGetValue(key, out var existing) && existing.Target is { } known && target is { } wanted)
		{
			watch = watch with { Target = Math.Max(known, wanted) };
		}

		_watches[key] = watch;
		return existing is null;
	}

	private bool Runs(
		DemandState state,
		GitHubDemand demand,
		GitHubWorkflowRuns runs,
		DateTimeOffset fetchedAt,
		bool prime,
		Context context)
	{
		var repository = demand.Params.Repository ?? string.Empty;
		var ledgerKey = LedgerKey(context.EntryId, repository);
		var created = false;
		if (!_ledgers.TryGetValue(ledgerKey, out var ledger))
		{
			ledger = new RunLedger(fetchedAt);
			_ledgers[ledgerKey] = ledger;
			created = true;
		}

		if (fetchedAt > ledger.LastDate)
		{
			ledger.LastDate = fetchedAt;
		}

		var previous = state.Present;
		state.Present = [.. runs.Items.Select(run => run.Id.ToString("D", CultureInfo.InvariantCulture))];
		if (prime && created)
		{
			foreach (var run in runs.Items)
			{
				var rank = Rank(run);
				ledger.Tracks.TryAdd((run.Id, run.RunAttempt),
					new RunTrack { Rank = rank, Started = rank >= RunningRank, Completed = rank == CompletedRank });
			}

			Trim(ledger);
			return false;
		}

		var baseline = prime ? ledger.Baseline : state.Baseline;
		foreach (var run in runs.Items.OrderBy(run => run.CreatedAt).ThenBy(run => run.RunAttempt))
		{
			Observe(ledger, run, repository, baseline, context);
		}

		// A run that leaves every list before finishing would never report its completion, so it is polled.
		var changed = false;
		var expires = _time.GetUtcNow() + _watchLifetime;
		foreach (var id in previous.Where(id => !state.Present.Contains(id)))
		{
			var runId = long.Parse(id, CultureInfo.InvariantCulture);
			var open = ledger.Tracks.Where(pair => pair.Key.RunId == runId && pair.Value.Rank < CompletedRank)
				.Select(pair => (int?)pair.Key.Attempt)
				.Max();
			var key = (context.EntryId, GitHubTriggerDemands.Run(repository, runId));
			if (open is { } attempt && !_watches.ContainsKey(key))
			{
				_watches[key] = new RunWatch(repository, attempt, ledger.LastDate, expires);
				changed = true;
			}
		}

		Trim(ledger);
		return changed;
	}

	private bool Watched(
		(string EntryId, GitHubDemand Demand) key,
		RunWatch watch,
		GitHubDemandResult result,
		Context context)
	{
		if (watch.Expires <= _time.GetUtcNow()
			|| !_ledgers.TryGetValue(LedgerKey(key.EntryId, watch.Repository), out var ledger))
		{
			_watches.Remove(key);
			return true;
		}

		if (result.Failure is { } failure)
		{
			if (failure.IsPermission || failure.Kind is GitHubFailureKind.NotFound or GitHubFailureKind.Invalid)
			{
				_watches.Remove(key);
				return true;
			}

			return false;
		}

		if (result is not { Stale: false, Data: GitHubWorkflowRun run })
		{
			return false;
		}

		Observe(ledger, run, watch.Repository, ledger.Baseline, context);
		var done = run.IsCompleted
			&& (watch.Target is { } target
				? run.RunAttempt >= target
				: watch.SawActive || run.RunStartedAt > watch.Since);
		if (done)
		{
			_watches.Remove(key);
			return true;
		}

		if (!run.IsCompleted && !watch.SawActive)
		{
			_watches[key] = watch with { SawActive = true };
		}

		return false;
	}

	private static void Observe(
		RunLedger ledger,
		GitHubWorkflowRun run,
		string repository,
		DateTimeOffset baseline,
		Context context)
	{
		var rank = Rank(run);
		var firstSeen = !ledger.Tracks.TryGetValue((run.Id, run.RunAttempt), out var track);
		if (track is null)
		{
			track = new RunTrack { Rank = -1 };
			ledger.Tracks[(run.Id, run.RunAttempt)] = track;
		}

		if (rank <= track.Rank)
		{
			return;
		}

		if (rank >= RunningRank && !track.Started)
		{
			track.Started = true;
			if (!firstSeen || run.RunStartedAt > baseline)
			{
				EmitRun(GitHubEventIds.WorkflowStarted, run, repository, run.RunStartedAt, context);
			}
		}

		if (rank == CompletedRank && !track.Completed)
		{
			track.Completed = true;
			if (firstSeen ? run.RunStartedAt > baseline : run.UpdatedAt > baseline)
			{
				EmitRun(GitHubEventIds.WorkflowCompleted, run, repository, run.UpdatedAt, context);
				if (run.IsFailed)
				{
					EmitRun(GitHubEventIds.WorkflowFailed, run, repository, run.UpdatedAt, context);
				}
			}
		}

		track.Rank = rank;
	}

	private static void EmitRun(
		string eventId,
		GitHubWorkflowRun run,
		string repository,
		DateTimeOffset? time,
		Context context)
	{
		context.Emit(eventId,
			repository,
			payload =>
			{
				payload[GitHubEventPayload.Workflow] = GitHubTriggerDemands.WorkflowFile(run.Path);
				payload[GitHubEventPayload.WorkflowName] = run.Name;
				payload[GitHubEventPayload.RunId] = run.Id;
				payload[GitHubEventPayload.RunNumber] = run.RunNumber;
				payload[GitHubEventPayload.Attempt] = run.RunAttempt;
				payload[GitHubEventPayload.Branch] = run.Branch ?? string.Empty;
				payload[GitHubEventPayload.Trigger] = run.Event ?? string.Empty;
				payload[GitHubEventPayload.Actor] = run.Actor ?? string.Empty;
				payload[GitHubEventPayload.Status] = run.Status;
				payload[GitHubEventPayload.Conclusion] = run.Conclusion ?? string.Empty;
				payload[GitHubEventPayload.Url] = run.Url ?? string.Empty;
				payload[GitHubEventPayload.Time] = Stamp(time);
			});
	}

	private static int Rank(GitHubWorkflowRun run)
	{
		return run.Status switch
		{
			"completed" => CompletedRank,
			"in_progress" => RunningRank,
			_ => 0
		};
	}

	private static void Trim(RunLedger ledger)
	{
		if (ledger.Tracks.Count <= MaximumTrackedAttempts)
		{
			return;
		}

		foreach (var key in ledger.Tracks.Keys.OrderBy(key => key.RunId)
			.Take(ledger.Tracks.Count - MaximumTrackedAttempts)
			.ToList())
		{
			ledger.Tracks.Remove(key);
		}
	}

	private void PruneRuns(DateTimeOffset now)
	{
		var wanted = _active.Where(key => key.Demand.Kind == GitHubDemandKind.WorkflowRuns)
			.Select(key => LedgerKey(key.EntryId, key.Demand.Params.Repository ?? string.Empty))
			.ToHashSet();
		foreach (var key in _ledgers.Keys.Where(key => !wanted.Contains(key)).ToList())
		{
			_ledgers.Remove(key);
		}

		foreach (var (key, watch) in _watches.ToList())
		{
			if (watch.Expires <= now || !wanted.Contains(LedgerKey(key.EntryId, watch.Repository)))
			{
				_watches.Remove(key);
			}
		}
	}

	private void ResetRuns(string entryId)
	{
		foreach (var key in _ledgers.Keys.Where(key => key.EntryId == entryId).ToList())
		{
			_ledgers.Remove(key);
		}

		foreach (var key in _watches.Keys.Where(key => key.EntryId == entryId).ToList())
		{
			_watches.Remove(key);
		}
	}

	private static (string EntryId, string Repository) LedgerKey(string entryId, string repository)
	{
		return (entryId, repository.ToUpperInvariant());
	}

	private sealed class RunLedger(DateTimeOffset baseline)
	{
		public DateTimeOffset Baseline { get; } = baseline;

		public DateTimeOffset LastDate { get; set; } = baseline;

		public Dictionary<(long RunId, int Attempt), RunTrack> Tracks { get; } = [];
	}

	private sealed class RunTrack
	{
		public int Rank { get; set; }

		public bool Started { get; set; }

		public bool Completed { get; set; }
	}

	private sealed record RunWatch(string Repository, int? Target, DateTimeOffset Since, DateTimeOffset Expires)
	{
		public bool SawActive { get; init; }
	}
}
