namespace MacroDeck.Sdk.AiAgents;

/// <summary>
/// The base of every AI agent capability. An integration implements one or more of the interfaces derived
/// from it, in any combination: <see cref="IAiAgentSessionProvider" />,
/// <see cref="IAiAgentSessionControlProvider" />, <see cref="IAiAgentInteractionProvider" /> and
/// <see cref="IAiAgentUsageProvider" />. The host offers only what is implemented: a provider that reports
/// usage alone never shows up with sessions or requests.
/// </summary>
/// <remarks>
/// The host caches what it reads and decides when to read again: after <see cref="Changed" /> and on a slow
/// fallback poll. Sessions, requests and usage are read independently of each other, so one slow or failing
/// read does not hold up the others.
/// </remarks>
public interface IAiAgentProvider
{
	/// <summary>Human-readable provider name, e.g. "Example Agent".</summary>
	/// <remarks>
	/// Optional. A provider that leaves this at the default is described by its integration's name
	/// instead - for a plugin, the <c>manifest.json</c> name.
	/// </remarks>
	string ProviderName => string.Empty;

	/// <summary>
	/// The provider's brand colour as <c>#rrggbb</c>, e.g. <c>#d97757</c>. Optional. The AI agent widgets use
	/// it as their accent (running sessions, rings, bars) unless the user picks one; colours that mean a
	/// state, such as waiting or failed, stay as they are. A value that is not a colour is ignored.
	/// </summary>
	string? AccentColor => null;

	/// <summary>
	/// Raised when a later read would answer differently. May be raised on any thread, and as often as
	/// changes happen: the host coalesces bursts.
	/// </summary>
	/// <remarks>
	/// Raise it with <see cref="AiAgentDataSection.Requests" /> as soon as a request appears, is answered
	/// elsewhere or is withdrawn, so that every device shows the same pending requests. In a plugin, the SDK
	/// forwards this event to the host for you.
	/// </remarks>
	event EventHandler<AiAgentChangedEventArgs>? Changed;
}
