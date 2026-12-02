namespace MacroDeck.Sdk.Limits;

/// <summary>
/// The per-plugin call budgets of the Macro Deck this integration is connected to, so an integration can
/// pace itself instead of learning them by being refused. Each property is <c>null</c> when that Macro Deck
/// does not report the budget. Budgets count host calls, and some calls are charged to more than one.
/// </summary>
public sealed record HostRateLimits
{
	/// <summary>A value that reports no budget, for a context that cannot ask Macro Deck.</summary>
	public static HostRateLimits Unknown { get; } = new();

	/// <summary>
	/// The general budget: every call into Macro Deck that no other budget covers, for example variable,
	/// config, deck, notification and companion device calls. Writing widget data is charged here as well as
	/// to <see cref="WidgetDataWrites" />. Updating a UI tree is not charged here; reporting a UI event's
	/// failure, opening a modal, opening a URL and reading an upload from it are.
	/// </summary>
	public HostRateLimit? HostCallbacks { get; init; }

	/// <summary>
	/// Registering and removing UI resources. <c>IUiResourceRegistry.RegisterAsync</c> costs one call, or two
	/// when Macro Deck does not hold the bytes yet, so an integration that registers only new images can make
	/// half of <see cref="HostRateLimit.PerSecond" /> registrations a second. <c>RemoveAsync</c> costs one,
	/// and registering a music player's artwork costs one here as well as one of
	/// <see cref="MusicPlayerArtworkRegistrations" />.
	/// </summary>
	public HostRateLimit? UiResourceRegistrations { get; init; }

	/// <summary>Registering the artwork of a music player as a UI resource, charged on top of
	/// <see cref="UiResourceRegistrations" />.</summary>
	public HostRateLimit? MusicPlayerArtworkRegistrations { get; init; }

	/// <summary>Writing a stored widget's data, charged on top of <see cref="HostCallbacks" />.</summary>
	public HostRateLimit? WidgetDataWrites { get; init; }

	/// <summary>Registering and withdrawing widget types, one call each, instead of
	/// <see cref="HostCallbacks" />.</summary>
	public HostRateLimit? WidgetTypeRegistrations { get; init; }

	/// <summary>Every video stream provider call, registering the provider and reporting streams and session
	/// changes included, instead of <see cref="HostCallbacks" />.</summary>
	public HostRateLimit? VideoStreamCalls { get; init; }

	/// <summary>Publishing, sending and requesting through <c>IMessageChannel</c>, together, instead of
	/// <see cref="HostCallbacks" />. Changing subscriptions is not charged.</summary>
	public HostRateLimit? MessagingCalls { get; init; }
}
