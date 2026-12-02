namespace MacroDeck.Sdk.Devices;

/// <summary>
/// Where a slider lies on one <see cref="DeviceKeyImage" />, so a touchscreen can drag it with
/// <see cref="DeviceInteractionKind.Analog" />. Every coordinate is in pixels of that picture as the device
/// shows it, after the format's mirroring and rotation, from its top left corner.
/// </summary>
/// <remarks>
/// A touch inside <see cref="Left" />, <see cref="Top" />, <see cref="Width" /> and <see cref="Height" /> is on
/// the slider. Its position is the touch projected onto the line from (<see cref="StartX" />,
/// <see cref="StartY" />), where the level is 0, to (<see cref="EndX" />, <see cref="EndY" />), where it is 1,
/// clamped to 0..1: the <see cref="DeviceInteraction.Value" /> to report for <see cref="WidgetId" />. On a slider
/// that spans several keys the start or end lies outside the picture.
/// </remarks>
public sealed record DeviceKeyImageSlider
{
	/// <summary>The widget an <see cref="DeviceInteractionKind.Analog" /> report for this slider targets.</summary>
	public required string WidgetId { get; init; }

	public required double StartX { get; init; }

	public required double StartY { get; init; }

	public required double EndX { get; init; }

	public required double EndY { get; init; }

	public required double Left { get; init; }

	public required double Top { get; init; }

	public required double Width { get; init; }

	public required double Height { get; init; }
}
