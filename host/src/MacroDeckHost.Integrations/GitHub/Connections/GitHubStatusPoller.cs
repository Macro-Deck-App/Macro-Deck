using MacroDeck.Sdk.Logging;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using Serilog;

namespace MacroDeckHost.Integrations.GitHub.Connections;

internal sealed class GitHubStatusPoller : IAsyncDisposable
{
	public static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

	public static readonly TimeSpan IdleCheck = TimeSpan.FromSeconds(30);

	private static readonly ILogger _logger = IntegrationLog.For<GitHubStatusPoller>(GitHubIntegration.IntegrationId);

	private readonly IGitHubStatusClient _client;
	private readonly GitHubHub _hub;
	private readonly TimeProvider _time;
	private readonly CancellationTokenSource _stop = new();
	private readonly SemaphoreSlim _wake = new(0, 1);

	private DateTimeOffset _due = DateTimeOffset.MinValue;
	private Task? _loop;

	public GitHubStatusPoller(IGitHubStatusClient client, GitHubHub hub, TimeProvider time)
	{
		_client = client;
		_hub = hub;
		_time = time;
	}

	public void Start()
	{
		_loop ??= Task.Run(RunAsync);
	}

	public void RequestPoll()
	{
		_due = DateTimeOffset.MinValue;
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

	public async Task PollAsync(CancellationToken cancellationToken)
	{
		if (!_hub.DemandsFor(GitHubHub.GlobalEntryId).Contains(GitHubDemand.Status) || _time.GetUtcNow() < _due)
		{
			return;
		}

		var previous = _hub.Result(GitHubHub.GlobalEntryId, GitHubDemand.Status);
		GitHubDemandResult result;
		try
		{
			var response = await _client.GetSummaryAsync(cancellationToken);
			result = new GitHubDemandResult { Data = response.Data, FetchedAt = response.Date ?? _time.GetUtcNow() };
			_due = _time.GetUtcNow() + Interval;
		}
		catch (GitHubException exception)
		{
			_logger.Debug(exception, "Reading the GitHub Status summary failed");
			result = new GitHubDemandResult
			{
				Data = previous?.Data,
				Failure = exception.ToFailure(),
				FetchedAt = previous?.FetchedAt ?? _time.GetUtcNow(),
				Stale = previous?.Data is not null
			};
			_due = _time.GetUtcNow() + GitHubAccount.FailureInterval;
		}

		_hub.Publish(GitHubHub.GlobalEntryId, GitHubDemand.Status, result);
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
		_wake.Dispose();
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
				_logger.Error(exception, "Polling GitHub Status failed");
			}

			var delay = _due - _time.GetUtcNow();
			if (delay < TimeSpan.FromSeconds(1) || delay > IdleCheck)
			{
				delay = delay < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : IdleCheck;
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
