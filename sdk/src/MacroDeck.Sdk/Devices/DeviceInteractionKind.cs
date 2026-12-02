namespace MacroDeck.Sdk.Devices;

/// <summary>
/// The kind of hardware interaction a device reports through <see cref="IDeviceSession.SendInteractionAsync" />.
/// </summary>
/// <remarks>
/// Only <see cref="Press" />, <see cref="Release" />, <see cref="ShortPress" />, <see cref="LongPress" /> and, on a
/// slider, <see cref="Analog" /> are executed today; the remaining kinds are accepted by the contract and reported
/// unsupported until a widget model exists for them. The enum exists so adding kinds later is additive rather
/// than a breaking change to a smaller one.
///
/// <para>
/// The host synthesizes <c>onShortPress</c>/<c>onLongPress</c> from a <see cref="Press" />/
/// <see cref="Release" /> pair using a 600 ms threshold. A provider that already distinguishes a short
/// from a long press in its own firmware or driver should send <see cref="ShortPress" /> or
/// <see cref="LongPress" /> explicitly instead of the raw press/release pair, so the host does not have
/// to re-derive what the device already knows.
/// </para>
///
/// <para>
/// Double taps are recognised only from <see cref="Press" />/<see cref="Release" /> pairs. For a built-in widget
/// with a Double Tap action (not a plugin-served tile), the host holds the <c>onShortPress</c> synthesized from
/// a pair for 400 ms and runs the Double Tap action instead when a second press starts in that window and is
/// released before the long press threshold. An explicit <see cref="ShortPress" /> is always run at once, never forms a double tap, and keeps
/// its verdict.
/// </para>
/// </remarks>
public enum DeviceInteractionKind
{
	Unknown = 0,

	Press = 1,

	Release = 2,

	ShortPress = 3,

	LongPress = 4,

	EncoderTurn = 5,

	EncoderPress = 6,

	EncoderRelease = 7,

	TouchStart = 8,

	TouchMove = 9,

	TouchEnd = 10,

	/// <summary>
	/// Drags a slider to an absolute track position: <see cref="DeviceInteraction.Value" /> from <c>0</c> at its
	/// minimum to <c>1</c> at its maximum, clamped and snapped to the slider's step. Report every position the
	/// drag passes. The host moves the slider to the newest one at most every 100 ms and commits the last one
	/// once no report has arrived for 300 ms, as when the user lets go of a slider on screen; a variable written
	/// only on release is written then. Each report is answered <see cref="DeviceInteractionStatus.Accepted" />
	/// without waiting for a write, and one without a finite <see cref="DeviceInteraction.Value" /> is answered
	/// <see cref="DeviceInteractionStatus.NotSupported" />.
	/// <para>
	/// The built-in Slider lists this kind in <see cref="DeviceSurfaceWidget.SupportedInteractions" />. A tile a
	/// plugin serves takes it without listing it when the control that claims its press is a slider. A host that
	/// predates it lists it nowhere and answers <see cref="DeviceInteractionStatus.NotSupported" />. A device that
	/// shows host-rendered key images turns a touch into the position with <see cref="DeviceKeyImage.Slider" />.
	/// </para>
	/// </summary>
	Analog = 11
}
