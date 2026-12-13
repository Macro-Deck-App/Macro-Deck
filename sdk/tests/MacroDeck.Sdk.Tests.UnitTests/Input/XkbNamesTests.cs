using System.Text.RegularExpressions;
using MacroDeck.Sdk.Input;

namespace MacroDeck.Sdk.Tests.UnitTests.Input;

[TestFixture]
public class XkbNamesTests
{
	// Expected names: level 0 of each key in the evdev/pc105/us keymap,
	// read with libxkbcommon 1.13.3 and xkeyboard-config 2.49.
	[TestCase(KeyCode.Escape, "Escape")]
	[TestCase(KeyCode.D1, "1")]
	[TestCase(KeyCode.D2, "2")]
	[TestCase(KeyCode.D3, "3")]
	[TestCase(KeyCode.D4, "4")]
	[TestCase(KeyCode.D5, "5")]
	[TestCase(KeyCode.D6, "6")]
	[TestCase(KeyCode.D7, "7")]
	[TestCase(KeyCode.D8, "8")]
	[TestCase(KeyCode.D9, "9")]
	[TestCase(KeyCode.D0, "0")]
	[TestCase(KeyCode.Minus, "minus")]
	[TestCase(KeyCode.Equal, "equal")]
	[TestCase(KeyCode.Backspace, "BackSpace")]
	[TestCase(KeyCode.Tab, "Tab")]
	[TestCase(KeyCode.Q, "q")]
	[TestCase(KeyCode.W, "w")]
	[TestCase(KeyCode.E, "e")]
	[TestCase(KeyCode.R, "r")]
	[TestCase(KeyCode.T, "t")]
	[TestCase(KeyCode.Y, "y")]
	[TestCase(KeyCode.U, "u")]
	[TestCase(KeyCode.I, "i")]
	[TestCase(KeyCode.O, "o")]
	[TestCase(KeyCode.P, "p")]
	[TestCase(KeyCode.BracketLeft, "bracketleft")]
	[TestCase(KeyCode.BracketRight, "bracketright")]
	[TestCase(KeyCode.Enter, "Return")]
	[TestCase(KeyCode.LeftControl, "Control_L")]
	[TestCase(KeyCode.A, "a")]
	[TestCase(KeyCode.S, "s")]
	[TestCase(KeyCode.D, "d")]
	[TestCase(KeyCode.F, "f")]
	[TestCase(KeyCode.G, "g")]
	[TestCase(KeyCode.H, "h")]
	[TestCase(KeyCode.J, "j")]
	[TestCase(KeyCode.K, "k")]
	[TestCase(KeyCode.L, "l")]
	[TestCase(KeyCode.Semicolon, "semicolon")]
	[TestCase(KeyCode.Quote, "apostrophe")]
	[TestCase(KeyCode.Backquote, "grave")]
	[TestCase(KeyCode.LeftShift, "Shift_L")]
	[TestCase(KeyCode.Backslash, "backslash")]
	[TestCase(KeyCode.Z, "z")]
	[TestCase(KeyCode.X, "x")]
	[TestCase(KeyCode.C, "c")]
	[TestCase(KeyCode.V, "v")]
	[TestCase(KeyCode.B, "b")]
	[TestCase(KeyCode.N, "n")]
	[TestCase(KeyCode.M, "m")]
	[TestCase(KeyCode.Comma, "comma")]
	[TestCase(KeyCode.Period, "period")]
	[TestCase(KeyCode.Slash, "slash")]
	[TestCase(KeyCode.RightShift, "Shift_R")]
	[TestCase(KeyCode.NumpadMultiply, "KP_Multiply")]
	[TestCase(KeyCode.LeftAlt, "Alt_L")]
	[TestCase(KeyCode.Space, "space")]
	[TestCase(KeyCode.CapsLock, "Caps_Lock")]
	[TestCase(KeyCode.F1, "F1")]
	[TestCase(KeyCode.F2, "F2")]
	[TestCase(KeyCode.F3, "F3")]
	[TestCase(KeyCode.F4, "F4")]
	[TestCase(KeyCode.F5, "F5")]
	[TestCase(KeyCode.F6, "F6")]
	[TestCase(KeyCode.F7, "F7")]
	[TestCase(KeyCode.F8, "F8")]
	[TestCase(KeyCode.F9, "F9")]
	[TestCase(KeyCode.F10, "F10")]
	[TestCase(KeyCode.NumLock, "Num_Lock")]
	[TestCase(KeyCode.ScrollLock, "Scroll_Lock")]
	[TestCase(KeyCode.Numpad7, "KP_Home")]
	[TestCase(KeyCode.Numpad8, "KP_Up")]
	[TestCase(KeyCode.Numpad9, "KP_Prior")]
	[TestCase(KeyCode.NumpadSubtract, "KP_Subtract")]
	[TestCase(KeyCode.Numpad4, "KP_Left")]
	[TestCase(KeyCode.Numpad5, "KP_Begin")]
	[TestCase(KeyCode.Numpad6, "KP_Right")]
	[TestCase(KeyCode.NumpadAdd, "KP_Add")]
	[TestCase(KeyCode.Numpad1, "KP_End")]
	[TestCase(KeyCode.Numpad2, "KP_Down")]
	[TestCase(KeyCode.Numpad3, "KP_Next")]
	[TestCase(KeyCode.Numpad0, "KP_Insert")]
	[TestCase(KeyCode.NumpadDecimal, "KP_Delete")]
	[TestCase(KeyCode.IntlBackslash, "less")]
	[TestCase(KeyCode.F11, "F11")]
	[TestCase(KeyCode.F12, "F12")]
	[TestCase(KeyCode.NumpadEnter, "KP_Enter")]
	[TestCase(KeyCode.RightControl, "Control_R")]
	[TestCase(KeyCode.NumpadDivide, "KP_Divide")]
	[TestCase(KeyCode.PrintScreen, "Print")]
	[TestCase(KeyCode.RightAlt, "Alt_R")]
	[TestCase(KeyCode.Home, "Home")]
	[TestCase(KeyCode.ArrowUp, "Up")]
	[TestCase(KeyCode.PageUp, "Prior")]
	[TestCase(KeyCode.ArrowLeft, "Left")]
	[TestCase(KeyCode.ArrowRight, "Right")]
	[TestCase(KeyCode.End, "End")]
	[TestCase(KeyCode.ArrowDown, "Down")]
	[TestCase(KeyCode.PageDown, "Next")]
	[TestCase(KeyCode.Insert, "Insert")]
	[TestCase(KeyCode.Delete, "Delete")]
	[TestCase(KeyCode.AudioVolumeMute, "XF86AudioMute")]
	[TestCase(KeyCode.AudioVolumeDown, "XF86AudioLowerVolume")]
	[TestCase(KeyCode.AudioVolumeUp, "XF86AudioRaiseVolume")]
	[TestCase(KeyCode.Pause, "Pause")]
	[TestCase(KeyCode.LeftMeta, "Super_L")]
	[TestCase(KeyCode.RightMeta, "Super_R")]
	[TestCase(KeyCode.MediaTrackNext, "XF86AudioNext")]
	[TestCase(KeyCode.MediaPlayPause, "XF86AudioPlay")]
	[TestCase(KeyCode.MediaTrackPrevious, "XF86AudioPrev")]
	[TestCase(KeyCode.MediaStop, "XF86AudioStop")]
	[TestCase(KeyCode.F13, "XF86Tools")]
	[TestCase(KeyCode.F14, "XF86Launch5")]
	[TestCase(KeyCode.F15, "XF86Launch6")]
	[TestCase(KeyCode.F16, "XF86Launch7")]
	[TestCase(KeyCode.F17, "XF86Launch8")]
	[TestCase(KeyCode.F18, "XF86Launch9")]
	[TestCase(KeyCode.F19, "F19")]
	[TestCase(KeyCode.F20, "XF86AudioMicMute")]
	[TestCase(KeyCode.F21, "XF86TouchpadToggle")]
	[TestCase(KeyCode.F22, "XF86TouchpadOn")]
	[TestCase(KeyCode.F23, "XF86TouchpadOff")]
	[TestCase(KeyCode.F24, "F24")]
	public void A_key_is_named_by_the_keysym_it_carries_on_a_us_keyboard(KeyCode key, string expected)
	{
		Assert.That(XkbNames.TryGetKeysymName(key, out var name) ? name : null, Is.EqualTo(expected));
	}

