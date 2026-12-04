namespace MacroDeck.Plugin.Protocol.Callbacks;

/// <summary>
/// The <c>host.state</c> payload pushed for <see cref="HostApis.Browser" />, per plugin, on registration.
/// </summary>
public sealed record BrowserStateDto
{
	/// <summary>Whether this plugin may open web pages and the computer can open them.</summary>
	public bool Supported { get; init; }
}

/// <summary>The arguments of <c>browser/open</c>.</summary>
public sealed record BrowserOpenArguments
{
	/// <summary>The absolute http or https URL to open.</summary>
	public string Url { get; init; } = string.Empty;
}

/// <summary>The answer of <c>browser/open</c>.</summary>
public sealed record BrowserOpenResultDto
{
	/// <summary>
	/// What the host did, one of <c>Opened</c>, <c>Unsupported</c>, <c>HostLocked</c> or <c>OutsideInteraction</c>.
	/// A client treats a value it does not know as a refusal.
	/// </summary>
	public string Result { get; init; } = string.Empty;
}
