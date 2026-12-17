namespace MacroDeckHost.Application.AiAgents;

public interface IAiAgentRequestLedger
{
	event Action? Changed;

	long NextSequence();

	AiAgentRequestState StateOf(string requestRef);

	bool IsSettled(string requestRef);

	bool TryClaim(string requestRef);

	void Release(string requestRef);

	void Settle(string requestRef);

	void MarkUnconfirmed(string requestRef, bool callEnded);

	void ApplyRead(string integrationId, long startedAt, IReadOnlySet<string> listed, bool isComplete);
}

// Kept apart from the providers and their data: a provider that is registered again after a reconnect must
// not make an answered or unconfirmed request answerable.
public sealed class AiAgentRequestLedger : IAiAgentRequestLedger
{
	private const int MaxSettled = 2000;

	private readonly Dictionary<string, Claim> _claims = new(StringComparer.Ordinal);
	private readonly Lock _gate = new();
	private readonly HashSet<string> _settled = new(StringComparer.Ordinal);
	private readonly Queue<string> _settledOrder = new();
	private long _sequence;

	public event Action? Changed;

	public long NextSequence()
	{
		return Interlocked.Increment(ref _sequence);
	}

	public AiAgentRequestState StateOf(string requestRef)
	{
		lock (_gate)
		{
			return _claims.TryGetValue(requestRef, out var claim) ? claim.State : AiAgentRequestState.Open;
		}
	}

	public bool IsSettled(string requestRef)
	{
		lock (_gate)
		{
			return _settled.Contains(requestRef);
		}
	}

	public bool TryClaim(string requestRef)
	{
		lock (_gate)
		{
			if (_settled.Contains(requestRef)
				|| !_claims.TryAdd(requestRef, new Claim(AiAgentRequestState.Sending, null)))
			{
				return false;
			}
		}

		Changed?.Invoke();
		return true;
	}

	public void Release(string requestRef)
	{
		lock (_gate)
		{
			_claims.Remove(requestRef);
		}

		Changed?.Invoke();
	}

	public void Settle(string requestRef)
	{
		lock (_gate)
		{
			_claims.Remove(requestRef);
			AddSettled(requestRef);
		}

		Changed?.Invoke();
	}

	public void MarkUnconfirmed(string requestRef, bool callEnded)
	{
		lock (_gate)
		{
			_claims[requestRef] = new Claim(AiAgentRequestState.Unconfirmed, callEnded ? NextSequence() : null);
		}

		Changed?.Invoke();
	}

	public void ApplyRead(string integrationId, long startedAt, IReadOnlySet<string> listed, bool isComplete)
	{
		var prefix = integrationId + "::";

		lock (_gate)
		{
			foreach (var (requestRef, claim) in _claims.ToList())
			{
				if (!requestRef.StartsWith(prefix, StringComparison.Ordinal)
					|| claim.EndedAt is not { } endedAt
					|| startedAt <= endedAt)
				{
					continue;
				}

				_claims.Remove(requestRef);
				if (isComplete && !listed.Contains(requestRef))
				{
					AddSettled(requestRef);
				}
			}
		}
	}

	private void AddSettled(string requestRef)
	{
		if (!_settled.Add(requestRef))
		{
			return;
		}

		_settledOrder.Enqueue(requestRef);
		if (_settledOrder.Count > MaxSettled)
		{
			_settled.Remove(_settledOrder.Dequeue());
		}
	}

	private sealed record Claim(AiAgentRequestState State, long? EndedAt);
}
