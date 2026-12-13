using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace MacroDeck.Sdk.Input;

/// <summary>
/// Names keys the way the freedesktop shortcuts specification does, for the <c>preferred_trigger</c> of the
/// <c>org.freedesktop.portal.GlobalShortcuts</c> portal on Linux: xkbcommon keysym names (<c>semicolon</c>,
/// <c>KP_Add</c>, <c>XF86AudioPlay</c>) and the modifier tokens <c>CTRL</c>, <c>ALT</c>, <c>SHIFT</c> and
/// <c>LOGO</c>, joined by <c>+</c>. The methods never throw and are safe to call from any thread.
/// </summary>
/// <remarks>
/// The desktop resolves a keysym name against the active layout. A <see cref="KeyCode" /> is named by the keysym its
/// key carries without modifiers on a US keyboard, so a digit or punctuation key, which names a position, binds a
/// different key on other layouts. A plugin that reads the layout passes the keysym the layout gives that key to
/// <see cref="TryGetName" /> or <see cref="TryGetKeysymTrigger" /> instead.
/// </remarks>
public static class XkbNames
{
	private const uint UnicodeFirst = 0x01000100;
	private const uint UnicodeLast = 0x0110FFFF;

	private static readonly Dictionary<KeyCode, uint> _usKeysyms = new()
	{
		[KeyCode.A] = 0x61, [KeyCode.B] = 0x62, [KeyCode.C] = 0x63, [KeyCode.D] = 0x64, [KeyCode.E] = 0x65,
		[KeyCode.F] = 0x66, [KeyCode.G] = 0x67, [KeyCode.H] = 0x68, [KeyCode.I] = 0x69, [KeyCode.J] = 0x6A,
		[KeyCode.K] = 0x6B, [KeyCode.L] = 0x6C, [KeyCode.M] = 0x6D, [KeyCode.N] = 0x6E, [KeyCode.O] = 0x6F,
		[KeyCode.P] = 0x70, [KeyCode.Q] = 0x71, [KeyCode.R] = 0x72, [KeyCode.S] = 0x73, [KeyCode.T] = 0x74,
		[KeyCode.U] = 0x75, [KeyCode.V] = 0x76, [KeyCode.W] = 0x77, [KeyCode.X] = 0x78, [KeyCode.Y] = 0x79,
		[KeyCode.Z] = 0x7A, [KeyCode.D0] = 0x30, [KeyCode.D1] = 0x31, [KeyCode.D2] = 0x32, [KeyCode.D3] = 0x33,
		[KeyCode.D4] = 0x34, [KeyCode.D5] = 0x35, [KeyCode.D6] = 0x36, [KeyCode.D7] = 0x37, [KeyCode.D8] = 0x38,
		[KeyCode.D9] = 0x39, [KeyCode.F1] = 0xFFBE, [KeyCode.F2] = 0xFFBF, [KeyCode.F3] = 0xFFC0, [KeyCode.F4] = 0xFFC1,
		[KeyCode.F5] = 0xFFC2, [KeyCode.F6] = 0xFFC3, [KeyCode.F7] = 0xFFC4, [KeyCode.F8] = 0xFFC5,
		[KeyCode.F9] = 0xFFC6, [KeyCode.F10] = 0xFFC7, [KeyCode.F11] = 0xFFC8, [KeyCode.F12] = 0xFFC9,
		[KeyCode.F13] = 0x1008FF81, [KeyCode.F14] = 0x1008FF45, [KeyCode.F15] = 0x1008FF46, [KeyCode.F16] = 0x1008FF47,
		[KeyCode.F17] = 0x1008FF48, [KeyCode.F18] = 0x1008FF49, [KeyCode.F19] = 0xFFD0, [KeyCode.F20] = 0x1008FFB2,
		[KeyCode.F21] = 0x1008FFA9, [KeyCode.F22] = 0x1008FFB0, [KeyCode.F23] = 0x1008FFB1, [KeyCode.F24] = 0xFFD5,
		[KeyCode.Enter] = 0xFF0D, [KeyCode.Escape] = 0xFF1B, [KeyCode.Backspace] = 0xFF08, [KeyCode.Tab] = 0xFF09,
		[KeyCode.Space] = 0x20, [KeyCode.CapsLock] = 0xFFE5, [KeyCode.Insert] = 0xFF63, [KeyCode.Delete] = 0xFFFF,
		[KeyCode.Home] = 0xFF50, [KeyCode.End] = 0xFF57, [KeyCode.PageUp] = 0xFF55, [KeyCode.PageDown] = 0xFF56,
		[KeyCode.PrintScreen] = 0xFF61, [KeyCode.ScrollLock] = 0xFF14, [KeyCode.Pause] = 0xFF13,
		[KeyCode.ArrowUp] = 0xFF52, [KeyCode.ArrowDown] = 0xFF54, [KeyCode.ArrowLeft] = 0xFF51,
		[KeyCode.ArrowRight] = 0xFF53, [KeyCode.LeftShift] = 0xFFE1, [KeyCode.RightShift] = 0xFFE2,
		[KeyCode.LeftControl] = 0xFFE3, [KeyCode.RightControl] = 0xFFE4, [KeyCode.LeftAlt] = 0xFFE9,
		[KeyCode.RightAlt] = 0xFFEA, [KeyCode.LeftMeta] = 0xFFEB, [KeyCode.RightMeta] = 0xFFEC,
		[KeyCode.NumLock] = 0xFF7F, [KeyCode.Numpad0] = 0xFF9E, [KeyCode.Numpad1] = 0xFF9C, [KeyCode.Numpad2] = 0xFF99,
		[KeyCode.Numpad3] = 0xFF9B, [KeyCode.Numpad4] = 0xFF96, [KeyCode.Numpad5] = 0xFF9D, [KeyCode.Numpad6] = 0xFF98,
		[KeyCode.Numpad7] = 0xFF95, [KeyCode.Numpad8] = 0xFF97, [KeyCode.Numpad9] = 0xFF9A,
		[KeyCode.NumpadAdd] = 0xFFAB, [KeyCode.NumpadSubtract] = 0xFFAD, [KeyCode.NumpadMultiply] = 0xFFAA,
		[KeyCode.NumpadDivide] = 0xFFAF, [KeyCode.NumpadDecimal] = 0xFF9F, [KeyCode.NumpadEnter] = 0xFF8D,
		[KeyCode.Semicolon] = 0x3B, [KeyCode.Equal] = 0x3D, [KeyCode.Comma] = 0x2C, [KeyCode.Minus] = 0x2D,
		[KeyCode.Period] = 0x2E, [KeyCode.Slash] = 0x2F, [KeyCode.Backquote] = 0x60, [KeyCode.BracketLeft] = 0x5B,
		[KeyCode.Backslash] = 0x5C, [KeyCode.BracketRight] = 0x5D, [KeyCode.Quote] = 0x27,
		[KeyCode.MediaPlayPause] = 0x1008FF14, [KeyCode.MediaStop] = 0x1008FF15, [KeyCode.MediaTrackNext] = 0x1008FF17,
		[KeyCode.MediaTrackPrevious] = 0x1008FF16, [KeyCode.AudioVolumeUp] = 0x1008FF13,
		[KeyCode.AudioVolumeDown] = 0x1008FF11, [KeyCode.AudioVolumeMute] = 0x1008FF12, [KeyCode.IntlBackslash] = 0x3C
	};

