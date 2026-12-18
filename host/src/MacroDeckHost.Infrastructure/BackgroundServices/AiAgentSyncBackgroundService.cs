using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Application.Services;
using Microsoft.Extensions.Hosting;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.BackgroundServices;

public sealed class AiAgentSyncBackgroundService : HostReadyBackgroundService
{
	public static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(5);

	private readonly IAiAgentHub _hub;
	private readonly IIntegrationRegistry _integrations;
	private readonly ILogger _logger;
	private readonly StartupReadiness _readiness;
	private readonly IAiAgentRegistry _registry;
	private readonly IPluginSessionRegistry _sessions;
	private readonly TimeProvider _time;

	public AiAgentSyncBackgroundService(
		IHostApplicationLifetime lifetime,
		IAiAgentHub hub,
		IAiAgentRegistry registry,
		IIntegrationRegistry integrations,
		IPluginSessionRegistry sessions,
		StartupReadiness readiness,
		TimeProvider time,
		ILogger logger)
		: base(lifetime)
	{
		_hub = hub;
		_registry = registry;
		_integrations = integrations;
		_sessions = sessions;
		_readiness = readiness;
		_time = time;
		_logger = logger.ForContext<AiAgentSyncBackgroundService>();
	}

	protected override async Task ExecuteWhenReady(CancellationToken stoppingToken)
	{
		_integrations.AvailabilityChanged += OnAvailabilityChanged;
		_sessions.SessionEnded += OnSessionEnded;
		try
		{
			await _readiness.WhenReady.WaitAsync(stoppingToken);

			while (!stoppingToken.IsCancellationRequested)
			{
				try
				{
					_registry.ReconcileSubscriptions();
					_ = _hub.RefreshAllAsync();
				}
				catch (Exception exception) when (exception is not OutOfMemoryException)
				{
					_logger.Error(exception, "Polling the AI agent providers failed");
				}

				await Task.Delay(PollInterval, _time, stoppingToken);
			}
		}
		catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
		{
		}
		finally
		{
			_integrations.AvailabilityChanged -= OnAvailabilityChanged;
			_sessions.SessionEnded -= OnSessionEnded;
		}
	}

	private void OnAvailabilityChanged(object? sender, IntegrationAvailabilityChangedEventArgs e)
	{
		Guard(e.IntegrationId,
			() =>
			{
				_registry.ReconcileSubscriptions();

				if (!e.IsAvailable)
				{
					_hub.Withdraw(e.IntegrationId);
				}
				else if (_registry.Find(e.IntegrationId) is not null)
				{
					_ = _hub.RefreshAsync(e.IntegrationId);
				}
			});
	}

	// A late end of an old session must not blank a plugin that is already connected again, so what it
	// withdraws is read again when a newer session is there.
	private void OnSessionEnded(object? sender, PluginSessionEndedEventArgs e)
	{
		Guard(e.PluginId,
			() =>
			{
				if (_registry.Find(e.PluginId) is null)
				{
					return;
				}

				_hub.Withdraw(e.PluginId);

				if (_sessions.Snapshot()
					.Any(session => session.PluginId == e.PluginId
						&& session.SessionId != e.SessionId
						&& session.State == PluginSessionState.Connected))
				{
					_ = _hub.RefreshAsync(e.PluginId);
				}
			});
	}

	private void Guard(string integrationId, Action action)
	{
		try
		{
			action();
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.Error(exception, "Updating the AI agent data of {IntegrationId} failed", integrationId);
		}
	}
}
