namespace MacroDeck.Sdk.Links;

/// <summary>What <see cref="IHostBrowser.OpenAsync" /> did with a link.</summary>
public enum HostBrowserOpenResult
{
	/// <summary>The link was handed to the operating system to open in the default browser.</summary>
	Opened,

	/// <summary>
	/// This Macro Deck or computer cannot open pages, or the Macro Deck predates this capability.
	/// </summary>
	Unsupported,

	/// <summary>The computer Macro Deck runs on is locked, so no page is opened for a user who stepped away.</summary>
	HostLocked,

	/// <summary>The plugin's manifest does not declare <c>host:browser</c>.</summary>
	NotAllowed,

	/// <summary>
	/// No action of this integration started and no user interaction with its UI happened in the last few seconds,
	/// or that interaction already opened a page.
	/// </summary>
	OutsideInteraction,

	/// <summary>The plugin exceeded its call budget; try again later. Only a plugin receives this.</summary>
	Throttled
}
