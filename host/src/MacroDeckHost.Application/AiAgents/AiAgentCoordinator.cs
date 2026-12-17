using MacroDeck.Localization;
using MacroDeck.Plugin.Protocol.Errors;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Sdk.AiAgents;
using MacroDeckHost.Application.HostLocking;
using MacroDeckHost.Application.Plugins.Capabilities;
using Serilog;

namespace MacroDeckHost.Application.AiAgents;

public enum AiAgentCommandOutcome
{
	Accepted,

	NoLongerPending,

	Rejected,

	Unconfirmed,

	Invalid,

	InProgress,

	HostLocked,

	TurnedOff,

	Unavailable
}

public sealed record AiAgentCommandReport(AiAgentCommandOutcome Outcome, LocalizedText Message = default);

public sealed record AiAgentAnswer(
	AiAgentResponseKind Kind,
	IReadOnlyList<string>? SelectedOptionIds = null,
	string? Text = null);

public interface IAiAgentCommandPolicy
{
	Task<bool> AllowsCommandsAsync(Guid widgetId, CancellationToken cancellationToken);
}

public interface IAiAgentCoordinator
{
	Task<AiAgentCommandReport> RespondAsync(Guid widgetId, string requestRef, AiAgentAnswer answer);

	Task<AiAgentCommandReport> SendPromptAsync(Guid widgetId, string sessionRef, string prompt);

	Task<AiAgentCommandReport> ControlSessionAsync(Guid widgetId, string sessionRef, AiAgentSessionControl control);
}

public sealed class AiAgentCoordinator : IAiAgentCoordinator, IDisposable
{
	public static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(35);

	// Refused before the provider was called. Every other failure may hide an answer that took effect.
	private static readonly HashSet<string> _definiteRefusals = new(StringComparer.Ordinal)
	{
		ProtocolErrorCodes.CapabilityUnsupported,
		ProtocolErrorCodes.InvalidPayload,
		ProtocolErrorCodes.PayloadTooLarge,
		ProtocolErrorCodes.RateLimited
	};

	private readonly HashSet<string> _busySessions = new(StringComparer.Ordinal);
	private readonly Lock _gate = new();
	private readonly IAiAgentHub _hub;
	private readonly IAiAgentRequestLedger _ledger;
	private readonly ILogger _logger;
	private readonly IHostLockState _lockState;
	private readonly IAiAgentCommandPolicy _policy;
	private readonly IAiAgentRegistry _registry;
	private readonly CancellationTokenSource _stopped = new();
	private readonly TimeProvider _time;

	public AiAgentCoordinator(
		IAiAgentHub hub,
		IAiAgentRegistry registry,
		IAiAgentRequestLedger ledger,
		IHostLockState lockState,
		IAiAgentCommandPolicy policy,
		TimeProvider time,
		ILogger logger)
	{
		_hub = hub;
		_registry = registry;
		_ledger = ledger;
		_lockState = lockState;
		_policy = policy;
		_time = time;
		_logger = logger.ForContext<AiAgentCoordinator>();
	}

	public async Task<AiAgentCommandReport> RespondAsync(Guid widgetId, string requestRef, AiAgentAnswer answer)
	{
		ArgumentNullException.ThrowIfNull(answer);

		if (await RefuseAsync(widgetId).ConfigureAwait(false) is { } refused)
		{
			return refused;
		}

		var entry = _hub.Snapshot.FindRequest(requestRef);
		if (entry is null || entry.Request.ExpiresAt <= _time.GetUtcNow())
		{
			return new AiAgentCommandReport(AiAgentCommandOutcome.NoLongerPending);
		}

		if (_registry.Find(entry.IntegrationId) is not { HasInteractions: true } source)
		{
			return new AiAgentCommandReport(AiAgentCommandOutcome.Unavailable);
		}

		if (entry.State == AiAgentRequestState.Unconfirmed)
		{
			return new AiAgentCommandReport(AiAgentCommandOutcome.Unconfirmed);
		}

		if (!IsValid(entry.Request, answer))
		{
			return new AiAgentCommandReport(AiAgentCommandOutcome.Invalid);
		}

		if (!_ledger.TryClaim(requestRef))
		{
			return new AiAgentCommandReport(_ledger.IsSettled(requestRef)
				? AiAgentCommandOutcome.NoLongerPending
				: AiAgentCommandOutcome.InProgress);
		}

		var response = new AiAgentResponse
		{
			RequestId = entry.Request.Id,
			Kind = answer.Kind,
			SelectedOptionIds = answer.SelectedOptionIds ?? [],
			Text = answer.Text
		};

		return await RunAsync(entry.IntegrationId,
				token => ((IAiAgentInteractionProvider)source.Provider).RespondAsync(response, token),
				outcome => SettleRequest(entry.IntegrationId, requestRef, outcome),
				() => _ledger.MarkUnconfirmed(requestRef, false))
			.ConfigureAwait(false);
	}

