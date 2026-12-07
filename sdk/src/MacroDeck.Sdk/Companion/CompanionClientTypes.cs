namespace MacroDeck.Sdk.Companion;

/// <summary>What kind of client a Companion device is, see <see cref="CompanionDeviceState.ClientType" />.</summary>
public static class CompanionClientTypes
{
	/// <summary>The Companion app on a phone or tablet.</summary>
	public const string App = "app";

	/// <summary>
	/// Macro Deck's web client in a browser. It reports no battery, brightness or app version and supports only the
	/// commands its <see cref="CompanionDeviceState.Capabilities" /> name.
	/// </summary>
	public const string Browser = "browser";
}
