using MacroDeckHost.Infrastructure.Accounts;
using Microsoft.Extensions.Hosting;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.BackgroundServices;

public sealed class AccountSessionBackgroundService : HostReadyBackgroundService
{
	// The refresh token's idle lifetime slides on every use, so an installation that never asks for a token
	// still has to touch the endpoint often enough to keep the authorization alive.
	private static readonly TimeSpan _keepAliveInterval = TimeSpan.FromHours(24);

	private readonly AccountSessionService _sessionService;
	private readonly TimeProvider _timeProvider;
	private readonly ILogger _logger;

	public AccountSessionBackgroundService(
		IHostApplicationLifetime lifetime,
		AccountSessionService sessionService,
		TimeProvider timeProvider,
		ILogger logger)
		: base(lifetime)
	{
		_sessionService = sessionService;
		_timeProvider = timeProvider;
		_logger = logger.ForContext<AccountSessionBackgroundService>();
	}

	public override async Task StopAsync(CancellationToken cancellationToken)
	{
		await base.StopAsync(cancellationToken);
		await _sessionService.CompleteAsync();
	}

	protected override async Task ExecuteWhenReady(CancellationToken stoppingToken)
	{
		try
		{
			await _sessionService.Initialize(stoppingToken);

			while (!stoppingToken.IsCancellationRequested)
			{
				await Task.Delay(_keepAliveInterval, _timeProvider, stoppingToken);
				await _sessionService.KeepAlive(stoppingToken);
			}
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex)
		{
			_logger.Error(ex, "The Macro Deck account session service stopped unexpectedly");
		}
	}
}
