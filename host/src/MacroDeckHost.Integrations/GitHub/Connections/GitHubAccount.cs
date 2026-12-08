using MacroDeck.Sdk.Logging;
using MacroDeckHost.Integrations.GitHub.Auth;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using Serilog;

namespace MacroDeckHost.Integrations.GitHub.Connections;

internal sealed class GitHubAccount : IAsyncDisposable
{
	public static readonly TimeSpan FailureInterval = TimeSpan.FromSeconds(60);

	public static readonly TimeSpan MaximumSleep = TimeSpan.FromSeconds(30);

	private static readonly ILogger _logger = IntegrationLog.For<GitHubAccount>(GitHubIntegration.IntegrationId);

	private readonly GitHubHub _hub;
	private readonly TimeProvider _time;
	private readonly CancellationTokenSource _stop = new();
	private readonly SemaphoreSlim _pollGate = new(1, 1);
	private readonly SemaphoreSlim _wake = new(0, 1);
	private readonly Lock _sync = new();
	private readonly Dictionary<GitHubDemand, DateTimeOffset> _due = [];

	private GitHubAccountSnapshot _snapshot;
	private DateTimeOffset _viewerDue = DateTimeOffset.MinValue;
	private volatile bool _viewerRecheck;
	private Task? _loop;

	public GitHubAccount(
		GitHubAccountSnapshot snapshot,
		GitHubAccountSettings settings,
		IGitHubClient client,
		GitHubHub hub,
		TimeProvider time)
	{
		Settings = settings;
		Client = client;
		_hub = hub;
		_time = time;
		_snapshot = snapshot;
		Client.Unauthorized += OnUnauthorized;
	}

	public GitHubAccountSettings Settings { get; }

	public IGitHubClient Client { get; }

	public GitHubAccountSnapshot Snapshot
	{
		get
		{
			lock (_sync)
			{
				return _snapshot;
			}
		}
	}

	public string EntryId => Snapshot.EntryId;

	public void Start()
	{
		_loop ??= Task.Run(RunAsync);
	}

	public void RequestPoll(GitHubDemand? demand = null)
	{
		if (demand is not null)
		{
			lock (_sync)
			{
				_due[demand] = DateTimeOffset.MinValue;
			}
		}

		if (_wake.CurrentCount != 0)
		{
			return;
		}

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

	public TimeSpan Interval(GitHubDemandKind kind)
	{
		return GitHubDemandFetcher.DefaultInterval(kind) * Settings.RefreshMultiplier;
	}

	public async Task PollAsync(CancellationToken cancellationToken)
	{
		using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stop.Token);
		await _pollGate.WaitAsync(stopping.Token);
		try
		{
			var now = _time.GetUtcNow();
			if (_viewerRecheck || now >= _viewerDue)
			{
				await PollViewerAsync(stopping.Token);
				_viewerRecheck = false;
			}

			if (Snapshot.Connection == GitHubConnection.Unauthorized)
			{
				return;
			}

			var demands = _hub.DemandsFor(EntryId);
			lock (_sync)
			{
				foreach (var stale in _due.Keys.Where(demand => !demands.Contains(demand)).ToList())
				{
					_due.Remove(stale);
				}
			}

			foreach (var demand in demands)
			{
				stopping.Token.ThrowIfCancellationRequested();
				DateTimeOffset due;
				lock (_sync)
				{
					due = _due.GetValueOrDefault(demand, DateTimeOffset.MinValue);
				}

				if (_hub.Result(EntryId, demand) is null || _time.GetUtcNow() >= due)
				{
					await PollDemandAsync(demand, stopping.Token);
				}
			}
		}
		finally
		{
			_pollGate.Release();
		}
	}