	/// <summary>
	/// The keysym name of <paramref name="key" /> on a US keyboard without modifiers, as the evdev keymap of
	/// xkeyboard-config defines it: <c>z</c>, <c>1</c>, <c>semicolon</c>, <c>Return</c>, <c>Prior</c> for
	/// <see cref="KeyCode.PageUp" />, <c>KP_Home</c> for <see cref="KeyCode.Numpad7" /> (the key without NumLock),
	/// <c>XF86Tools</c> for <see cref="KeyCode.F13" />. Returns <c>false</c> for <see cref="KeyCode.None" /> and a
	/// value that is no key.
	/// </summary>
	public static bool TryGetKeysymName(KeyCode key, [NotNullWhen(true)] out string? name)
	{
		if (_usKeysyms.TryGetValue(key, out var keysym))
		{
			return TryGetName(keysym, out name);
		}

		name = null;
		return false;
	}

	/// <summary>
	/// The keysym name of a keysym value, as <c>xkb_keysym_get_name</c> returns it: a name from the X.org keysym
	/// headers (<c>odiaeresis</c> for 0xF6), or <c>U</c> and the hexadecimal code point (<c>U0436</c>) for a Unicode
	/// keysym without one. Pass the keysym a key gives without modifiers on the active layout, for example from
	/// <c>xkb_keymap_key_get_syms_by_level</c> at level 0. Returns <c>false</c> for <c>NoSymbol</c>,
	/// <c>VoidSymbol</c>, vendor keysyms and any value that names no keysym.
	/// </summary>
	public static bool TryGetName(uint keysym, [NotNullWhen(true)] out string? name)
	{
		if (XkbKeysymTable.Names.TryGetValue(keysym, out name))
		{
			return true;
		}

		if (keysym is >= UnicodeFirst and <= UnicodeLast)
		{
			name = "U" + (keysym & 0xFFFFFF).ToString("X4", CultureInfo.InvariantCulture);
			return true;
		}

		name = null;
		return false;
	}