	public Task<AiAgentCommandReport> SendPromptAsync(Guid widgetId, string sessionRef, string prompt)
	{
		return CommandSessionAsync(widgetId,
			sessionRef,
			entry => !entry.AcceptsPrompts
				? AiAgentCommandOutcome.Unavailable
				: string.IsNullOrWhiteSpace(prompt) || prompt.Length > ProtocolLimits.MaxAiAgentInputLength
					? AiAgentCommandOutcome.Invalid
					: null,
			(provider, sessionId, token) => provider.SendPromptAsync(sessionId, prompt, token));
	}

	public Task<AiAgentCommandReport> ControlSessionAsync(
		Guid widgetId,
		string sessionRef,
		AiAgentSessionControl control)
	{
		return CommandSessionAsync(widgetId,
			sessionRef,
			entry => entry.Controls.Contains(control) ? null : AiAgentCommandOutcome.Unavailable,
			(provider, sessionId, token) => provider.ControlSessionAsync(sessionId, control, token));
	}

	public void Dispose()
	{
		_stopped.Cancel();
	}

	private async Task<AiAgentCommandReport> CommandSessionAsync(
		Guid widgetId,
		string sessionRef,
		Func<AiAgentSessionEntry, AiAgentCommandOutcome?> refuse,
		Func<IAiAgentSessionControlProvider, string, CancellationToken, Task<AiAgentCommandResult>> send)
	{
		if (await RefuseAsync(widgetId).ConfigureAwait(false) is { } refused)
		{
			return refused;
		}

		if (_hub.Snapshot.FindSession(sessionRef) is not { } entry
			|| _registry.Find(entry.IntegrationId) is not { HasSessionControl: true } source)
		{
			return new AiAgentCommandReport(AiAgentCommandOutcome.Unavailable);
		}

		if (refuse(entry) is { } outcome)
		{
			return new AiAgentCommandReport(outcome);
		}

		lock (_gate)
		{
			if (!_busySessions.Add(sessionRef))
			{
				return new AiAgentCommandReport(AiAgentCommandOutcome.InProgress);
			}
		}

		return await RunAsync(entry.IntegrationId,
				token => send((IAiAgentSessionControlProvider)source.Provider, entry.Session.Id, token),
				ended =>
				{
					lock (_gate)
					{
						_busySessions.Remove(sessionRef);
					}

					_ = _hub.RefreshAsync(entry.IntegrationId, AiAgentDataSection.Sessions);
				},
				() =>
				{
				})
			.ConfigureAwait(false);
	}

	private async Task<AiAgentCommandReport?> RefuseAsync(Guid widgetId)
	{
		if (!await _policy.AllowsCommandsAsync(widgetId, _stopped.Token).ConfigureAwait(false))
		{
			return new AiAgentCommandReport(AiAgentCommandOutcome.TurnedOff);
		}

		return _lockState.IsLocked ? new AiAgentCommandReport(AiAgentCommandOutcome.HostLocked) : null;
	}

