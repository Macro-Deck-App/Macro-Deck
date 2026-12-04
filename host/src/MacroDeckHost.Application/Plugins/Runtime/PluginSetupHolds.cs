using System.Collections.Concurrent;

namespace MacroDeckHost.Application.Plugins.Runtime;

public sealed class PluginSetupHolds
{
	public static readonly TimeSpan IdleLifetime = TimeSpan.FromMinutes(15);

	private readonly ConcurrentDictionary<(string PluginId, Guid HoldId), DateTimeOffset> _expiries = new();
	private readonly TimeProvider _timeProvider;

	public PluginSetupHolds(TimeProvider timeProvider)
	{
		_timeProvider = timeProvider;
	}

	public bool IsHeld(string pluginId)
	{
		var now = _timeProvider.GetUtcNow();
		var held = false;
		foreach (var (key, expiry) in _expiries)
		{
			if (!string.Equals(key.PluginId, pluginId, StringComparison.Ordinal))
			{
				continue;
			}

			if (expiry > now)
			{
				held = true;
			}
			else
			{
				_expiries.TryRemove(new KeyValuePair<(string, Guid), DateTimeOffset>(key, expiry));
			}
		}

		return held;
	}

	public Guid Acquire(string pluginId)
	{
		var holdId = Guid.NewGuid();
		_expiries[(pluginId, holdId)] = _timeProvider.GetUtcNow() + IdleLifetime;
		return holdId;
	}

	public void Renew(string pluginId, Guid holdId)
	{
		_expiries[(pluginId, holdId)] = _timeProvider.GetUtcNow() + IdleLifetime;
	}

	public void Release(string pluginId, Guid holdId)
	{
		_expiries.TryRemove((pluginId, holdId), out _);
	}
}