	/// <summary>
	/// The shortcut <paramref name="modifiers" /> plus <paramref name="key" /> in the shortcuts specification's
	/// format, for example <c>CTRL+SHIFT+F3</c> or <c>LOGO+z</c>, with the key named as
	/// <see cref="TryGetKeysymName(KeyCode, out string)" /> names it. Returns <c>false</c> when the key has no name.
	/// </summary>
	/// <remarks>
	/// The tokens follow in the order <c>CTRL</c>, <c>ALT</c>, <c>SHIFT</c>, <c>LOGO</c>, and a right-hand modifier
	/// uses the same token as the left one. On layouts where Right Alt is AltGr (<c>ISO_Level3_Shift</c>), it is no
	/// Alt key, so a shortcut recorded with <see cref="KeyModifier.RightAlt" /> binds Left Alt there. Bits that are
	/// no <see cref="KeyModifier" /> are ignored, and a modifier key itself is named like any other key
	/// (<c>CTRL+Control_L</c>).
	/// </remarks>
	public static bool TryGetTrigger(
		KeyModifier modifiers,
		KeyCode key,
		[NotNullWhen(true)] out string? trigger)
	{
		if (_usKeysyms.TryGetValue(key, out var keysym))
		{
			return TryGetKeysymTrigger(modifiers, keysym, out trigger);
		}

		trigger = null;
		return false;
	}

	/// <summary>
	/// The shortcut <paramref name="modifiers" /> plus the key that gives <paramref name="keysym" /> without
	/// modifiers on the active layout, for example <c>CTRL+odiaeresis</c>, with the keysym named as
	/// <see cref="TryGetName" /> names it. Modifiers follow the rules of
	/// <see cref="TryGetTrigger(KeyModifier, KeyCode, out string)" />. Returns <c>false</c> when the keysym has no
	/// name.
	/// </summary>
	public static bool TryGetKeysymTrigger(
		KeyModifier modifiers,
		uint keysym,
		[NotNullWhen(true)] out string? trigger)
	{
		if (!TryGetName(keysym, out var name))
		{
			trigger = null;
			return false;
		}

		var builder = new StringBuilder();
		Append(builder, modifiers, KeyModifier.Control | KeyModifier.RightControl, "CTRL");
		Append(builder, modifiers, KeyModifier.Alt | KeyModifier.RightAlt, "ALT");
		Append(builder, modifiers, KeyModifier.Shift | KeyModifier.RightShift, "SHIFT");
		Append(builder, modifiers, KeyModifier.Meta | KeyModifier.RightMeta, "LOGO");
		trigger = builder.Append(name).ToString();
		return true;
	}

	private static void Append(StringBuilder builder, KeyModifier modifiers, KeyModifier flags, string token)
	{
		if ((modifiers & flags) != 0)
		{
			builder.Append(token).Append('+');
		}
	}
}