	// The call runs on the host's own lifetime, so closing the dialog never cancels an answer already given.
	// Giving up on it only ends the wait: its outcome is still applied when it arrives.
	private async Task<AiAgentCommandReport> RunAsync(
		string integrationId,
		Func<CancellationToken, Task<AiAgentCommandResult>> send,
		Action<AiAgentCommandOutcome> ended,
		Action gaveUp)
	{
		var sync = new Lock();
		var isEnded = false;
		var call = Task.Run(async () =>
			{
				var report = await SendAsync(integrationId, send).ConfigureAwait(false);

				lock (sync)
				{
					isEnded = true;
					ended(report.Outcome);
				}

				return report;
			},
			CancellationToken.None);

		try
		{
			return await call.WaitAsync(CommandTimeout, _time).ConfigureAwait(false);
		}
		catch (TimeoutException)
		{
			lock (sync)
			{
				if (!isEnded)
				{
					gaveUp();
				}
			}

			return new AiAgentCommandReport(AiAgentCommandOutcome.Unconfirmed);
		}
	}

	private async Task<AiAgentCommandReport> SendAsync(
		string integrationId,
		Func<CancellationToken, Task<AiAgentCommandResult>> send)
	{
		try
		{
			var result = await send(_stopped.Token).ConfigureAwait(false);
			var outcome = result?.Status switch
			{
				AiAgentCommandStatus.Accepted => AiAgentCommandOutcome.Accepted,
				AiAgentCommandStatus.NoLongerPending => AiAgentCommandOutcome.NoLongerPending,
				AiAgentCommandStatus.Rejected => AiAgentCommandOutcome.Rejected,
				_ => AiAgentCommandOutcome.Unconfirmed
			};
			return new AiAgentCommandReport(outcome, result?.Message ?? default);
		}
		catch (RemoteCapabilityException exception) when (_definiteRefusals.Contains(exception.Code))
		{
			_logger.Warning(exception, "{IntegrationId} refused an AI agent command", integrationId);
			return new AiAgentCommandReport(AiAgentCommandOutcome.Rejected);
		}
		catch (Exception exception)
		{
			_logger.Warning(exception,
				"The outcome of an AI agent command to {IntegrationId} is unknown",
				integrationId);
			return new AiAgentCommandReport(AiAgentCommandOutcome.Unconfirmed);
		}
	}

	private void SettleRequest(string integrationId, string requestRef, AiAgentCommandOutcome outcome)
	{
		switch (outcome)
		{
			case AiAgentCommandOutcome.Accepted or AiAgentCommandOutcome.NoLongerPending:
				_ledger.Settle(requestRef);
				break;
			case AiAgentCommandOutcome.Rejected:
				_ledger.Release(requestRef);
				break;
			default:
				_ledger.MarkUnconfirmed(requestRef, true);
				break;
		}

		_ = _hub.RefreshAsync(integrationId, AiAgentDataSection.Requests);
		_ = _hub.RefreshAsync(integrationId, AiAgentDataSection.Sessions);
	}

	private static bool IsValid(AiAgentRequest request, AiAgentAnswer answer)
	{
		var selected = answer.SelectedOptionIds ?? [];
		var hasOnlyKnownOptions = selected.Distinct(StringComparer.Ordinal).Count() == selected.Count
			&& selected.All(id => request.Options.Any(option => option.Id == id));

		if (!hasOnlyKnownOptions || answer.Text is not null && request.Kind != AiAgentRequestKind.Text)
		{
			return false;
		}

		return answer.Kind switch
		{
			AiAgentResponseKind.Dismiss => request.IsDismissible
				&& request.Kind != AiAgentRequestKind.Unknown
				&& selected.Count == 0
				&& answer.Text is null,
			AiAgentResponseKind.Approve or AiAgentResponseKind.Deny =>
				request.Kind is AiAgentRequestKind.Approval or AiAgentRequestKind.Confirmation
				&& request.Options.Count == 0,
			AiAgentResponseKind.Answer => request.Kind switch
			{
				AiAgentRequestKind.Approval or AiAgentRequestKind.Confirmation or AiAgentRequestKind.SingleChoice =>
					selected.Count == 1,
				AiAgentRequestKind.MultipleChoice => selected.Count >= request.MinSelections
					&& selected.Count <= (request.MaxSelections ?? request.Options.Count),
				AiAgentRequestKind.Text => selected.Count == 0
					&& !string.IsNullOrWhiteSpace(answer.Text)
					&& answer.Text.Length <= ProtocolLimits.MaxAiAgentInputLength,
				_ => false
			},
			_ => false
		};
	}
}
