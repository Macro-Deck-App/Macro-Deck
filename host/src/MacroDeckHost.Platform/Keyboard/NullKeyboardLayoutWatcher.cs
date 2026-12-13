namespace MacroDeckHost.Platform.Keyboard;

public sealed class NullKeyboardLayoutWatcher : IKeyboardLayoutWatcher
{
	public bool IsSupported => false;

	public event Action? Changed
	{
		add { }
		remove { }
	}

	public void Start()
	{
	}

	public IReadOnlyDictionary<int, uint>? Read(IReadOnlyList<int> evdevCodes)
	{
		return null;
	}

	public void Dispose()
	{
	}
}
