using System.Globalization;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Events;

internal sealed record GitHubTriggerEvent(string EventId, IReadOnlyDictionary<string, object?> Payload);

internal sealed partial class GitHubChangeTracker
{
	private static readonly TimeSpan _checkLifetime = TimeSpan.FromHours(1);

	private readonly TimeProvider _time;
	private readonly Dictionary<(string EntryId, GitHubDemand Demand), DemandState> _states = [];
	private readonly Dictionary<string, GitHubSeenSet> _fired = new(StringComparer.Ordinal);
	private readonly Dictionary<(string EntryId, GitHubDemand Demand), TimelineCheck> _checks = [];
	private readonly Dictionary<string, GitHubAccountSnapshot> _identities = new(StringComparer.Ordinal);

	private HashSet<(string EntryId, GitHubDemand Demand)> _active = [];

	public GitHubChangeTracker(TimeProvider time)
	{
		_time = time;
	}

	public IReadOnlyList<(string EntryId, GitHubDemand Demand)> Extras => [.. _checks.Keys, .. _watches.Keys];

	public void SetActive(IEnumerable<(string EntryId, GitHubDemand Demand)> demands)
	{
		_active = [.. demands];
		foreach (var key in _states.Keys.Where(key => !_active.Contains(key)).ToList())
		{
			_states.Remove(key);
		}

		var now = _time.GetUtcNow();
		foreach (var (key, check) in _checks.ToList())
		{
			if (check.Expires <= now || !_active.Contains((key.EntryId, check.Source)))
			{
				_checks.Remove(key);
			}
		}

		PruneRuns(now);
	}

	public bool Accounts(IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		var changed = false;
		var current = accounts.ToDictionary(account => account.EntryId, StringComparer.Ordinal);
		foreach (var entryId in _identities.Keys.Where(entryId => !current.ContainsKey(entryId)).ToList())
		{
			_identities.Remove(entryId);
			changed |= Reset(entryId);
		}

		foreach (var account in accounts)
		{
			if (_identities.TryGetValue(account.EntryId, out var known) && !SameIdentity(known, account))
			{
				changed |= Reset(account.EntryId);
			}

			_identities[account.EntryId] = account;
		}

		return changed;
	}

	public IReadOnlyList<GitHubTriggerEvent> Prime(
		(string EntryId, GitHubDemand Demand) key,
		GitHubDemandResult cached,
		GitHubAccountSnapshot? account)
	{
		if (_states.ContainsKey(key))
		{
			return [];
		}

		return Observe(new GitHubDataChangedEventArgs(key.EntryId, key.Demand, null, cached), account, out _);
	}

	public IReadOnlyList<GitHubTriggerEvent> Observe(
		GitHubDataChangedEventArgs args,
		GitHubAccountSnapshot? account,
		out bool extrasChanged)
	{
		ArgumentNullException.ThrowIfNull(args);

		extrasChanged = false;
		var key = (args.EntryId, args.Demand);
		var events = new List<GitHubTriggerEvent>();
		var context = new Context(args.EntryId, account?.Login, events);

		if (_checks.TryGetValue(key, out var check))
		{
			extrasChanged = Timeline(key, check, args.Current, context);
			return events;
		}

		if (_watches.TryGetValue(key, out var watch))
		{
			extrasChanged = Watched(key, watch, args.Current, context);
			return events;
		}

		if (!_active.Contains(key) || args.Current is not { Failure: null, Stale: false, Data: { } data })
		{
			return events;
		}

		var prime = !_states.TryGetValue(key, out var state);
		if (state is null)
		{
			state = new DemandState(args.Current.FetchedAt);
			_states[key] = state;
		}

		var demand = args.Demand;
		var repository = demand.Params.Repository ?? string.Empty;
		switch (data)
		{
			case GitHubList<GitHubIssue> issues:
				NewItems(state, repository, issues, prime, context);
				break;
			case GitHubList<GitHubIssueEvent> issueEvents:
				IssueEvents(state, repository, issueEvents, prime, context);
				break;
			case GitHubList<GitHubPullRequest> pulls:
				Merged(state, repository, pulls, prime, context);
				break;
			case GitHubIssueSearch search:
				extrasChanged = Search(state, demand, search, prime, context);
				break;
			case GitHubWorkflowRuns runs:
				extrasChanged = Runs(state, demand, runs, args.Current.FetchedAt, prime, context);
				break;
			case GitHubNotifications notifications:
				Notifications(state, notifications, prime, context);
				break;
			case GitHubList<GitHubRelease> releases:
				Releases(state, repository, releases, prime, context);
				break;
			case GitHubList<GitHubDeployment> deployments:
				Deployments(state, repository, deployments, prime, context);
				break;
			case GitHubList<GitHubSecurityAlert> alerts:
				Alerts(state, demand, alerts, prime, context);
				break;
			case GitHubStatusSummary summary:
				Status(state, summary, prime, context);
				break;
		}

		return events;
	}

