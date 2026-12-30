using MacroDeckHost.Application.Themes;
using Microsoft.Extensions.Hosting;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.BackgroundServices;

public class ThemeAssetCleanupBackgroundService : HostReadyBackgroundService
{
	private readonly IThemeCatalog _themes;
	private readonly ILogger _logger;

	public ThemeAssetCleanupBackgroundService(IHostApplicationLifetime lifetime, IThemeCatalog themes, ILogger logger)
		: base(lifetime)
	{
		_themes = themes;
		_logger = logger.ForContext<ThemeAssetCleanupBackgroundService>();
	}

	protected override Task ExecuteWhenReady(CancellationToken stoppingToken)
	{
		try
		{
			_themes.RemoveUnusedAssets();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "Unused theme assets could not be removed");
		}

		return Task.CompletedTask;
	}
}
