namespace MacroDeck.Sdk.Companion;

public enum CompanionDeviceCommandKind
{
	SetBrightness,
	SetOrientation,
	Vibrate,

	/// <summary>Needs <see cref="CompanionDeviceCapabilities.ScreenOn" />.</summary>
	ScreenOn,

	/// <summary>Needs <see cref="CompanionDeviceCapabilities.ScreenOff" />.</summary>
	ScreenOff,

	/// <summary>Brings Macro Deck to the front on the device. Needs <see cref="CompanionDeviceCapabilities.Focus" />.</summary>
	Focus,

	/// <summary>Opens a web page on the device. Needs <see cref="CompanionDeviceCapabilities.OpenUrl" />.</summary>
	OpenUrl,

	/// <summary>Replaces the device's clipboard with a text. Needs <see cref="CompanionDeviceCapabilities.Clipboard" />.</summary>
	SetClipboardText,

	/// <summary>Needs <see cref="CompanionDeviceCapabilities.Flashlight" />.</summary>
	SetFlashlight,

	/// <summary>Shows the device's screensaver now. Needs <see cref="CompanionDeviceCapabilities.Screensaver" />.</summary>
	StartScreensaver,

	/// <summary>Closes the device's screensaver. Needs <see cref="CompanionDeviceCapabilities.Screensaver" />.</summary>
	StopScreensaver
}
