using MacroDeck.Sdk.Links;
using MacroDeckHost.Integrations.Jira.State;

namespace MacroDeckHost.Integrations.Jira.Connections;

internal interface IJiraInstances
{
	event EventHandler? Changed;

	IReadOnlyList<JiraSnapshot> Instances { get; }

	JiraSnapshot? Find(string? entryId);

	IDisposable Subscribe(string entryId, JiraDemand demand);

	Task<HostBrowserOpenResult> OpenAsync(Uri url, CancellationToken cancellationToken);
}

internal sealed class JiraHub : IJiraInstances
{
	private readonly Lock _sync = new();
	private readonly Dictionary<(string EntryId, JiraDemand Demand), int> _demands = [];

	private JiraSnapshot[] _instances = [];
	private IHostBrowser _browser = UnsupportedHostBrowser.Instance;

	public event EventHandler? Changed;

	public event EventHandler<string>? DemandAdded;

	public IReadOnlyList<JiraSnapshot> Instances
	{
		get
		{
			lock (_sync)
			{
				return _instances;
			}
		}
	}

	public JiraSnapshot? Find(string? entryId)
	{
		return string.IsNullOrEmpty(entryId)
			? null
			: Instances.FirstOrDefault(instance => string.Equals(instance.EntryId, entryId, StringComparison.Ordinal));
	}

	public IDisposable Subscribe(string entryId, JiraDemand demand)
	{
		ArgumentNullException.ThrowIfNull(entryId);
		ArgumentNullException.ThrowIfNull(demand);

		bool added;
		lock (_sync)
		{
			var count = _demands.GetValueOrDefault((entryId, demand));
			_demands[(entryId, demand)] = count + 1;
			added = count == 0;
		}

		if (added)
		{
			DemandAdded?.Invoke(this, entryId);
		}

		return new Subscription(this, entryId, demand);
	}

	public IReadOnlyList<JiraDemand> DemandsFor(string entryId)
	{
		lock (_sync)
		{
			return
			[
				.. _demands.Keys
					.Where(key => string.Equals(key.EntryId, entryId, StringComparison.Ordinal))
					.Select(key => key.Demand)
			];
		}
	}

	public Task<HostBrowserOpenResult> OpenAsync(Uri url, CancellationToken cancellationToken)
	{
		IHostBrowser browser;
		lock (_sync)
		{
			browser = _browser;
		}

		return browser.OpenAsync(url, cancellationToken);
	}

	public void UseBrowser(IHostBrowser? browser)
	{
		lock (_sync)
		{
			_browser = browser ?? UnsupportedHostBrowser.Instance;
		}
	}

	public void Replace(IReadOnlyList<JiraSnapshot> snapshots)
	{
		ArgumentNullException.ThrowIfNull(snapshots);

		lock (_sync)
		{
			if (_instances.SequenceEqual(snapshots))
			{
				return;
			}

			_instances = [.. snapshots];
		}

		Changed?.Invoke(this, EventArgs.Empty);
	}

	public void Update(JiraSnapshot snapshot)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		lock (_sync)
		{
			var index = Array.FindIndex(_instances,
				candidate => string.Equals(candidate.EntryId, snapshot.EntryId, StringComparison.Ordinal));
			if (index < 0 || _instances[index] == snapshot)
			{
				return;
			}

			var next = (JiraSnapshot[])_instances.Clone();
			next[index] = snapshot;
			_instances = next;
		}

		Changed?.Invoke(this, EventArgs.Empty);
	}

	public void Announce()
	{
		Changed?.Invoke(this, EventArgs.Empty);
	}

	private void Release(string entryId, JiraDemand demand)
	{
		lock (_sync)
		{
			var count = _demands.GetValueOrDefault((entryId, demand));
			if (count <= 1)
			{
				_demands.Remove((entryId, demand));
			}
			else
			{
				_demands[(entryId, demand)] = count - 1;
			}
		}
	}

	private sealed class Subscription(JiraHub hub, string entryId, JiraDemand demand) : IDisposable
	{
		private int _disposed;

		public void Dispose()
		{
			if (Interlocked.Exchange(ref _disposed, 1) == 0)
			{
				hub.Release(entryId, demand);
			}
		}
	}
}
