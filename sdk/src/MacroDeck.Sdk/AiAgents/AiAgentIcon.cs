using MacroDeck.Sdk.Actions;

namespace MacroDeck.Sdk.AiAgents;

/// <summary>
/// The icon of an <see cref="AiAgentSession" />, named by reference instead of sent as bytes. It is never a
/// URL: the host never fetches one on a provider's say-so. Create one with <see cref="PluginIcon" />.
/// </summary>
/// <param name="Type">Which host-side source resolves <paramref name="Reference" />.</param>
/// <param name="Reference">Source-specific identity of the icon.</param>
public sealed record AiAgentIcon(string Type, string Reference)
{
	public const string PluginIconType = "plugin-icon";

	/// <summary>
	/// An icon from one of the calling plugin's own bundled icon packs, named by the pack's key in the
	/// manifest's <c>bundledIconPacks</c> and the icon's name inside that pack. The host resolves it against
	/// that plugin's packs only. An unknown key or name, or an integration that is not a plugin, shows the
	/// integration's own icon instead.
	/// </summary>
	/// <exception cref="ArgumentException"><paramref name="key" /> is not a bundled pack key (lowercase ASCII
	/// letters, digits and inner hyphens, at most 64 characters), or <paramref name="name" /> is blank or
	/// contains a slash.</exception>
	public static AiAgentIcon PluginIcon(string key, string name)
	{
		return new AiAgentIcon(PluginIconType, PluginIconReferences.Format(key, name));
	}
}
