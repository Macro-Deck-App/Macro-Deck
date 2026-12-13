using MacroDeck.Sdk.Input;

namespace MacroDeck.Plugin.Testing.Fakes;

/// <summary>
/// <see cref="IKeyboardLayoutApi" /> whose Linux keysyms a test sets by evdev code in <see cref="LinuxKeysyms" />. It
/// starts empty, like a Macro Deck that knows no layout.
/// </summary>
public sealed class FakeKeyboardLayout : IKeyboardLayoutApi
{
	/// <summary>The keysym per evdev code that <see cref="TryGetLinuxKeysym" /> answers.</summary>
	public Dictionary<int, uint> LinuxKeysyms { get; } = [];

	/// <inheritdoc />
	public bool TryGetLinuxKeysym(int evdevCode, out uint keysym)
	{
		return LinuxKeysyms.TryGetValue(evdevCode, out keysym);
	}
}
