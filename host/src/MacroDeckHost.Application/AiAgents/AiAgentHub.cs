using MacroDeck.Sdk.AiAgents;
using MacroDeck.Sdk.Identity;
using Serilog;
using Serilog.Events;

namespace MacroDeckHost.Application.AiAgents;

public interface IAiAgentHub
{
	AiAgentSnapshot Snapshot { get; }

	event Action? Changed;

	Task RefreshAsync(string integrationId, AiAgentDataSection? section = null);

	Task RefreshAllAsync();

	void Withdraw(string integrationId);
}

public sealed class AiAgentHub : IAiAgentHub, IDisposable
{
	public static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(35);

	public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

	public static readonly TimeSpan CoalesceWindow = TimeSpan.FromMilliseconds(100);

	private static readonly TimeSpan _longestTimer = TimeSpan.FromDays(1);

	private static readonly AiAgentDataSection[] _sections = Enum.GetValues<AiAgentDataSection>();

	private readonly Lock _gate = new();
	private readonly Dictionary<(string IntegrationId, AiAgentDataSection Section), Lane> _lanes = new();
	private readonly IAiAgentRequestLedger _ledger;
	private readonly ILogger _logger;
	private readonly Dictionary<string, ProviderData> _providers = new(StringComparer.Ordinal);
	private readonly IAiAgentRegistry _registry;
	private readonly IAiAgentSyncSignal _signal;
	private readonly CancellationTokenSource _stopped = new();
	private readonly TimeProvider _time;
	private readonly ITimer _timer;

	private bool _disposed;
	private DateTimeOffset _lastTick;
	private volatile AiAgentSnapshot _snapshot = AiAgentSnapshot.Empty;

