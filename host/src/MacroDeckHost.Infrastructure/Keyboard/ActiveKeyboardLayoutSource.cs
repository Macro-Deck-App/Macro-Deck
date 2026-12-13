using MacroDeck.Sdk.Input;
using MacroDeckHost.Application.Keyboard;
using MacroDeckHost.Platform.Keyboard;

namespace MacroDeckHost.Infrastructure.Keyboard;

public sealed class ActiveKeyboardLayoutSource : IActiveKeyboardLayoutSource, IDisposable
{
	private static readonly IReadOnlyList<int> _evdevCodes = Enum.GetValues<KeyCode>()
		.Select(key => NativeKeys.TryGetWindowsScanCode(key, out var scan) ? scan : -1)
		.Where(code => code >= 0)
		.Distinct()
		.ToList();

	private readonly IKeyboardLayoutWatcher _watcher;
	private readonly Lock _gate = new();
	private volatile IReadOnlyDictionary<int, uint>? _current;

	public ActiveKeyboardLayoutSource(IKeyboardLayoutWatcher watcher)
	{
		_watcher = watcher;
		if (!watcher.IsSupported)
		{
			return;
		}

		watcher.Changed += Refresh;
		Refresh();
		watcher.Start();
	}

	public bool IsSupported => _watcher.IsSupported;

	public IReadOnlyDictionary<int, uint>? Current => _current;

	public event Action? Changed;

	public void Dispose()
	{
		_watcher.Changed -= Refresh;
		_watcher.Dispose();
	}

	private void Refresh()
	{
		lock (_gate)
		{
			var read = _watcher.Read(_evdevCodes);
			if (SameTable(read, _current))
			{
				return;
			}

			_current = read;
		}

		Changed?.Invoke();
	}

	private static bool SameTable(IReadOnlyDictionary<int, uint>? left, IReadOnlyDictionary<int, uint>? right)
	{
		if (left is null || right is null)
		{
			return left is null && right is null;
		}

		return left.Count == right.Count
			&& left.All(entry => right.TryGetValue(entry.Key, out var keysym) && keysym == entry.Value);
	}
}
