using System.Text.Json;
using System.Text.Json.Serialization;

namespace MacroDeck.Ui.Components;

/// <summary>
/// How a reader draws a change of the animatable values of a <see cref="UiTransform" />, a wrapper
/// <see cref="UiModifier" /> or a <see cref="UiTextRun" />: over <see cref="Duration" /> on the
/// <see cref="Easing" /> curve, at the reader's own frame rate, instead of jumping to the new value. A producer
/// sends one patch per change rather than one per frame.
///
/// <para>
/// On the wire it is <c>{"duration":&lt;whole milliseconds&gt;,"easing":"&lt;name&gt;"}</c> under
/// <see cref="UiComponentProperties.Transition" />. A reader draws no transition for a duration that is
/// missing, not a number or not greater than <c>0</c>, clamps one above <c>10000</c> to <c>10000</c>, and draws
/// an easing it does not know as <see cref="UiComponentEasings.Linear" />. A reader that predates this value
/// ignores it and jumps to the new value, as before; a reader that draws still frames, such as a hardware
/// key, draws the new value.
/// </para>
///
/// <para>
/// <b>What it animates.</b> A change that arrives while a transition is running starts from the value
/// currently shown, so nothing jumps. A node that carries one also fades in from fully transparent when it
/// appears under a parent that was already drawn, and fades out where it was, out of layout and inert, when it
/// is removed from a parent that stays. The tree's first draw and the descendants of an appearing or leaving
/// node do not fade on their own. Under the device's reduced-motion setting a reader draws every change, the
/// appearance and the removal at once.
/// </para>
/// </summary>
[JsonConverter(typeof(UiTransitionJsonConverter))]
public sealed record UiTransition
{
	/// <summary>The longest transition a reader draws.</summary>
	public static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(10);

	private UiTransition(TimeSpan duration, string easing)
	{
		Duration = duration;
		Easing = easing;
	}

	/// <summary>How long a change takes, in whole milliseconds.</summary>
	public TimeSpan Duration { get; }

	/// <summary>The curve the change follows - see <see cref="UiComponentEasings" />.</summary>
	public string Easing { get; }

	/// <summary>A transition over <paramref name="duration" />, rounded to whole milliseconds, on the
	/// <paramref name="easing" /> curve.</summary>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="duration" /> is shorter than one millisecond
	/// or longer than <see cref="MaxDuration" />.</exception>
	/// <exception cref="ArgumentException"><paramref name="easing" /> is null, empty or whitespace.</exception>
	public static UiTransition Of(TimeSpan duration, string easing = UiComponentEasings.EaseOut)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(easing);

		var milliseconds = Math.Round(duration.TotalMilliseconds, MidpointRounding.AwayFromZero);

		if (milliseconds < 1 || milliseconds > MaxDuration.TotalMilliseconds)
		{
			throw new ArgumentOutOfRangeException(nameof(duration),
				duration,
				"A transition lasts from 1 ms to 10 s.");
		}

		return new UiTransition(TimeSpan.FromMilliseconds(milliseconds), easing);
	}
}

internal sealed class UiTransitionJsonConverter : JsonConverter<UiTransition>
{
	public override UiTransition Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		var wire = JsonSerializer.Deserialize<UiTransitionWire>(ref reader, options)
			?? throw new JsonException("A transition is an object with a duration and an easing.");

		if (!double.IsFinite(wire.Duration) || wire.Duration < 1)
		{
			throw new JsonException("A transition lasts at least 1 ms.");
		}

		return UiTransition.Of(
			TimeSpan.FromMilliseconds(Math.Min(wire.Duration, UiTransition.MaxDuration.TotalMilliseconds)),
			string.IsNullOrWhiteSpace(wire.Easing) ? UiComponentEasings.Linear : wire.Easing);
	}

	public override void Write(Utf8JsonWriter writer, UiTransition value, JsonSerializerOptions options)
	{
		writer.WriteStartObject();
		writer.WriteNumber("duration", (long)value.Duration.TotalMilliseconds);
		writer.WriteString("easing", value.Easing);
		writer.WriteEndObject();
	}

	private sealed record UiTransitionWire
	{
		[JsonPropertyName("duration")]
		public double Duration { get; init; }

		[JsonPropertyName("easing")]
		public string? Easing { get; init; }
	}
}
