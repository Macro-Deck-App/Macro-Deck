using MacroDeck.Plugin.Protocol.Limits;

namespace MacroDeckHost.Plugins.Capabilities.Callbacks;

public sealed class WidgetTypeCallbackThrottle
{
	private readonly HostCallbackThrottle _bucket;

	public WidgetTypeCallbackThrottle(TimeProvider timeProvider)
	{
		_bucket = new HostCallbackThrottle(timeProvider,
			ProtocolLimits.MaxWidgetTypeRegistrationBurst,
			ProtocolLimits.MaxWidgetTypeRegistrationsPerSecond);
	}

	public bool TryConsume(string pluginId)
	{
		return _bucket.TryConsume(pluginId);
	}
}