	private static bool SameIdentity(GitHubAccountSnapshot known, GitHubAccountSnapshot current)
	{
		return (known.Login is null
				|| current.Login is null
				|| string.Equals(known.Login, current.Login, StringComparison.OrdinalIgnoreCase))
			&& (!known.Scopes.Known || !current.Scopes.Known || known.Scopes == current.Scopes)
			&& known.Endpoints == current.Endpoints
			&& known.TokenKind == current.TokenKind;
	}

	private bool Reset(string entryId)
	{
		foreach (var key in _states.Keys.Where(key => key.EntryId == entryId).ToList())
		{
			_states.Remove(key);
		}

		var extras = _checks.Count + _watches.Count;
		foreach (var key in _checks.Keys.Where(key => key.EntryId == entryId).ToList())
		{
			_checks.Remove(key);
		}

		ResetRuns(entryId);
		return extras != _checks.Count + _watches.Count;
	}

	private GitHubSeenSet Fired(string entryId)
	{
		if (!_fired.TryGetValue(entryId, out var fired))
		{
			fired = new GitHubSeenSet();
			_fired[entryId] = fired;
		}

		return fired;
	}

	private static void NewItems(
		DemandState state,
		string repository,
		GitHubList<GitHubIssue> issues,
		bool prime,
		Context context)
	{
		foreach (var issue in issues.OrderBy(issue => issue.CreatedAt))
		{
			if (issue.CreatedAt > state.Baseline
				&& state.Seen.Add(issue.Id.ToString("D", CultureInfo.InvariantCulture))
				&& !prime)
			{
				context.Emit(issue.IsPullRequest ? GitHubEventIds.NewPullRequest : GitHubEventIds.NewIssue,
					repository,
					payload =>
					{
						payload[GitHubEventPayload.Number] = issue.Number;
						payload[GitHubEventPayload.Title] = issue.Title;
						payload[GitHubEventPayload.Url] = issue.Url;
						payload[GitHubEventPayload.Author] = issue.Author ?? string.Empty;
						payload[GitHubEventPayload.Time] = Stamp(issue.CreatedAt);
					});
			}
		}
	}

	private void IssueEvents(
		DemandState state,
		string repository,
		GitHubList<GitHubIssueEvent> issueEvents,
		bool prime,
		Context context)
	{
		foreach (var issueEvent in issueEvents.OrderBy(issueEvent => issueEvent.CreatedAt))
		{
			if (issueEvent.IsPullRequest
				|| issueEvent.CreatedAt <= state.Baseline
				|| !state.Seen.Add(issueEvent.Id.ToString("D", CultureInfo.InvariantCulture)))
			{
				continue;
			}

			if (issueEvent.Event == "assigned" && issueEvent.Assignee is { } assignee)
			{
				var fresh = Fired(context.EntryId)
					.Add(AssignedKey(repository, issueEvent.IssueNumber, assignee, issueEvent.CreatedAt));
				if (fresh && !prime)
				{
					context.Emit(GitHubEventIds.IssueAssigned,
						repository,
						payload =>
						{
							IssueEventPayload(payload, issueEvent);
							payload[GitHubEventPayload.Assignee] = assignee;
						});
				}
			}
			else if (issueEvent.Event == "closed" && !prime)
			{
				context.Emit(GitHubEventIds.IssueClosed,
					repository,
					payload => IssueEventPayload(payload, issueEvent));
			}
		}
	}

