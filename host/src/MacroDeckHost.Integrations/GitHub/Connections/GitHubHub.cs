using MacroDeck.Sdk.Links;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Connections;

internal sealed record GitHubDataChangedEventArgs(
	string EntryId,
	GitHubDemand Demand,
	GitHubDemandResult? Previous,
	GitHubDemandResult Current)
{
	public bool ContentChanged => !Current.SameContent(Previous);
}

internal interface IGitHubHub
{
	event EventHandler? Changed;

	IReadOnlyList<GitHubAccountSnapshot> Accounts { get; }

	GitHubAccountSnapshot? Find(string? entryId);

	GitHubDemandResult? Result(string entryId, GitHubDemand demand);

	IDisposable Subscribe(string entryId, GitHubDemand demand);

	Task<HostBrowserOpenResult> OpenAsync(Uri url, CancellationToken cancellationToken);
}

internal sealed class GitHubHub : IGitHubHub
{
	public const string GlobalEntryId = "global";

	private readonly Lock _sync = new();
	private readonly Dictionary<(string EntryId, GitHubDemand Demand), int> _demands = [];
	private readonly Dictionary<(string EntryId, GitHubDemand Demand), GitHubDemandResult> _results = [];

	private GitHubAccountSnapshot[] _accounts = [];
	private IHostBrowser _browser = UnsupportedHostBrowser.Instance;

	public event EventHandler? Changed;

	public event EventHandler<string>? DemandAdded;

	public event EventHandler<GitHubDataChangedEventArgs>? DataChanged;

	public IReadOnlyList<GitHubAccountSnapshot> Accounts
	{
		get
		{
			lock (_sync)
			{
				return _accounts;
			}
		}
	}

	public GitHubAccountSnapshot? Find(string? entryId)
	{
		return string.IsNullOrEmpty(entryId)
			? null
			: Accounts.FirstOrDefault(account => string.Equals(account.EntryId, entryId, StringComparison.Ordinal));
	}

	public GitHubAccountSnapshot? FindOrFirst(string? entryId)
	{
		var accounts = Accounts;
		return string.IsNullOrEmpty(entryId) ? accounts.Count > 0 ? accounts[0] : null : Find(entryId);
	}

	public GitHubDemandResult? Result(string entryId, GitHubDemand demand)
	{
		lock (_sync)
		{
			return _results.GetValueOrDefault((entryId, demand));
		}
	}

	public IDisposable Subscribe(string entryId, GitHubDemand demand)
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

	public IReadOnlyList<GitHubDemand> DemandsFor(string entryId)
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

	public void Replace(IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		lock (_sync)
		{
			if (_accounts.SequenceEqual(accounts))
			{
				return;
			}

			var kept = accounts.Select(account => account.EntryId)
				.Append(GlobalEntryId)
				.ToHashSet(StringComparer.Ordinal);
			foreach (var key in _results.Keys.Where(key => !kept.Contains(key.EntryId)).ToList())
			{
				_results.Remove(key);
			}

			_accounts = [.. accounts];
		}

		Changed?.Invoke(this, EventArgs.Empty);
	}

	public void Update(GitHubAccountSnapshot account)
	{
		ArgumentNullException.ThrowIfNull(account);

		lock (_sync)
		{
			var index = Array.FindIndex(_accounts,
				candidate => string.Equals(candidate.EntryId, account.EntryId, StringComparison.Ordinal));
			if (index < 0 || _accounts[index] == account)
			{
				return;
			}

			var next = (GitHubAccountSnapshot[])_accounts.Clone();
			next[index] = account;
			_accounts = next;
		}

		Changed?.Invoke(this, EventArgs.Empty);
	}

	public void Publish(string entryId, GitHubDemand demand, GitHubDemandResult result)
	{
		ArgumentNullException.ThrowIfNull(entryId);
		ArgumentNullException.ThrowIfNull(demand);
		ArgumentNullException.ThrowIfNull(result);

		GitHubDemandResult? previous;
		lock (_sync)
		{
			if (!_demands.ContainsKey((entryId, demand)))
			{
				return;
			}

			previous = _results.GetValueOrDefault((entryId, demand));
			_results[(entryId, demand)] = result;
		}

		var args = new GitHubDataChangedEventArgs(entryId, demand, previous, result);
		DataChanged?.Invoke(this, args);
		if (args.ContentChanged)
		{
			Changed?.Invoke(this, EventArgs.Empty);
		}
	}

	public void Announce()
	{
		Changed?.Invoke(this, EventArgs.Empty);
	}

	private void Release(string entryId, GitHubDemand demand)
	{
		lock (_sync)
		{
			var count = _demands.GetValueOrDefault((entryId, demand));
			if (count <= 1)
			{
				_demands.Remove((entryId, demand));
				_results.Remove((entryId, demand));
			}
			else
			{
				_demands[(entryId, demand)] = count - 1;
			}
		}
	}

	private sealed class Subscription(GitHubHub hub, string entryId, GitHubDemand demand) : IDisposable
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
