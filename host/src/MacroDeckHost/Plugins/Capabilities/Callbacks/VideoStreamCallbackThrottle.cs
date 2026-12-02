using MacroDeck.Plugin.Protocol.Limits;

namespace MacroDeckHost.Plugins.Capabilities.Callbacks;

public sealed class VideoStreamCallbackThrottle
{
	private readonly HostCallbackThrottle _bucket;

	public VideoStreamCallbackThrottle(
		TimeProvider timeProvider,
		int capacity = ProtocolLimits.MaxVideoStreamCallBurst,
		double refillPerSecond = ProtocolLimits.MaxVideoStreamCallsPerSecond)
	{
		_bucket = new HostCallbackThrottle(timeProvider, capacity, refillPerSecond);
	}

	public bool TryConsume(string pluginId)
	{
		return _bucket.TryConsume(pluginId);
	}
}