	private static void IssueEventPayload(Dictionary<string, object?> payload, GitHubIssueEvent issueEvent)
	{
		payload[GitHubEventPayload.Number] = issueEvent.IssueNumber;
		payload[GitHubEventPayload.Title] = issueEvent.IssueTitle ?? string.Empty;
		payload[GitHubEventPayload.Url] = issueEvent.IssueUrl ?? string.Empty;
		payload[GitHubEventPayload.Actor] = issueEvent.Actor ?? string.Empty;
		payload[GitHubEventPayload.Time] = Stamp(issueEvent.CreatedAt);
	}

	private static void Merged(
		DemandState state,
		string repository,
		GitHubList<GitHubPullRequest> pulls,
		bool prime,
		Context context)
	{
		foreach (var pull in pulls.OrderBy(pull => pull.MergedAt))
		{
			if (pull.MergedAt > state.Baseline
				&& state.Seen.Add(pull.Id.ToString("D", CultureInfo.InvariantCulture))
				&& !prime)
			{
				context.Emit(GitHubEventIds.PullRequestMerged,
					repository,
					payload =>
					{
						payload[GitHubEventPayload.Number] = pull.Number;
						payload[GitHubEventPayload.Title] = pull.Title;
						payload[GitHubEventPayload.Url] = pull.Url;
						payload[GitHubEventPayload.Author] = pull.Author ?? string.Empty;
						payload[GitHubEventPayload.Head] = pull.Head ?? string.Empty;
						payload[GitHubEventPayload.Base] = pull.Base ?? string.Empty;
						payload[GitHubEventPayload.Time] = Stamp(pull.MergedAt);
					});
			}
		}
	}

	private bool Search(DemandState state, GitHubDemand demand, GitHubIssueSearch search, bool prime, Context context)
	{
		var previous = state.Present;
		state.Present = [.. search.Items.Select(item => item.Id)];
		if (prime)
		{
			return false;
		}

		// An item entering the result may only have moved into the page, so its timeline decides.
		var changed = false;
		var expires = _time.GetUtcNow() + _checkLifetime;
		foreach (var item in search.Items.Where(item => !previous.Contains(item.Id)))
		{
			var key = (context.EntryId, GitHubTriggerDemands.Timeline(item.Repository, item.Number));
			if (!_checks.ContainsKey(key))
			{
				_checks[key] = new TimelineCheck(demand, item, state.Baseline, expires);
				changed = true;
			}
		}

		return changed;
	}