	[Test]
	public void Every_key_has_a_name()
	{
		var unnamed = Enum.GetValues<KeyCode>()
			.Where(key => key != KeyCode.None && !XkbNames.TryGetKeysymName(key, out _));

		Assert.That(unnamed, Is.Empty);
	}

	[Test]
	public void No_key_and_an_undefined_value_have_no_name()
	{
		Assert.Multiple(() =>
		{
			Assert.That(XkbNames.TryGetKeysymName(KeyCode.None, out _), Is.False);
			Assert.That(XkbNames.TryGetKeysymName((KeyCode)10_000, out _), Is.False);
			Assert.That(XkbNames.TryGetTrigger(KeyModifier.Control, KeyCode.None, out _), Is.False);
		});
	}

	[TestCase(KeyModifier.Control | KeyModifier.Shift, KeyCode.F3, "CTRL+SHIFT+F3")]
	[TestCase(KeyModifier.Meta, KeyCode.Z, "LOGO+z")]
	[TestCase(KeyModifier.Control | KeyModifier.Alt, KeyCode.Enter, "CTRL+ALT+Return")]
	[TestCase(KeyModifier.Meta | KeyModifier.Shift | KeyModifier.Alt | KeyModifier.Control,
		KeyCode.A,
		"CTRL+ALT+SHIFT+LOGO+a")]
	[TestCase(KeyModifier.RightControl, KeyCode.A, "CTRL+a")]
	[TestCase(KeyModifier.RightShift | KeyModifier.RightMeta, KeyCode.D1, "SHIFT+LOGO+1")]
	[TestCase(KeyModifier.Control | KeyModifier.RightControl, KeyCode.A, "CTRL+a")]
	[TestCase(KeyModifier.None, KeyCode.NumpadAdd, "KP_Add")]
	[TestCase(KeyModifier.None, KeyCode.MediaPlayPause, "XF86AudioPlay")]
	[TestCase(KeyModifier.Control, KeyCode.LeftControl, "CTRL+Control_L")]
	[TestCase(KeyModifier.Control | (KeyModifier)(1 << 12), KeyCode.A, "CTRL+a")]
	public void A_trigger_is_written_in_the_shortcuts_specification_format(
		KeyModifier modifiers,
		KeyCode key,
		string expected)
	{
		Assert.That(XkbNames.TryGetTrigger(modifiers, key, out var trigger) ? trigger : null, Is.EqualTo(expected));
	}

