using MacroDeckHost.Application.Plugins;

namespace MacroDeckHost.Application.Ui.Sessions;

public sealed class UiWebContentResolver
{
	private readonly UiSessionRegistry _sessions;
	private readonly IPluginSessionRegistry _plugins;

	public UiWebContentResolver(UiSessionRegistry sessions, IPluginSessionRegistry plugins)
	{
		_sessions = sessions;
		_plugins = plugins;
	}

	// The port comes from the session's own provider, never from the tree: a plugin can only ever have its
	// own listener framed, whatever path or plugin id its elements name.
	public bool TryResolveListenerPort(string sessionId, string principal, out int? listenerPort)
	{
		ArgumentNullException.ThrowIfNull(principal);

		listenerPort = null;
		if (_sessions.Find(sessionId) is not { State: UiSessionState.Opening or UiSessionState.Open } session
			|| !string.Equals(session.OwnerPrincipal, principal, StringComparison.Ordinal))
		{
			return false;
		}

		listenerPort = _plugins.GetListenerPort(session.ProviderId);
		return true;
	}
}
