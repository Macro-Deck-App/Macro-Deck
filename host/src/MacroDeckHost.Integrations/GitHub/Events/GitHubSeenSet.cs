namespace MacroDeckHost.Integrations.GitHub.Events;

internal sealed class GitHubSeenSet
{
	private readonly int _capacity;
	private readonly HashSet<string> _items = new(StringComparer.Ordinal);
	private readonly Queue<string> _order = new();

	public GitHubSeenSet(int capacity = 4000)
	{
		_capacity = capacity;
	}

	public bool Contains(string key)
	{
		return _items.Contains(key);
	}

	public bool Add(string key)
	{
		if (!_items.Add(key))
		{
			return false;
		}

		_order.Enqueue(key);
		while (_order.Count > _capacity)
		{
			_items.Remove(_order.Dequeue());
		}

		return true;
	}
}
