using MacroDeckHost.Application.Ui.Resources;

namespace MacroDeckHost.Tests.UnitTests.Ui.Resources;

[TestFixture]
internal sealed class AnimatedWebpTimingTests
{
	private static readonly byte[] _oneFrame =
	[
		.."RIFF"u8, 28, 0, 0, 0, .."WEBP"u8, .."ANMF"u8, 16, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0
	];

	[Test]
	public void Bytes_that_end_inside_a_frame_are_left_alone([Range(0, 35)] int length)
	{
		var truncated = _oneFrame[..length];

		AnimatedWebpTiming.StretchShortFrames(truncated);

		Assert.That(truncated, Is.EqualTo(_oneFrame[..length]));
	}

	[Test]
	public void Bytes_of_another_format_are_left_alone()
	{
		var other = _oneFrame.ToArray();
		"WAVE"u8.CopyTo(other.AsSpan(8));
		var before = other.ToArray();

		AnimatedWebpTiming.StretchShortFrames(other);

		Assert.That(other, Is.EqualTo(before));
	}
}