	private bool Timeline(
		(string EntryId, GitHubDemand Demand) key,
		TimelineCheck check,
		GitHubDemandResult result,
		Context context)
	{
		if (result.Failure is { } failure)
		{
			if (failure.IsPermission || failure.Kind is GitHubFailureKind.NotFound or GitHubFailureKind.Invalid)
			{
				_checks.Remove(key);
				return true;
			}

			return false;
		}

		if (result is not { Stale: false, Data: GitHubList<GitHubTimelineEvent> timeline })
		{
			return false;
		}

		_checks.Remove(key);
		var item = check.Item;
		var assigned = check.Source == GitHubTriggerDemands.Assigned;
		var reviewFired = false;
		foreach (var entry in timeline.OrderBy(entry => entry.CreatedAt))
		{
			var forAccount = string.Equals(entry.Subject, context.Login, StringComparison.OrdinalIgnoreCase)
				|| !assigned && entry.SubjectIsTeam;
			if (entry.CreatedAt <= check.Baseline || context.Login is null || !forAccount)
			{
				continue;
			}

			if (assigned && entry.Type == "AssignedEvent")
			{
				var fired = AssignedKey(item.Repository, item.Number, context.Login, entry.CreatedAt);
				if (Fired(context.EntryId).Add(fired))
				{
					context.Emit(GitHubEventIds.IssueAssigned,
						item.Repository,
						payload =>
						{
							SearchPayload(payload, item, entry);
							payload[GitHubEventPayload.Assignee] = context.Login;
						});
				}
			}
			else if (!assigned
				&& !reviewFired
				&& entry.Type == "ReviewRequestedEvent"
				&& Fired(context.EntryId).Add("review|" + entry.Id))
			{
				reviewFired = true;
				context.Emit(GitHubEventIds.ReviewRequested,
					item.Repository,
					payload =>
					{
						SearchPayload(payload, item, entry);
						payload[GitHubEventPayload.Author] = item.Author ?? string.Empty;
					});
			}
		}

		return true;
	}

	private static void SearchPayload(
		Dictionary<string, object?> payload,
		GitHubIssueItem item,
		GitHubTimelineEvent entry)
	{
		payload[GitHubEventPayload.Number] = item.Number;
		payload[GitHubEventPayload.Title] = item.Title;
		payload[GitHubEventPayload.Url] = item.Url;
		payload[GitHubEventPayload.Actor] = entry.Actor ?? string.Empty;
		payload[GitHubEventPayload.Time] = Stamp(entry.CreatedAt);
	}

	private static void Notifications(
		DemandState state,
		GitHubNotifications notifications,
		bool prime,
		Context context)
	{
		foreach (var notification in notifications.Items.OrderBy(notification => notification.UpdatedAt))
		{
			if (notification.UpdatedAt is not { } updated)
			{
				continue;
			}

			var known = state.Updated.TryGetValue(notification.Id, out var last);
			if (!known || updated > last)
			{
				state.Updated[notification.Id] = updated;
			}

			if (prime || !notification.Unread || updated <= state.Baseline || known && updated <= last)
			{
				continue;
			}

			context.Emit(GitHubEventIds.NewNotification,
				notification.Repository,
				payload =>
				{
					payload[GitHubEventPayload.ThreadId] = notification.Id;
					payload[GitHubEventPayload.Title] = notification.Title;
					payload[GitHubEventPayload.Type] = notification.SubjectType;
					payload[GitHubEventPayload.Reason] = notification.Reason ?? string.Empty;
					payload[GitHubEventPayload.Url] = notification.Url ?? string.Empty;
					payload[GitHubEventPayload.Time] = Stamp(updated);
				});
		}
	}

	private static void Releases(
		DemandState state,
		string repository,
		GitHubList<GitHubRelease> releases,
		bool prime,
		Context context)
	{
		foreach (var release in releases.Where(release => !release.Draft).OrderBy(release => release.PublishedAt))
		{
			if (release.PublishedAt > state.Baseline
				&& state.Seen.Add(release.Id.ToString("D", CultureInfo.InvariantCulture))
				&& !prime)
			{
				context.Emit(GitHubEventIds.NewRelease,
					repository,
					payload =>
					{
						payload[GitHubEventPayload.Tag] = release.TagName;
						payload[GitHubEventPayload.Name] = release.Name ?? release.TagName;
						payload[GitHubEventPayload.ReleaseType]
							= release.Prerelease ? GitHubEventValues.Prerelease : GitHubEventValues.Release;
						payload[GitHubEventPayload.Author] = release.Author ?? string.Empty;
						payload[GitHubEventPayload.Url] = release.Url ?? string.Empty;
						payload[GitHubEventPayload.Time] = Stamp(release.PublishedAt);
					});
			}
		}
	}

