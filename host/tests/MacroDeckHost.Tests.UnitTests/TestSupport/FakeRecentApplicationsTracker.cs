using MacroDeckHost.Application.Deck;

namespace MacroDeckHost.Tests.UnitTests.TestSupport;

internal sealed class FakeRecentApplicationsTracker : IRecentApplicationsTracker
{
	public List<RecentApplication> Recent { get; } = [];

	public Task RecordAsync(FocusedApplication application, CancellationToken cancellationToken = default)
	{
		Recent.Insert(0,
			new RecentApplication(application.ProcessName, application.ExecutablePath, application.BundleId));
		return Task.CompletedTask;
	}

	public Task<IReadOnlyList<RecentApplication>> GetAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IReadOnlyList<RecentApplication>>([.. Recent]);
	}
}
