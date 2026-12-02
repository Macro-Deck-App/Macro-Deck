using MacroDeck.Plugin.Protocol.Limits;

namespace MacroDeckHost.Plugins.Capabilities.Callbacks;

public sealed class WidgetDataWriteThrottle
{
	private readonly HostCallbackThrottle _bucket;

	public WidgetDataWriteThrottle(TimeProvider timeProvider)
	{
		_bucket = new HostCallbackThrottle(timeProvider,
			ProtocolLimits.MaxWidgetDataWriteBurst,
			ProtocolLimits.MaxWidgetDataWritesPerSecond);
	}

	public bool TryConsume(string pluginId)
	{
		return _bucket.TryConsume(pluginId);
	}
}
