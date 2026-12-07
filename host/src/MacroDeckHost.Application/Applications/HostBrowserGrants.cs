using MacroDeckHost.Application.Ui.Sessions;

namespace MacroDeckHost.Application.Applications;

// A page may open on this computer only in answer to the user (ADR 0116): every action step and every
// discrete UI event of a provider grants it one open, which expires after the same window a client link has.
public sealed class HostBrowserGrants(TimeProvider timeProvider, CompanionCommandGrants? companionCommands = null)
{
	public const int MaxPendingPerProvider = 8;

	private readonly Dictionary<string, Queue<DateTimeOffset>> _pending = new(StringComparer.Ordinal);

	public void Grant(string? providerId)
	{
		if (string.IsNullOrEmpty(providerId))
		{
			return;
		}

		companionCommands?.Grant(providerId);
		var now = timeProvider.GetUtcNow();
		var expiry = now + UiEventOrigins.OpenUrlWindow;
		lock (_pending)
		{
			RemoveExpired(now);
			if (!_pending.TryGetValue(providerId, out var grants))
			{
				grants = new Queue<DateTimeOffset>();
				_pending[providerId] = grants;
			}

			if (grants.Count >= MaxPendingPerProvider)
			{
				grants.Dequeue();
			}

			grants.Enqueue(expiry);
		}
	}

	public bool TryTake(string providerId)
	{
		ArgumentException.ThrowIfNullOrEmpty(providerId);

		var now = timeProvider.GetUtcNow();
		lock (_pending)
		{
			if (!_pending.TryGetValue(providerId, out var grants))
			{
				return false;
			}

			while (grants.TryDequeue(out var expiry))
			{
				if (expiry > now)
				{
					if (grants.Count == 0)
					{
						_pending.Remove(providerId);
					}

					return true;
				}
			}

			_pending.Remove(providerId);
			return false;
		}
	}

	private void RemoveExpired(DateTimeOffset now)
	{
		foreach (var (providerId, grants) in _pending)
		{
			if (grants.Last() <= now)
			{
				_pending.Remove(providerId);
			}
		}
	}
}
