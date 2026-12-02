using MacroDeck.Plugin.Protocol.Limits;

namespace MacroDeckHost.Plugins.Capabilities.Callbacks;

public sealed class MusicPlayerArtworkCallbackThrottle
{
	private readonly HostCallbackThrottle _bucket;

	public MusicPlayerArtworkCallbackThrottle(TimeProvider timeProvider)
		: this(timeProvider,
			ProtocolLimits.MaxMusicPlayerArtworkRegistrationBurst,
			ProtocolLimits.MaxMusicPlayerArtworkRegistrationsPerSecond)
	{
	}

	public MusicPlayerArtworkCallbackThrottle(TimeProvider timeProvider, int capacity, double refillPerSecond)
	{
		_bucket = new HostCallbackThrottle(timeProvider, capacity, refillPerSecond);
	}

	public bool TryConsume(string pluginId)
	{
		return _bucket.TryConsume(pluginId);
	}
}
