using MacroDeck.Sdk;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Plugins.Capabilities;

namespace MacroDeckHost.Application.Plugins.Runtime;

public interface IPluginSetupGate
{
	Task<Guid?> HoldAsync(string integrationId, CancellationToken cancellationToken);

	void Renew(string integrationId, Guid holdId);

	void Release(string integrationId, Guid holdId);
}

public sealed class PluginSetupGate : IPluginSetupGate
{
	private static readonly TimeSpan _launchBudget = TimeSpan.FromSeconds(20);
	private static readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(100);

	private readonly IIntegrationRegistry _registry;
	private readonly PluginSetupHolds _holds;
	private readonly IPluginSupervisor _supervisor;
	private readonly IRemotePluginConnectionState _connections;
	private readonly TimeProvider _timeProvider;

	public PluginSetupGate(
		IIntegrationRegistry registry,
		PluginSetupHolds holds,
		IPluginSupervisor supervisor,
		IRemotePluginConnectionState connections,
		TimeProvider timeProvider)
	{
		_registry = registry;
		_holds = holds;
		_supervisor = supervisor;
		_connections = connections;
		_timeProvider = timeProvider;
	}

	public async Task<Guid?> HoldAsync(string integrationId, CancellationToken cancellationToken)
	{
		if (!_registry.TryGetOrigin(integrationId, out var origin)
			|| origin != IntegrationOrigin.Plugin
			|| !_registry.IsExplicitlyDisabled(integrationId))
		{
			return null;
		}

		var detached = Registered(integrationId);
		var holdId = _holds.Acquire(integrationId);
		try
		{
			if (!_connections.IsConnected(integrationId) && LaunchIsComing(integrationId))
			{
				await WaitForLiveRegistrationAsync(integrationId, detached, cancellationToken);
			}
		}
		catch
		{
			_holds.Release(integrationId, holdId);
			throw;
		}

		return holdId;
	}

	public void Renew(string integrationId, Guid holdId)
	{
		_holds.Renew(integrationId, holdId);
	}

	public void Release(string integrationId, Guid holdId)
	{
		_holds.Release(integrationId, holdId);
	}

	private bool LaunchIsComing(string pluginId)
	{
		var runtime = _supervisor.Snapshot()
			.FirstOrDefault(snapshot => string.Equals(snapshot.PluginId, pluginId, StringComparison.Ordinal));
		return runtime is { Managed: true, DesiredStarted: true, TakenOverByDevelopmentBuild: false }
			&& runtime.State != PluginRuntimeState.Failed;
	}

	// The socket attaches before the plugin declares its capabilities; the registrar swapping in a
	// new adapter is what marks the plugin as ready to answer a flow.
	private async Task WaitForLiveRegistrationAsync(
		string pluginId,
		IIntegration? detached,
		CancellationToken cancellationToken)
	{
		var deadline = _timeProvider.GetUtcNow() + _launchBudget;
		while (_timeProvider.GetUtcNow() < deadline)
		{
			if (_connections.IsConnected(pluginId) && !ReferenceEquals(Registered(pluginId), detached))
			{
				return;
			}

			await Task.Delay(_pollInterval, _timeProvider, cancellationToken);
		}
	}

	private IIntegration? Registered(string integrationId)
	{
		return _registry.Integrations
			.FirstOrDefault(integration => string.Equals(integration.Id, integrationId, StringComparison.Ordinal));
	}
}
