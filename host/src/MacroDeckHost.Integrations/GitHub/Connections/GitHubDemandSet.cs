using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Connections;

internal sealed class GitHubDemandSet : IDisposable
{
	private readonly GitHubHub _hub;
	private readonly Lock _sync = new();
	private readonly Dictionary<(string EntryId, GitHubDemand Demand), IDisposable> _held = [];

	private bool _disposed;

	public GitHubDemandSet(GitHubHub hub)
	{
		_hub = hub;
	}

	public IReadOnlyCollection<(string EntryId, GitHubDemand Demand)> Held
	{
		get
		{
			lock (_sync)
			{
				return [.. _held.Keys];
			}
		}
	}

	public void Set(IEnumerable<(string EntryId, GitHubDemand Demand)> wanted)
	{
		ArgumentNullException.ThrowIfNull(wanted);

		var target = wanted.ToHashSet();
		List<IDisposable> released;
		List<(string EntryId, GitHubDemand Demand)> added;
		lock (_sync)
		{
			if (_disposed)
			{
				return;
			}

			released = [.. _held.Where(pair => !target.Contains(pair.Key)).Select(pair => pair.Value)];
			foreach (var key in _held.Keys.Where(key => !target.Contains(key)).ToList())
			{
				_held.Remove(key);
			}

			added = [.. target.Where(key => !_held.ContainsKey(key))];
		}

		foreach (var subscription in released)
		{
			subscription.Dispose();
		}

		// Subscribing raises the hub event synchronously, so it happens outside this lock.
		foreach (var key in added)
		{
			var subscription = _hub.Subscribe(key.EntryId, key.Demand);
			lock (_sync)
			{
				if (!_disposed && _held.TryAdd(key, subscription))
				{
					continue;
				}
			}

			subscription.Dispose();
		}
	}

	public void Dispose()
	{
		List<IDisposable> released;
		lock (_sync)
		{
			_disposed = true;
			released = [.. _held.Values];
			_held.Clear();
		}

		foreach (var subscription in released)
		{
			subscription.Dispose();
		}
	}
}
