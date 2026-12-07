using MacroDeckHost.Application.Ui.Sessions;

namespace MacroDeckHost.Application.Applications;

// A plugin may open a page or set the clipboard on a Companion device only in answer to the user (ADR 0116):
// every interaction that grants a page on this computer also grants one such command per device.
public sealed class CompanionCommandGrants(TimeProvider timeProvider)
{
	public const int MaxPendingPerProvider = 8;

	private readonly Dictionary<string, List<Window>> _pending = new(StringComparer.Ordinal);

	public void Grant(string? providerId)
	{
		if (string.IsNullOrEmpty(providerId))
		{
			return;
		}

		var now = timeProvider.GetUtcNow();
		lock (_pending)
		{
			RemoveExpired(now);
			if (!_pending.TryGetValue(providerId, out var grants))
			{
				grants = [];
				_pending[providerId] = grants;
			}

			if (grants.Count >= MaxPendingPerProvider)
			{
				grants.RemoveAt(0);
			}

			grants.Add(new Window(now + UiEventOrigins.OpenUrlWindow));
		}
	}

	public bool TryTake(string providerId, Guid deviceId)
	{
		ArgumentException.ThrowIfNullOrEmpty(providerId);

		var now = timeProvider.GetUtcNow();
		lock (_pending)
		{
			RemoveExpired(now);
			return _pending.TryGetValue(providerId, out var grants)
				&& grants.Any(grant => grant.UsedBy.Add(deviceId));
		}
	}

	private void RemoveExpired(DateTimeOffset now)
	{
		foreach (var (providerId, grants) in _pending)
		{
			grants.RemoveAll(grant => grant.Expiry <= now);
			if (grants.Count == 0)
			{
				_pending.Remove(providerId);
			}
		}
	}

	private sealed record Window(DateTimeOffset Expiry)
	{
		public HashSet<Guid> UsedBy { get; } = [];
	}
}
