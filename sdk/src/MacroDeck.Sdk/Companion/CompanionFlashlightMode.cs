namespace MacroDeck.Sdk.Companion;

/// <summary>What <see cref="CompanionDeviceCommand.SetFlashlight" /> does with the device's flashlight.</summary>
public enum CompanionFlashlightMode
{
	On,

	Off,

	/// <summary>Switches the flashlight on when it is off and off when it is on.</summary>
	Toggle
}