	private static void Deployments(
		DemandState state,
		string repository,
		GitHubList<GitHubDeployment> deployments,
		bool prime,
		Context context)
	{
		var latest = deployments.Where(deployment => deployment.LatestStatus is not null)
			.GroupBy(deployment => deployment.Environment, StringComparer.Ordinal)
			.Select(group => group.OrderByDescending(deployment => deployment.CreatedAt)
				.ThenByDescending(deployment => deployment.Id)
				.First());
		foreach (var deployment in latest)
		{
			var status = deployment.LatestStatus!;
			var known = state.Environments.TryGetValue(deployment.Environment, out var previous);
			if (known && previous.StatusId == status.Id)
			{
				continue;
			}

			state.Environments[deployment.Environment] = (status.Id, status.State);
			if (prime
				|| status.CreatedAt <= state.Baseline
				|| !state.Seen.Add(status.Id.ToString("D", CultureInfo.InvariantCulture)))
			{
				continue;
			}

			context.Emit(GitHubEventIds.DeploymentStatusChanged,
				repository,
				payload =>
				{
					payload[GitHubEventPayload.Environment] = deployment.Environment;
					payload[GitHubEventPayload.State] = status.State;
					payload[GitHubEventPayload.PreviousState] = known ? previous.State : string.Empty;
					payload[GitHubEventPayload.Description] = status.Description ?? string.Empty;
					payload[GitHubEventPayload.Ref] = deployment.Ref ?? string.Empty;
					payload[GitHubEventPayload.Sha] = deployment.Sha ?? string.Empty;
					payload[GitHubEventPayload.Actor] = deployment.Creator ?? string.Empty;
					payload[GitHubEventPayload.Url] = status.Url ?? string.Empty;
					payload[GitHubEventPayload.Time] = Stamp(status.CreatedAt);
				});
		}
	}

	private static void Alerts(
		DemandState state,
		GitHubDemand demand,
		GitHubList<GitHubSecurityAlert> alerts,
		bool prime,
		Context context)
	{
		var tool = GitHubTriggerDemands.AlertTool(demand.Kind) ?? string.Empty;
		foreach (var alert in alerts.OrderBy(alert => alert.CreatedAt))
		{
			if (alert.CreatedAt > state.Baseline
				&& state.Seen.Add(alert.Number.ToString("D", CultureInfo.InvariantCulture))
				&& !prime)
			{
				context.Emit(GitHubEventIds.NewSecurityAlert,
					demand.Params.Repository ?? string.Empty,
					payload =>
					{
						payload[GitHubEventPayload.Tool] = tool;
						payload[GitHubEventPayload.Number] = alert.Number;
						payload[GitHubEventPayload.Severity] = alert.Severity ?? string.Empty;
						payload[GitHubEventPayload.Summary] = alert.Summary ?? string.Empty;
						payload[GitHubEventPayload.Package] = alert.Package ?? string.Empty;
						payload[GitHubEventPayload.Url] = alert.Url ?? string.Empty;
						payload[GitHubEventPayload.Time] = Stamp(alert.CreatedAt);
					});
			}
		}
	}

	private static void Status(DemandState state, GitHubStatusSummary summary, bool prime, Context context)
	{
		var seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (var component in summary.Components)
		{
			var key = "component|" + component.Id;
			seen.Add(key);
			if (Transition(state, key, component.Status, prime, true) is { } previous)
			{
				context.EmitGlobal(GitHubEventIds.StatusChanged,
					StatusPayload(summary,
						GitHubEventValues.Component,
						component.Name,
						component.Status,
						previous,
						null,
						null));
			}
		}

		foreach (var incident in summary.Incidents)
		{
			var key = "incident|" + incident.Id;
			seen.Add(key);
			state.Incidents[key] = incident;
			if (Transition(state, key, incident.Status, prime, false) is { } previous)
			{
				context.EmitGlobal(GitHubEventIds.StatusChanged,
					StatusPayload(summary,
						GitHubEventValues.Incident,
						incident.Name,
						incident.Status,
						previous,
						incident.Impact,
						incident.Url));
			}
		}

		// The summary lists unresolved incidents only, so an incident that leaves it was resolved.
		foreach (var key in state.Statuses.Keys.Where(key => !seen.Contains(key)).ToList())
		{
			var previous = state.Statuses[key];
			state.Statuses.Remove(key);
			if (state.Incidents.Remove(key, out var incident) && !prime && previous != GitHubEventValues.Resolved)
			{
				context.EmitGlobal(GitHubEventIds.StatusChanged,
					StatusPayload(summary,
						GitHubEventValues.Incident,
						incident.Name,
						GitHubEventValues.Resolved,
						previous,
						incident.Impact,
						incident.Url));
			}
		}
	}

