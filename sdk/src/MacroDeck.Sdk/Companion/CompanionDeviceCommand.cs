namespace MacroDeck.Sdk.Companion;

/// <summary>A command for a Companion device. Create one with the static members.</summary>
public sealed record CompanionDeviceCommand
{
	private CompanionDeviceCommand(
		CompanionDeviceCommandKind kind,
		int? brightnessPercent = null,
		string? orientation = null,
		Uri? url = null,
		string? text = null,
		CompanionFlashlightMode? flashlight = null)
	{
		Kind = kind;
		BrightnessPercent = brightnessPercent;
		Orientation = orientation;
		Url = url;
		Text = text;
		Flashlight = flashlight;
	}

	/// <summary>The longest text <see cref="SetClipboardText" /> accepts, in characters.</summary>
	public const int MaximumClipboardTextLength = 10000;

	public CompanionDeviceCommandKind Kind { get; }

	/// <summary>The brightness from 0 to 100 for <see cref="CompanionDeviceCommandKind.SetBrightness" />.</summary>
	public int? BrightnessPercent { get; }

	/// <summary>One of <see cref="CompanionOrientations" /> for <see cref="CompanionDeviceCommandKind.SetOrientation" />.</summary>
	public string? Orientation { get; }

	/// <summary>The page for <see cref="CompanionDeviceCommandKind.OpenUrl" />.</summary>
	public Uri? Url { get; }

	/// <summary>The text for <see cref="CompanionDeviceCommandKind.SetClipboardText" />.</summary>
	public string? Text { get; }

	/// <summary>What <see cref="CompanionDeviceCommandKind.SetFlashlight" /> does.</summary>
	public CompanionFlashlightMode? Flashlight { get; }

	public static CompanionDeviceCommand Vibrate { get; } = new(CompanionDeviceCommandKind.Vibrate);

	public static CompanionDeviceCommand ScreenOn { get; } = new(CompanionDeviceCommandKind.ScreenOn);

	public static CompanionDeviceCommand ScreenOff { get; } = new(CompanionDeviceCommandKind.ScreenOff);

	public static CompanionDeviceCommand Focus { get; } = new(CompanionDeviceCommandKind.Focus);

	public static CompanionDeviceCommand StartScreensaver { get; } = new(CompanionDeviceCommandKind.StartScreensaver);

	public static CompanionDeviceCommand StopScreensaver { get; } = new(CompanionDeviceCommandKind.StopScreensaver);

	/// <summary>
	/// Opens <paramref name="url" /> in the device's browser. A browser that blocks the new window offers the link
	/// to its user instead, which still counts as done.
	/// </summary>
	/// <remarks>
	/// A plugin may send this and <see cref="SetClipboardText" /> only in answer to the user: within a few seconds
	/// after one of its actions started or after the user pressed or changed one of its UI elements, and once per
	/// device for each such interaction. Outside of that <see cref="ICompanionDeviceApi.SendAsync" /> answers false
	/// and <see cref="ICompanionDeviceApi.RequestAsync" /> fails with
	/// <see cref="CompanionDeviceFailure.OutsideInteraction" />.
	/// </remarks>
	/// <exception cref="ArgumentException"><paramref name="url" /> is not an absolute <c>http</c> or <c>https</c>
	/// URL.</exception>
	public static CompanionDeviceCommand OpenUrl(Uri url)
	{
		ArgumentNullException.ThrowIfNull(url);
		if (!url.IsAbsoluteUri || url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps)
		{
			throw new ArgumentException("Only absolute http and https URLs can be opened.", nameof(url));
		}

		return new CompanionDeviceCommand(CompanionDeviceCommandKind.OpenUrl, url: url);
	}

	/// <summary>Replaces the device's clipboard with <paramref name="text" />. See <see cref="OpenUrl" /> for when a
	/// plugin may send it.</summary>
	/// <exception cref="ArgumentException"><paramref name="text" /> is longer than
	/// <see cref="MaximumClipboardTextLength" />.</exception>
	public static CompanionDeviceCommand SetClipboardText(string text)
	{
		ArgumentNullException.ThrowIfNull(text);
		if (text.Length > MaximumClipboardTextLength)
		{
			throw new ArgumentException($"The text is longer than {MaximumClipboardTextLength} characters.",
				nameof(text));
		}

		return new CompanionDeviceCommand(CompanionDeviceCommandKind.SetClipboardText, text: text);
	}

	public static CompanionDeviceCommand SetFlashlight(CompanionFlashlightMode mode)
	{
		if (!Enum.IsDefined(mode))
		{
			throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown flashlight mode.");
		}

		return new CompanionDeviceCommand(CompanionDeviceCommandKind.SetFlashlight, flashlight: mode);
	}

	/// <exception cref="ArgumentOutOfRangeException"><paramref name="percent" /> is not between 0 and 100.</exception>
	public static CompanionDeviceCommand SetBrightness(int percent)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(percent);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, 100);
		return new CompanionDeviceCommand(CompanionDeviceCommandKind.SetBrightness, percent);
	}

	/// <exception cref="ArgumentException"><paramref name="orientation" /> is not one of <see cref="CompanionOrientations" />.</exception>
	public static CompanionDeviceCommand SetOrientation(string orientation)
	{
		if (orientation is not (CompanionOrientations.Automatic
			or CompanionOrientations.Portrait
			or CompanionOrientations.Landscape))
		{
			throw new ArgumentException($"Unknown orientation '{orientation}'.", nameof(orientation));
		}

		return new CompanionDeviceCommand(CompanionDeviceCommandKind.SetOrientation, orientation: orientation);
	}
}
