using System.Collections;
using System.Runtime.CompilerServices;

namespace MacroDeckHost.Integrations.GitHub.State;

[CollectionBuilder(typeof(GitHubList), nameof(GitHubList.Create))]
internal sealed class GitHubList<T> : IReadOnlyList<T>, IEquatable<GitHubList<T>>
{
	public static readonly GitHubList<T> Empty = new([]);

	private readonly T[] _items;

	public GitHubList(IEnumerable<T> items)
	{
		ArgumentNullException.ThrowIfNull(items);

		_items = [.. items];
	}

	public int Count => _items.Length;

	public T this[int index] => _items[index];

	public bool Equals(GitHubList<T>? other)
	{
		return other is not null && (ReferenceEquals(this, other) || _items.SequenceEqual(other._items));
	}

	public override bool Equals(object? obj)
	{
		return Equals(obj as GitHubList<T>);
	}

	public override int GetHashCode()
	{
		var hash = new HashCode();
		foreach (var item in _items)
		{
			hash.Add(item);
		}

		return hash.ToHashCode();
	}

	public IEnumerator<T> GetEnumerator()
	{
		return ((IEnumerable<T>)_items).GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}
}

internal static class GitHubList
{
	public static GitHubList<T> Create<T>(ReadOnlySpan<T> items)
	{
		return items.IsEmpty ? GitHubList<T>.Empty : new GitHubList<T>(items.ToArray());
	}

	public static GitHubList<T> From<T>(IEnumerable<T>? items)
	{
		return items is null ? GitHubList<T>.Empty : new GitHubList<T>(items);
	}
}
