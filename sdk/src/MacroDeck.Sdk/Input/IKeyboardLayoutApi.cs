namespace MacroDeck.Sdk.Input;

/// <summary>
/// The keyboard layout Macro Deck reads on the computer it runs on, so a Linux keyboard hook can name letters the
/// way the user sees them with <see cref="NativeKeys.FromLinux(int, uint)" />. Only Linux with an X server, XWayland
/// included, has a layout to report. It can change while the integration runs, so ask for every key press instead of
/// caching the answer.
/// </summary>
public interface IKeyboardLayoutApi
{
	/// <summary>
	/// The keysym level 0 of the active layout puts on the key with this Linux evdev code, for the letter, digit and
	/// punctuation keys. Returns <c>false</c> when Macro Deck knows no layout (not Linux, no X server, a Macro Deck that
	/// does not report one, or before it has) or for any other key: then pass your own keysym, or 0 for the US
	/// position.
	/// </summary>
	bool TryGetLinuxKeysym(int evdevCode, out uint keysym);
}
