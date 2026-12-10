namespace MacroDeck.Plugin.Protocol.Callbacks;

/// <summary>
/// Optional behaviours of the host APIs that a plugin opts into with
/// <c>PluginSessionRequest.HostApiFeatures</c>. A plugin that does not name a feature keeps receiving the
/// payloads it was built for.
/// </summary>
public static class HostApiFeatures
{
	/// <summary>The plugin reads <c>color</c> as a script input type in the <see cref="HostApis.Scripts" />
	/// payload. Without it the host sends such an input as <c>text</c>, because an older SDK rejects a
	/// type it does not know and would otherwise lose the whole script list.</summary>
	public const string ScriptInputColor = "scripts.input-color";

	/// <summary>The plugin reads <c>resolvedValue</c> on <see cref="HostApis.EventBindings" /> entries and
	/// wants a push when only a bound variable's value changed. Without it the host omits the field and
	/// pushes only when the bindings themselves change, because an older SDK raises
	/// <c>BindingsChanged</c> on every push.</summary>
	public const string EventBindingResolvedValue = "event-bindings.resolved-value";

	/// <summary>The plugin reads the text operators <c>contains</c> and <c>startsWith</c> on
	/// <see cref="HostApis.EventBindings" /> parameters. Without it the host omits a parameter that carries
	/// one, so an older plugin that acts on the value alone never mistakes a partial value for an exact
	/// one.</summary>
	public const string EventBindingTextOperators = "event-bindings.text-operators";

	/// <summary>Every feature this protocol version defines.</summary>
	public static readonly IReadOnlyList<string> All =
		[ScriptInputColor, EventBindingResolvedValue, EventBindingTextOperators];
}
