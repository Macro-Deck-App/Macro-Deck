using MacroDeckHost.Application.Layouts;
using Microsoft.Extensions.Hosting;

namespace MacroDeckHost.Infrastructure.BackgroundServices;

/// <summary>Populates <see cref="DeviceLayoutConstraintTracker" /> once at startup (issue #384), so it
/// is not empty until the first device event arrives.</summary>
public sealed class DeviceLayoutConstraintWarmupBackgroundService : HostReadyBackgroundService
{
	private readonly DeviceLayoutConstraintRefresher _refresher;

	public DeviceLayoutConstraintWarmupBackgroundService(
		IHostApplicationLifetime lifetime,
		DeviceLayoutConstraintRefresher refresher)
		: base(lifetime)
	{
		_refresher = refresher;
	}

	protected override Task ExecuteWhenReady(CancellationToken stoppingToken)
	{
		return _refresher.RefreshAsync(stoppingToken);
	}
}
