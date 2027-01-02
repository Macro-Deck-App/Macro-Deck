using MacroDeckHost.Application.Store.Installation;
using MacroDeckHost.Application.Themes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.BackgroundServices;

public class ThemeAssetCleanupBackgroundService : HostReadyBackgroundService
{
	private readonly IThemeCatalog _themes;
	private readonly IStoreInstallationReconciler _reconciler;
	private readonly IServiceScopeFactory _scopes;
	private readonly ILogger _logger;

	public ThemeAssetCleanupBackgroundService(
		IHostApplicationLifetime lifetime,
		IThemeCatalog themes,
		IStoreInstallationReconciler reconciler,
		IServiceScopeFactory scopes,
		ILogger logger)
		: base(lifetime)
	{
		_themes = themes;
		_reconciler = reconciler;
		_scopes = scopes;
		_logger = logger.ForContext<ThemeAssetCleanupBackgroundService>();
	}

	protected override Task ExecuteWhenReady(CancellationToken stoppingToken)
	{
		try
		{
			_reconciler.PruneOrphanedThemeRecords();
			using var scope = _scopes.CreateScope();
			if (scope.ServiceProvider.GetRequiredService<IThemeAssetHolders>().HeldAssets() is { } held)
			{
				_themes.RemoveUnusedAssets(held);
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "Unused theme assets could not be removed");
		}

		return Task.CompletedTask;
	}
}