	public async ValueTask DisposeAsync()
	{
		Client.Unauthorized -= OnUnauthorized;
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

	private async Task PollViewerAsync(CancellationToken cancellationToken)
	{
		var current = Snapshot;
		GitHubAccountSnapshot next;
		try
		{
			var viewer = (await Client.GetViewerAsync(cancellationToken)).Data;
			next = current with
			{
				Connection = GitHubConnection.Connected,
				Failure = null,
				Login = viewer.Login,
				Name = viewer.Name,
				Scopes = viewer.Scopes.Known ? viewer.Scopes : current.Scopes
			};
			_viewerDue = _time.GetUtcNow() + Interval(GitHubDemandKind.Viewer);
		}
		catch (GitHubException exception)
		{
			next = current with
			{
				Connection = exception.Kind switch
				{
					GitHubFailureKind.Unauthorized => GitHubConnection.Unauthorized,
					GitHubFailureKind.RateLimited when current.IsConnected => GitHubConnection.RateLimited,
					GitHubFailureKind.RateLimited => current.Connection,
					_ => GitHubConnection.Unreachable
				},
				Failure = exception.ToFailure()
			};
			_viewerDue = _time.GetUtcNow() + Later(exception.RetryAfter, FailureInterval);
			if (current.Connection != next.Connection)
			{
				_logger.Warning("GitHub account {Title} is {Connection}: {Message}",
					current.Title,
					next.Connection,
					exception.Message);
			}
		}

		lock (_sync)
		{
			_snapshot = next;
		}

		_hub.Update(next);
	}

	private async Task PollDemandAsync(GitHubDemand demand, CancellationToken cancellationToken)
	{
		var snapshot = Snapshot;
		var previous = _hub.Result(EntryId, demand);
		var now = _time.GetUtcNow();
		var interval = Interval(demand.Kind);
		GitHubDemandResult result;

		if (Precheck(snapshot, demand) is { } blocked)
		{
			result = new GitHubDemandResult { Failure = blocked, FetchedAt = now };
		}
		else
		{
			try
			{
				var response = await GitHubDemandFetcher.FetchAsync(Client,
					demand,
					snapshot.Login,
					now,
					cancellationToken);
				var data = response.NotModified && previous?.Data is { } kept ? kept : response.Data;
				result = new GitHubDemandResult { Data = data, FetchedAt = response.Date ?? now };
				if (response.PollInterval is { } pollInterval && pollInterval > interval)
				{
					interval = pollInterval;
				}
			}
			catch (GitHubException exception)
			{
				result = new GitHubDemandResult
				{
					Data = previous?.Data,
					Failure = exception.ToFailure(),
					FetchedAt = previous?.FetchedAt ?? now,
					Stale = previous?.Data is not null
				};
				if (!exception.ToFailure().IsPermission && exception.Kind != GitHubFailureKind.NotFound)
				{
					interval = Later(exception.RetryAfter, interval < FailureInterval ? interval : FailureInterval);
				}
			}
		}

		lock (_sync)
		{
			_due[demand] = _time.GetUtcNow() + interval;
		}

		_hub.Publish(EntryId, demand, result);
	}

	private GitHubFailure? Precheck(GitHubAccountSnapshot snapshot, GitHubDemand demand)
	{
		if (demand.Kind == GitHubDemandKind.Notifications && Settings.TokenKind == GitHubTokenKind.FineGrained)
		{
			// Fine-grained tokens cannot read notifications at all, per GitHub's REST documentation.
			return new GitHubFailure(GitHubFailureKind.FeatureUnavailable);
		}

		return GitHubScopes.RequiredFor(demand.Kind) is { } scope && !snapshot.Scopes.Covers(scope)
			? new GitHubFailure(GitHubFailureKind.MissingPermission)
			: null;
	}

	private void OnUnauthorized(object? sender, EventArgs e)
	{
		_viewerRecheck = true;
		RequestPoll();
	}

	private TimeSpan NextDelay()
	{
		var now = _time.GetUtcNow();
		var next = _viewerRecheck ? now : _viewerDue;
		lock (_sync)
		{
			foreach (var due in _due.Values)
			{
				if (due < next)
				{
					next = due;
				}
			}
		}

		var delay = next - now;
		return delay < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : delay > MaximumSleep ? MaximumSleep : delay;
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
				_logger.Error(exception, "Polling GitHub account {Title} failed", Snapshot.Title);
			}

			try
			{
				await _wake.WaitAsync(NextDelay(), token);
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested)
			{
				return;
			}
		}
	}

	private static TimeSpan Later(TimeSpan? retryAfter, TimeSpan fallback)
	{
		return retryAfter is { } value && value > fallback ? value : fallback;
	}
}
