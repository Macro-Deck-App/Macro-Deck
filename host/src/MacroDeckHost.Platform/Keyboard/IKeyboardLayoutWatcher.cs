namespace MacroDeckHost.Platform.Keyboard;

public interface IKeyboardLayoutWatcher : IDisposable
{
	bool IsSupported { get; }

	event Action? Changed;

	void Start();

	IReadOnlyDictionary<int, uint>? Read(IReadOnlyList<int> evdevCodes);
}
