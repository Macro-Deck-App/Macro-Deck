namespace MacroDeckHost.Integrations.FileSystem.Native;

internal sealed class OwnChanges
{
	public static readonly TimeSpan Grace = TimeSpan.FromSeconds(2);

	private readonly TimeProvider _time;
	private readonly Lock _lock = new();
	private readonly List<Registration> _registrations = [];

	public OwnChanges(TimeProvider time)
	{
		_time = time;
	}

	public IDisposable Begin(params string?[] paths)
	{
		var forms = paths.OfType<string>()
			.Where(path => path.Length > 0)
			.SelectMany(path => new[] { path, PathIdentity.CanonicalEntry(path), PathIdentity.Canonical(path) })
			.Select(FileSystemPaths.Normalize)
			.Distinct(FileSystemPaths.Comparison == StringComparison.Ordinal
				? StringComparer.Ordinal
				: StringComparer.OrdinalIgnoreCase);
		var registration = new Registration(this, [.. forms]);
		lock (_lock)
		{
			Prune(_time.GetUtcNow());
			_registrations.Add(registration);
		}

		return registration;
	}

	public bool IsOwn(string path, string? canonical = null)
	{
		var now = _time.GetUtcNow();
		lock (_lock)
		{
			Prune(now);
			return _registrations.Any(registration => registration.Paths.Any(owned
				=> FileSystemPaths.IsSameOrInside(owned, path)
				|| canonical is not null && FileSystemPaths.IsSameOrInside(owned, canonical)));
		}
	}

	private void Prune(DateTimeOffset now)
	{
		_registrations.RemoveAll(registration => registration.EndsAt is { } end && end <= now);
	}

	private void End(Registration registration)
	{
		lock (_lock)
		{
			registration.EndsAt ??= _time.GetUtcNow() + Grace;
		}
	}

	private sealed class Registration : IDisposable
	{
		private readonly OwnChanges _owner;

		public Registration(OwnChanges owner, IReadOnlyList<string> paths)
		{
			_owner = owner;
			Paths = paths;
		}

		public IReadOnlyList<string> Paths { get; }

		public DateTimeOffset? EndsAt { get; set; }

		public void Dispose()
		{
			_owner.End(this);
		}
	}
}
