namespace MacroDeck.Plugin.Protocol.Callbacks;

/// <summary>
/// The <c>host.state</c> data for <see cref="HostApis.KeyboardLayout" />, the same for every plugin: the keysyms
/// level 0 of the active Linux layout puts on the letter, digit and punctuation keys. Sent on registration and
/// whenever the layout changes; an empty <see cref="LinuxKeys" /> means the host knows no layout now. A push whose
/// revision is at or below the last one applied in the same session is stale and ignored. An SDK that predates it
/// ignores the push.
/// </summary>
public sealed record KeyboardLayoutStateDto
{
	public long Revision { get; init; }

	public IReadOnlyList<KeyboardLayoutKeyDto> LinuxKeys { get; init; } = [];
}

/// <summary>One key of <see cref="KeyboardLayoutStateDto" />: an evdev code and the keysym the layout puts on it.</summary>
public sealed record KeyboardLayoutKeyDto
{
	public int EvdevCode { get; init; }

	public uint Keysym { get; init; }
}