	public AiAgentHub(
		IAiAgentRegistry registry,
		IAiAgentRequestLedger ledger,
		IAiAgentSyncSignal signal,
		TimeProvider time,
		ILogger logger)
	{
		_registry = registry;
		_ledger = ledger;
		_signal = signal;
		_time = time;
		_logger = logger.ForContext<AiAgentHub>();
		_lastTick = time.GetUtcNow();
		_timer = time.CreateTimer(_ => Tick(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
		_ledger.Changed += Rebuild;
		_signal.Requested += OnRequested;
	}

	public AiAgentSnapshot Snapshot => _snapshot;

	public event Action? Changed;

	public Task RefreshAllAsync()
	{
		return Task.WhenAll(_registry.GetSources().Select(source => RefreshAsync(source.IntegrationId)));
	}

	public Task RefreshAsync(string integrationId, AiAgentDataSection? section = null)
	{
		return section is { } single
			? RefreshSection(integrationId, single)
			: Task.WhenAll(_sections.Select(each => RefreshSection(integrationId, each)));
	}

	public void Withdraw(string integrationId)
	{
		lock (_gate)
		{
			if (!_providers.TryGetValue(integrationId, out var data))
			{
				data = new ProviderData();
				_providers[integrationId] = data;
			}

			data.WithdrawnAt = _ledger.NextSequence();
			data.Requests = [];
			data.HasMoreRequests = false;
			data.SetAll(AiAgentSectionState.Failed);
		}

		Rebuild();
	}

	public void Dispose()
	{
		lock (_gate)
		{
			if (_disposed)
			{
				return;
			}

			_disposed = true;
		}

		_signal.Requested -= OnRequested;
		_ledger.Changed -= Rebuild;
		_timer.Dispose();
		_stopped.Cancel();
	}

	private void OnRequested(string integrationId, AiAgentDataSection? section)
	{
		_ = RefreshAsync(integrationId, section);
	}

	private Task RefreshSection(string integrationId, AiAgentDataSection section, bool isRetry = false)
	{
		lock (_gate)
		{
			if (_disposed)
			{
				return Task.CompletedTask;
			}

			if (!_lanes.TryGetValue((integrationId, section), out var lane))
			{
				lane = new Lane();
				_lanes[(integrationId, section)] = lane;
			}

			lane.RetryAt = null;
			lane.IsRetry = isRetry;
			lane.IsDirty = true;
			return lane.Running ??= Task.Run(() => RunLaneAsync(integrationId, section, lane));
		}
	}

	private async Task RunLaneAsync(string integrationId, AiAgentDataSection section, Lane lane)
	{
		try
		{
			while (true)
			{
				await Task.Delay(CoalesceWindow, _time, _stopped.Token).ConfigureAwait(false);

				lock (_gate)
				{
					lane.IsDirty = false;
				}

				await ReadAsync(integrationId, section, lane).ConfigureAwait(false);

				lock (_gate)
				{
					if (!lane.IsDirty)
					{
						lane.Running = null;
						return;
					}
				}
			}
		}
		catch (OperationCanceledException) when (_stopped.IsCancellationRequested)
		{
		}
		catch (Exception exception)
		{
			_logger.Error(exception,
				"Refreshing the AI agent {Section} of {IntegrationId} failed",
				section,
				integrationId);

			lock (_gate)
			{
				lane.Running = null;
			}
		}
	}

	private async Task ReadAsync(string integrationId, AiAgentDataSection section, Lane lane)
	{
		var source = _registry.Find(integrationId);
		if (source is null || !source.Has(section))
		{
			lock (_gate)
			{
				if (_providers.TryGetValue(integrationId, out var data))
				{
					data.Clear(section);
				}
			}

			Rebuild();
			return;
		}

		// A provider that ignored its timeout is not called again until that call returns.
		if (lane.Abandoned is { IsCompleted: false })
		{
			return;
		}

		var startedAt = _ledger.NextSequence();
		using var timeout = new CancellationTokenSource(ReadTimeout, _time);
		using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, _stopped.Token);
		var token = linked.Token;
		var read = Task.Run(() => ReadSectionAsync(source, section, token), CancellationToken.None);

		try
		{
			var apply = await read.WaitAsync(ReadTimeout, _time, _stopped.Token).ConfigureAwait(false);
			Apply(integrationId, startedAt, apply);
		}
		catch (OperationCanceledException) when (_stopped.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception exception)
		{
			bool isKnown;

			lock (_gate)
			{
				isKnown = _providers.GetValueOrDefault(integrationId)?.StateOf(section) == AiAgentSectionState.Failed;

				if (!lane.IsRetry)
				{
					lane.RetryAt = _time.GetUtcNow() + RetryDelay;
				}
			}

			_logger.Write(isKnown ? LogEventLevel.Debug : LogEventLevel.Warning,
				exception,
				"Reading the AI agent {Section} of {IntegrationId} failed",
				section,
				integrationId);

			if (!read.IsCompleted)
			{
				lane.Abandoned = read;
				_ = read.ContinueWith(task =>
					{
						_ = task.Exception;
						_ = RefreshSection(integrationId, section);
					},
					CancellationToken.None,
					TaskContinuationOptions.None,
					TaskScheduler.Default);
			}

			Apply(integrationId, startedAt, data => data.Fail(section));
		}

		Rebuild();
	}

	private async Task<Action<ProviderData>> ReadSectionAsync(
		AiAgentSource source,
		AiAgentDataSection section,
		CancellationToken cancellationToken)
	{
		switch (section)
		{
			case AiAgentDataSection.Sessions:
				var sessions = AiAgentNormalizer.Sessions(await ((IAiAgentSessionProvider)source.Provider)
						.GetSessionsAsync(cancellationToken)
						.ConfigureAwait(false),
					source.HasSessionControl);
				return data =>
				{
					data.Sessions = sessions;
					data.Set(section, AiAgentSectionState.Ready);
				};
			case AiAgentDataSection.Requests:
				var startedAt = _ledger.NextSequence();
				var page = AiAgentNormalizer.Requests(source.Provider is IRemoteAiAgentSource remote
					? await remote.ReadRequestsAsync(cancellationToken).ConfigureAwait(false)
					: new AiAgentRequestPage(await ((IAiAgentInteractionProvider)source.Provider)
							.GetPendingRequestsAsync(cancellationToken)
							.ConfigureAwait(false),
						false));
				return data =>
				{
					_ledger.ApplyRead(source.IntegrationId,
						startedAt,
						page.Requests.Select(request => RefOf(source.IntegrationId, request.Id))
							.ToHashSet(StringComparer.Ordinal),
						!page.Truncated);
					data.Requests = page.Requests;
					data.HasMoreRequests = page.Truncated;
					data.Set(section, AiAgentSectionState.Ready);
				};
			default:
				var accounts = AiAgentNormalizer.Accounts(await ((IAiAgentUsageProvider)source.Provider)
					.GetUsageAsync(cancellationToken)
					.ConfigureAwait(false));
				return data =>
				{
					data.Accounts = accounts;
					data.Set(section, AiAgentSectionState.Ready);
				};
		}
	}

	private void Apply(string integrationId, long startedAt, Action<ProviderData> apply)
	{
		lock (_gate)
		{
			if (!_providers.TryGetValue(integrationId, out var data))
			{
				data = new ProviderData();
				_providers[integrationId] = data;
			}

			if (startedAt > data.WithdrawnAt)
			{
				apply(data);
			}
		}
	}

	private void Tick()
	{
		var now = _time.GetUtcNow();
		List<(string IntegrationId, AiAgentDataSection Section)> retries;
		List<string> resets;

		lock (_gate)
		{
			var since = _lastTick;
			_lastTick = now;
			retries = [.. _lanes.Where(entry => entry.Value.RetryAt <= now).Select(entry => entry.Key)];
			resets =
			[
				.. _providers.Where(entry => entry.Value.Accounts.SelectMany(account => account.Limits)
						.Any(limit => limit.ResetsAt > since && limit.ResetsAt <= now))
					.Select(entry => entry.Key)
			];
		}

		foreach (var (integrationId, section) in retries)
		{
			_ = RefreshSection(integrationId, section, true);
		}

		foreach (var integrationId in resets)
		{
			_ = RefreshSection(integrationId, AiAgentDataSection.Usage);
		}

		Rebuild();
	}

	private void Rebuild()
	{
		var sources = _registry.GetSources();

		lock (_gate)
		{
			if (_disposed)
			{
				return;
			}

			foreach (var (integrationId, data) in _providers)
			{
				if (sources.All(source => source.IntegrationId != integrationId))
				{
					data.Forget(_ledger.NextSequence());
				}
			}

			var now = _time.GetUtcNow();
			_snapshot = Compose(sources, now);
			Arm(now);
		}

		try
		{
			Changed?.Invoke();
		}
		catch (Exception exception)
		{
			_logger.Error(exception, "An AI agent change handler failed");
		}
	}

	private AiAgentSnapshot Compose(IReadOnlyList<AiAgentSource> sources, DateTimeOffset now)
	{
		List<AiAgentProviderEntry> providers = [];
		List<AiAgentSessionEntry> sessions = [];
		List<AiAgentRequestEntry> requests = [];
		List<AiAgentAccountEntry> accounts = [];

		foreach (var source in sources)
		{
			var data = _providers.GetValueOrDefault(source.IntegrationId) ?? new ProviderData();
			var id = source.IntegrationId;

			providers.Add(new AiAgentProviderEntry(id,
				source.Name,
				source.HasSessions,
				source.HasInteractions,
				source.HasUsage,
				StateOf(AiAgentDataSection.Sessions),
				StateOf(AiAgentDataSection.Requests),
				StateOf(AiAgentDataSection.Usage),
				data.HasMoreRequests,
				AiAgentNormalizer.Color(source.Provider.AccentColor)));

			if (source.HasSessions)
			{
				sessions.AddRange(data.Sessions.Select(session
					=> new AiAgentSessionEntry(RefOf(id, session.Id),
						id,
						source.Name,
						session,
						data.StateOf(AiAgentDataSection.Sessions) == AiAgentSectionState.Failed)));
			}

			if (source.HasInteractions)
			{
				requests.AddRange(data.Requests
					.Where(request => request.ExpiresAt is not { } expiresAt || expiresAt > now)
					.Select(request => (Ref: RefOf(id, request.Id), Request: request))
					.Where(entry => !_ledger.IsSettled(entry.Ref))
					.Select(entry => new AiAgentRequestEntry(entry.Ref,
						id,
						source.Name,
						entry.Request.SessionId is { } sessionId ? RefOf(id, sessionId) : null,
						entry.Request,
						_ledger.StateOf(entry.Ref))));
			}

			if (source.HasUsage)
			{
				accounts.AddRange(data.Accounts.Select(account =>
				{
					var accountRef = RefOf(id, account.Id);
					return new AiAgentAccountEntry(accountRef,
						id,
						source.Name,
						account,
						[
							.. account.Limits.Select(limit => new AiAgentLimitEntry(RefOf(accountRef, limit.Id),
								limit,
								limit.SessionId is { } sessionId ? RefOf(id, sessionId) : null))
						],
						data.StateOf(AiAgentDataSection.Usage) == AiAgentSectionState.Failed);
				}));
			}

			AiAgentSectionState StateOf(AiAgentDataSection section)
			{
				return source.Has(section) ? data.StateOf(section) : AiAgentSectionState.Ready;
			}
		}

		return new AiAgentSnapshot(providers, sessions, requests, accounts);
	}

	private void Arm(DateTimeOffset now)
	{
		var next = _lanes.Values.Select(lane => lane.RetryAt)
			.Concat(_providers.Values.SelectMany(data => data.Requests).Select(request => request.ExpiresAt))
			.Concat(_providers.Values.SelectMany(data => data.Accounts)
				.SelectMany(account => account.Limits)
				.Select(limit => limit.ResetsAt))
			.Where(at => at > now)
			.Min();

		if (next is not { } at)
		{
			_timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
			return;
		}

		var wait = at - now;
		_timer.Change(wait > _longestTimer ? _longestTimer : wait + TimeSpan.FromMilliseconds(1),
			Timeout.InfiniteTimeSpan);
	}

	private static string RefOf(string owner, string localId)
	{
		return owner + QualifiedId.Separator + localId;
	}

	private sealed class Lane
	{
		public Task? Running { get; set; }

		public Task? Abandoned { get; set; }

		public bool IsDirty { get; set; }

		public bool IsRetry { get; set; }

		public DateTimeOffset? RetryAt { get; set; }
	}

	private sealed class ProviderData
	{
		private readonly Dictionary<AiAgentDataSection, AiAgentSectionState> _states = new();

		public long WithdrawnAt { get; set; }

		public IReadOnlyList<AiAgentSession> Sessions { get; set; } = [];

		public IReadOnlyList<AiAgentRequest> Requests { get; set; } = [];

		public bool HasMoreRequests { get; set; }

		public IReadOnlyList<AiAgentUsageAccount> Accounts { get; set; } = [];

		public void Forget(long sequence)
		{
			WithdrawnAt = sequence;

			foreach (var section in _sections)
			{
				Clear(section);
			}
		}

		public AiAgentSectionState StateOf(AiAgentDataSection section)
		{
			return _states.GetValueOrDefault(section);
		}

		public void Set(AiAgentDataSection section, AiAgentSectionState state)
		{
			_states[section] = state;
		}

		public void SetAll(AiAgentSectionState state)
		{
			foreach (var section in _sections)
			{
				Set(section, state);
			}
		}

		public void Clear(AiAgentDataSection section)
		{
			Set(section, AiAgentSectionState.Loading);

			switch (section)
			{
				case AiAgentDataSection.Sessions:
					Sessions = [];
					break;
				case AiAgentDataSection.Requests:
					Requests = [];
					HasMoreRequests = false;
					break;
				default:
					Accounts = [];
					break;
			}
		}

		public void Fail(AiAgentDataSection section)
		{
			Set(section, AiAgentSectionState.Failed);

			if (section == AiAgentDataSection.Requests)
			{
				Requests = [];
				HasMoreRequests = false;
			}
		}
	}
}