	private static string? Transition(DemandState state, string key, string status, bool prime, bool requireKnown)
	{
		var known = state.Statuses.TryGetValue(key, out var previous);
		state.Statuses[key] = status;
		if (prime
			|| requireKnown && !known
			|| known && string.Equals(previous, status, StringComparison.Ordinal))
		{
			return null;
		}

		return previous ?? string.Empty;
	}

	private static Dictionary<string, object?> StatusPayload(
		GitHubStatusSummary summary,
		string kind,
		string name,
		string status,
		string previous,
		string? impact,
		string? url)
	{
		return new Dictionary<string, object?>(StringComparer.Ordinal)
		{
			[GitHubEventPayload.Kind] = kind,
			[GitHubEventPayload.Name] = name,
			[GitHubEventPayload.Status] = status,
			[GitHubEventPayload.PreviousStatus] = previous,
			[GitHubEventPayload.Impact] = impact ?? string.Empty,
			[GitHubEventPayload.Indicator] = summary.Indicator,
			[GitHubEventPayload.Description] = summary.Description ?? string.Empty,
			[GitHubEventPayload.Url] = url ?? string.Empty
		};
	}

	private static string AssignedKey(string repository, long number, string assignee, DateTimeOffset? time)
	{
		return string.Join('|',
			"assigned",
			repository.ToUpperInvariant(),
			number.ToString("D", CultureInfo.InvariantCulture),
			assignee.ToUpperInvariant(),
			Stamp(time));
	}

	private static string Stamp(DateTimeOffset? time)
	{
		return time?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture) ?? string.Empty;
	}

	private sealed class DemandState(DateTimeOffset baseline)
	{
		public DateTimeOffset Baseline { get; } = baseline;

		public GitHubSeenSet Seen { get; } = new();

		public HashSet<string> Present { get; set; } = new(StringComparer.Ordinal);

		public Dictionary<string, DateTimeOffset> Updated { get; } = new(StringComparer.Ordinal);

		public Dictionary<string, (long StatusId, string State)> Environments { get; } =
			new(StringComparer.Ordinal);

		public Dictionary<string, string> Statuses { get; } = new(StringComparer.Ordinal);

		public Dictionary<string, GitHubStatusIncident> Incidents { get; } = new(StringComparer.Ordinal);
	}

	private sealed record TimelineCheck(
		GitHubDemand Source,
		GitHubIssueItem Item,
		DateTimeOffset Baseline,
		DateTimeOffset Expires);

	private sealed class Context(string entryId, string? login, List<GitHubTriggerEvent> events)
	{
		public string EntryId { get; } = entryId;

		public string? Login { get; } = login;

		public void Emit(string eventId, string repository, Action<Dictionary<string, object?>> fill)
		{
			var payload = new Dictionary<string, object?>(StringComparer.Ordinal)
			{
				[GitHubEventPayload.Account] = EntryId,
				[GitHubEventPayload.AccountLogin] = Login ?? string.Empty,
				[GitHubEventPayload.Repository] = repository
			};
			fill(payload);
			events.Add(new GitHubTriggerEvent(eventId, payload));
		}

		public void EmitGlobal(string eventId, Dictionary<string, object?> payload)
		{
			events.Add(new GitHubTriggerEvent(eventId, payload));
		}
	}
}
