using MacroDeck.Sdk.Input;

namespace MacroDeckHost.Application.Keyboard;

public interface IActiveKeyboardLayoutSource
{
	bool IsSupported { get; }

	IReadOnlyDictionary<int, uint>? Current { get; }

	event Action? Changed;
}

public sealed class HostKeyboardLayoutApi(IActiveKeyboardLayoutSource source) : IKeyboardLayoutApi
{
	public bool TryGetLinuxKeysym(int evdevCode, out uint keysym)
	{
		if (source.Current is { } keysyms)
		{
			return keysyms.TryGetValue(evdevCode, out keysym);
		}

		keysym = 0;
		return false;
	}
}
