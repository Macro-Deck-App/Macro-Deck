using MacroDeck.Plugin.Protocol.Capabilities.AiAgents;
using MacroDeck.Sdk;
using MacroDeck.Sdk.AiAgents;
using MacroDeckHost.Application.Integrations;

namespace MacroDeckHost.Application.AiAgents;

public interface IAiAgentRegistry
{
	IReadOnlyList<AiAgentSource> GetSources();

	AiAgentSource? Find(string integrationId);

	void ReconcileSubscriptions();
}

public sealed class AiAgentRegistry : IAiAgentRegistry, IDisposable
{
	private readonly Lock _gate = new();
	private readonly IIntegrationRegistry _integrations;
	private readonly IAiAgentSyncSignal _signal;
	private readonly Dictionary<string, Subscription> _subscriptions = new(StringComparer.Ordinal);

	public AiAgentRegistry(IIntegrationRegistry integrations, IAiAgentSyncSignal signal)
	{
		_integrations = integrations;
		_signal = signal;
	}

	public IReadOnlyList<AiAgentSource> GetSources()
	{
		return [.. EnabledProviders().Select(ToSource).OfType<AiAgentSource>()];
	}

	public AiAgentSource? Find(string integrationId)
	{
		return GetSources()
			.FirstOrDefault(source => string.Equals(source.IntegrationId, integrationId, StringComparison.Ordinal));
	}

	// Matched by instance, not by id: a re-registered integration is a new object under the same id, and an
	// event on the old one would never fire again.
	public void ReconcileSubscriptions()
	{
		var current = EnabledProviders().ToDictionary(integration => integration.Id, StringComparer.Ordinal);

		lock (_gate)
		{
			foreach (var (integrationId, subscription) in _subscriptions.ToList())
			{
				if (current.TryGetValue(integrationId, out var integration)
					&& ReferenceEquals(integration, subscription.Provider))
				{
					continue;
				}

				subscription.Provider.Changed -= subscription.Handler;
				_subscriptions.Remove(integrationId);
			}

			foreach (var (integrationId, integration) in current)
			{
				if (_subscriptions.ContainsKey(integrationId))
				{
					continue;
				}

				var provider = (IAiAgentProvider)integration;
				EventHandler<AiAgentChangedEventArgs> handler
					= (_, args) => _signal.Request(integrationId, args?.Section);
				provider.Changed += handler;
				_subscriptions[integrationId] = new Subscription(provider, handler);
			}
		}
	}

	public void Dispose()
	{
		lock (_gate)
		{
			foreach (var subscription in _subscriptions.Values)
			{
				subscription.Provider.Changed -= subscription.Handler;
			}

			_subscriptions.Clear();
		}
	}

	private static AiAgentSource? ToSource(IIntegration integration)
	{
		var provider = (IAiAgentProvider)integration;
		var name = ProviderDisplayName.Resolve(provider.ProviderName, integration);
		var source = integration is IRemoteAiAgentSource remote
			? new AiAgentSource(integration.Id,
				name,
				remote.AiAgentFeatures.Contains(AiAgentFeatures.Sessions, StringComparer.Ordinal),
				remote.AiAgentFeatures.Contains(AiAgentFeatures.SessionControl, StringComparer.Ordinal),
				remote.AiAgentFeatures.Contains(AiAgentFeatures.Interactions, StringComparer.Ordinal),
				remote.AiAgentFeatures.Contains(AiAgentFeatures.Usage, StringComparer.Ordinal),
				provider)
			: new AiAgentSource(integration.Id,
				name,
				provider is IAiAgentSessionProvider,
				provider is IAiAgentSessionControlProvider,
				provider is IAiAgentInteractionProvider,
				provider is IAiAgentUsageProvider,
				provider);

		return source is { HasSessions: false, HasInteractions: false, HasUsage: false } ? null : source;
	}

	private IEnumerable<IIntegration> EnabledProviders()
	{
		return _integrations.Integrations
			.Where(integration => integration is IAiAgentProvider && _integrations.IsEnabled(integration.Id));
	}

	private sealed record Subscription(IAiAgentProvider Provider, EventHandler<AiAgentChangedEventArgs> Handler);
}
