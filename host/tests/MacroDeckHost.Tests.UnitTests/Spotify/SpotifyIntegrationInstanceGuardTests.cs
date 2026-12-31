using MacroDeckHost.Integrations.Spotify;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.MusicPlayer.Actions;

namespace MacroDeckHost.Tests.UnitTests.Spotify;

[TestFixture]
internal sealed class SpotifyIntegrationInstanceGuardTests
{
	[Test]
	public async Task ReadAsync_WithoutInstances_ReportsDisconnectedInsteadOfThrowing()
	{
		var integration = new SpotifyIntegration();

		await Assert.MultipleAsync(async () =>
		{
			foreach (var variable in integration.Variables)
			{
				await Assert.DoesNotThrowAsync(async ()
						=> await integration.ReadAsync(variable.ResolvedId!, CancellationToken.None),
					$"reading '{variable.Name}' must not throw while Spotify has no instances");
			}
		});
	}

	[Test]
	public async Task ReadAsync_WithoutInstances_ReportsNotConnected()
	{
		var integration = new SpotifyIntegration();

		var isConnected = (await integration.ReadAsync("spotify-is-connected", CancellationToken.None)).Value;

		Assert.That(isConnected, Is.False);
	}

	[Test]
	public async Task Actions_WithoutInstances_NoOpInsteadOfThrowing()
	{
		var integration = new SpotifyIntegration();
		var context = new ActionExecutionContext
		{
			Parameters = new Dictionary<string, object>
			{
				[MusicPlayerActions.InstanceParameterName] = "some-entry-id"
			}
		};

		await Assert.MultipleAsync(async () =>
		{
			foreach (var action in integration.Actions)
			{
				await Assert.DoesNotThrowAsync(() => action.CreateExecutor().ExecuteAsync(context),
					$"executing '{action.Id}' must not throw while Spotify has no instances");
			}
		});
	}
}
