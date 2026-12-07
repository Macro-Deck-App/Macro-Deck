namespace MacroDeck.Sdk.Devices;

/// <summary>What kind of device a provider's device is, so Macro Deck can pick a fitting built-in icon and
/// group the device with its own kind.</summary>
public enum DeviceKind
{
	/// <summary>The provider does not say. Macro Deck shows its generic icon for the device.</summary>
	Unknown = 0,

	Desktop = 1,

	Tablet = 2,

	Phone = 3,

	/// <summary>Dedicated hardware: a Stream Deck, a macro pad or a pedal.</summary>
	Deck = 4
}
