using MacroDeckHost.Application.Events;
using Mediator;

namespace MacroDeckHost.Application.AiAgents;

// Published once a plugin is registered again, after its session was welcomed. SessionAttached is too
// early: a read sent before session.welcome makes the plugin drop the connection.
public sealed class AiAgentIntegrationStateChangedHandler : INotificationHandler<IntegrationStateChangedNotification>
{
	private readonly IAiAgentHub _hub;
	private readonly IAiAgentRegistry _registry;

	public AiAgentIntegrationStateChangedHandler(IAiAgentHub hub, IAiAgentRegistry registry)
	{
		_hub = hub;
		_registry = registry;
	}

	public ValueTask Handle(IntegrationStateChangedNotification notification, CancellationToken cancellationToken)
	{
		_registry.ReconcileSubscriptions();

		if (_registry.Find(notification.IntegrationId) is not null
			|| _hub.Snapshot.Providers.Any(provider => provider.IntegrationId == notification.IntegrationId))
		{
			_ = _hub.RefreshAsync(notification.IntegrationId);
		}

		return ValueTask.CompletedTask;
	}
}
