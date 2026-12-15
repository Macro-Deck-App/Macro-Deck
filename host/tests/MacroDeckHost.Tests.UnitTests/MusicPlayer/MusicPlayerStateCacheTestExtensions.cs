using MacroDeckHost.Application.MusicPlayer;
using MacroDeckHost.Application.Ui.Transport.Messages.MusicPlayer;

namespace MacroDeckHost.Tests.UnitTests.MusicPlayer;

internal static class MusicPlayerStateCacheTestExtensions
{
	public static void Record(
		this IMusicPlayerStateCache cache,
		string instanceId,
		MusicPlayerStatePayload payload)
	{
		cache.Record([(instanceId, payload)]);
	}
}