	[Test]
	public void Right_alt_binds_as_alt_even_where_the_layout_makes_it_altgr()
	{
		Assert.That(XkbNames.TryGetTrigger(KeyModifier.RightAlt, KeyCode.X, out var trigger) ? trigger : null,
			Is.EqualTo("ALT+x"));
	}

	[TestCase(0xF6u, "odiaeresis")]
	[TestCase(0xDFu, "ssharp")]
	[TestCase(0xABu, "guillemotleft")]
	[TestCase(0xFE51u, "dead_acute")]
	[TestCase(0x6D6u, "Cyrillic_zhe")]
	[TestCase(0x1F9u, "uring")]
	[TestCase(0xFF55u, "Prior")]
	[TestCase(0x1008FF14u, "XF86AudioPlay")]
	[TestCase(0x100810F4u, "XF86BrightnessAuto")]
	[TestCase(0x100012Cu, "Ibreve")]
	[TestCase(0x1000436u, "U0436")]
	[TestCase(0x101F600u, "U1F600")]
	[TestCase(0x110FFFFu, "U10FFFF")]
	public void A_keysym_is_named_as_xkbcommon_names_it(uint keysym, string expected)
	{
		Assert.That(XkbNames.TryGetName(keysym, out var name) ? name : null, Is.EqualTo(expected));
	}

	[TestCase(0u)]
	[TestCase(0xFFFFFFu)]
	[TestCase(0x1000000u)]
	[TestCase(0x10000F6u)]
	[TestCase(0x1005FF10u)]
	[TestCase(0x2000000u)]
	public void A_value_that_names_no_keysym_has_no_name(uint keysym)
	{
		Assert.Multiple(() =>
		{
			Assert.That(XkbNames.TryGetName(keysym, out _), Is.False);
			Assert.That(XkbNames.TryGetKeysymTrigger(KeyModifier.Control, keysym, out _), Is.False);
		});
	}

	[Test]
	public void A_layout_keysym_makes_a_trigger_for_the_key_that_gives_it()
	{
		Assert.That(XkbNames.TryGetKeysymTrigger(KeyModifier.Control, 0xF6, out var trigger) ? trigger : null,
			Is.EqualTo("CTRL+odiaeresis"));
	}

	[Test]
	public void Every_name_is_a_shortcuts_specification_identifier()
	{
		var identifier = new Regex("^[A-Za-z0-9_]+$");
		var invalid = XkbKeysymTable.Names.Values.Where(name => !identifier.IsMatch(name));

		Assert.That(invalid, Is.Empty);
	}
}
