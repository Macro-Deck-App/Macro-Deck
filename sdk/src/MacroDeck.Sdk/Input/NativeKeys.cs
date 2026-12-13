namespace MacroDeck.Sdk.Input;

/// <summary>
/// Translates the key codes a native keyboard hook delivers into <see cref="KeyCode" /> values, so a plugin can
/// publish the exact names the combo editor stores (see <see cref="KeyNames.ToName" />). A key that has no
/// <see cref="KeyCode" />, or a number that is no key code at all, returns <see cref="KeyCode.None" />; the
/// methods never throw and are safe to call from any thread.
/// </summary>
/// <remarks>
/// Letters <c>A</c> to <c>Z</c> name the key labeled with that letter on the active layout. Digits and punctuation
/// name a physical position, spelled like the browser's <c>KeyboardEvent.code</c>.
/// </remarks>
public static class NativeKeys
{
	/// <summary>
	/// Translates a Windows virtual-key code. <paramref name="isExtended" /> is the extended-key flag of the event
	/// (<c>LLKHF_EXTENDED</c>): it tells <see cref="KeyCode.NumpadEnter" /> from <see cref="KeyCode.Enter" />, and a
	/// navigation key from the numpad key that reports the same virtual key while NumLock is off. A caller that
	/// does not have the flag (RegisterHotKey, GetAsyncKeyState) passes what it knows.
	/// </summary>
	/// <remarks>
	/// Punctuation virtual keys (<c>VK_OEM_*</c>) follow the active layout, so they are mapped to their position
	/// through the foreground window's layout. Prefer the overload that takes the scan code.
	/// </remarks>
	public static KeyCode FromWindows(int virtualKey, bool isExtended)
	{
		return NativeKeyTables.FromWindows(virtualKey, 0, isExtended, WindowsKeyboardLayout.ScanCodeOf);
	}

	/// <summary>
	/// Translates a Windows virtual-key code with the scan code of the event (<c>KBDLLHOOKSTRUCT.scanCode</c>, the
	/// 8-bit code without the extended prefix, which is <paramref name="isExtended" />). The scan code names the
	/// position of a punctuation key exactly, so no layout lookup is needed; a scan code of 0 or one that is
	/// unknown falls back to <see cref="FromWindows(int, bool)" />.
	/// </summary>
	public static KeyCode FromWindows(int virtualKey, int scanCode, bool isExtended)
	{
		return NativeKeyTables.FromWindows(virtualKey, scanCode, isExtended, WindowsKeyboardLayout.ScanCodeOf);
	}

	/// <summary>
	/// Translates a macOS key code (<c>kVK_*</c>, <c>kCGKeyboardEventKeycode</c>). The code is a US key position, so
	/// a letter is resolved through the active input source: on a German layout code 6 is <see cref="KeyCode.Y" />.
	/// A letter position whose key types no Latin letter (Cyrillic, Dvorak punctuation) keeps its US letter. Code 10
	/// is <see cref="KeyCode.IntlBackslash" /> and 50 is <see cref="KeyCode.Backquote" />, as WebKit reports them.
	/// </summary>
	/// <remarks>
	/// Off macOS, or when the input source cannot be read, letters follow US positions. The input source is read
	/// with the Text Input Sources API, which Apple documents for the main thread.
	/// </remarks>
	public static KeyCode FromMacOs(int keyCode)
	{
		return NativeKeyTables.FromMacOs(keyCode, MacOsInputSource.Translate);
	}

	/// <summary>
	/// Translates a Linux evdev code (<c>KEY_*</c> from <c>input-event-codes.h</c>). An evdev code names a
	/// position, so letters follow US positions on every layout: on a German layout the Z-labeled key is
	/// <see cref="KeyCode.Y" /> here. Use <see cref="FromLinux(int, uint)" /> to name letters by the active layout.
	/// </summary>
	public static KeyCode FromLinux(int evdevCode)
	{
		return NativeKeyTables.FromLinux(evdevCode, 0);
	}

	/// <summary>
	/// Translates a Linux evdev code with the keysym the active layout produces for that key without modifiers, so
	/// a letter names the key labeled with it: on a German layout evdev code 21 with keysym <c>z</c> is
	/// <see cref="KeyCode.Z" />. A keysym that is no Latin letter (Cyrillic, Dvorak punctuation, <c>NoSymbol</c>)
	/// keeps the US position, as <see cref="FromMacOs" /> does. Keys outside the letter, digit and punctuation block
	/// ignore the keysym.
	/// </summary>
	/// <remarks>
	/// Take the keysym from level 0 of the active layout, never from a state that tracks Shift or AltGr: with
	/// libxkbcommon, <c>xkb_state_key_get_layout</c> and <c>xkb_keymap_key_get_syms_by_level</c> at level 0. The XKB
	/// keycode is the evdev code plus 8. <see cref="IIntegrationContext.KeyboardLayout" /> answers it from the layout
	/// Macro Deck reads, when it has one.
	/// </remarks>
	public static KeyCode FromLinux(int evdevCode, uint keysym)
	{
		return NativeKeyTables.FromLinux(evdevCode, keysym);
	}

	/// <summary>
	/// Whether <paramref name="key" /> names a physical position rather than a character: the punctuation keys
	/// from <see cref="KeyCode.Semicolon" /> to <see cref="KeyCode.Quote" /> and <see cref="KeyCode.IntlBackslash" />.
	/// Such a key types a different character on each layout, so it is sent by its scan code or key code, not by
	/// a virtual key.
	/// </summary>
	public static bool IsPositional(KeyCode key)
	{
		return NativeKeyTables.IsPositional(key);
	}

	/// <summary>
	/// The PC set-1 scan code of a letter, digit or punctuation key at its US position, as Windows
	/// <c>SendInput</c> takes it with <c>KEYEVENTF_SCANCODE</c>; Linux evdev numbers the main key block the same
	/// way. Returns <c>false</c> for any other key.
	/// </summary>
	public static bool TryGetWindowsScanCode(KeyCode key, out ushort scanCode)
	{
		return NativeKeyTables.TryGetScanCode(key, out scanCode);
	}

	/// <summary>
	/// The macOS key code (<c>kVK_*</c>) of a letter, digit or punctuation key at its US position, following
	/// WebKit's naming for ISO keyboards (<see cref="KeyCode.IntlBackslash" /> is 10, <see cref="KeyCode.Backquote" />
	/// is 50). Returns <c>false</c> for any other key.
	/// </summary>
	public static bool TryGetMacOsKeyCode(KeyCode key, out ushort keyCode)
	{
		return NativeKeyTables.TryGetMacKeyCode(key, out keyCode);
	}

	/// <summary>
	/// The letter, digit or punctuation key at the US position of a PC set-1 scan code, the inverse of
	/// <see cref="TryGetWindowsScanCode" />. Returns <c>false</c> for a scan code outside that block.
	/// </summary>
	public static bool TryFromWindowsScanCode(ushort scanCode, out KeyCode key)
	{
		return NativeKeyTables.TryFromScanCode(scanCode, out key);
	}
}
