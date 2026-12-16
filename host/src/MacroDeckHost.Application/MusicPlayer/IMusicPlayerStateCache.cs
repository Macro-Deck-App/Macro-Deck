using MacroDeckHost.Application.Ui.Transport.Messages.MusicPlayer;

namespace MacroDeckHost.Application.MusicPlayer;

public interface IMusicPlayerStateCache
{
	MusicPlayerStatePayload? GetState(string instanceId);

	IReadOnlyList<MusicPlayerStatePayload> GetAll();

	string? ActiveInstanceId { get; }

	void Record(IReadOnlyList<(string InstanceId, MusicPlayerStatePayload Payload)> poll);

	void Forget(IReadOnlySet<string> keep);
}
