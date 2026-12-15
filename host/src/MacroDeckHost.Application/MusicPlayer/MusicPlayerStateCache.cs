using System.Collections.Concurrent;
using MacroDeckHost.Application.Ui.Transport.Messages.MusicPlayer;

namespace MacroDeckHost.Application.MusicPlayer;

public sealed class MusicPlayerStateCache : IMusicPlayerStateCache
{
	private readonly ConcurrentDictionary<string, MusicPlayerStatePayload> _states =
		new(StringComparer.Ordinal);

	// Written only by the broadcast tick; readers are widget sessions on other threads, for which an
	// atomic reference write is enough.
	private string? _activeInstanceId;

	public MusicPlayerStatePayload? GetState(string instanceId)
	{
		return _states.GetValueOrDefault(instanceId);
	}

	public IReadOnlyList<MusicPlayerStatePayload> GetAll()
	{
		return _states.Values.ToList();
	}

	public string? ActiveInstanceId => _activeInstanceId;

	public void Record(IReadOnlyList<(string InstanceId, MusicPlayerStatePayload Payload)> poll)
	{
		var active = _activeInstanceId;
		foreach (var (instanceId, payload) in poll)
		{
			_states.TryGetValue(instanceId, out var previous);
			_states[instanceId] = payload;

			if (ClaimsFocus(previous, payload, active))
			{
				active = instanceId;
			}
		}

		// Only after the whole poll is stored: players that stop together must not hand focus to each other.
		_activeInstanceId = HandOff(active);
	}

	public void Forget(IReadOnlySet<string> keep)
	{
		foreach (var instanceId in _states.Keys.Where(id => !keep.Contains(id)))
		{
			_states.TryRemove(instanceId, out _);
		}

		_activeInstanceId = HandOff(_activeInstanceId);
	}

	private string? HandOff(string? active)
	{
		if (active is null || IsPlaying(active))
		{
			return active;
		}

		return _states.Keys.FirstOrDefault(IsPlaying) ?? (GetState(active) is { IsConnected: true } ? active : null);
	}

	private bool IsPlaying(string instanceId)
	{
		return GetState(instanceId) is { IsConnected: true, IsPlaying: true };
	}

	private bool ClaimsFocus(
		MusicPlayerStatePayload? previous,
		MusicPlayerStatePayload current,
		string? active)
	{
		if (current is not { IsConnected: true, IsPlaying: true })
		{
			return false;
		}

		if (previous is null)
		{
			return active is null || !IsPlaying(active);
		}

		if (!previous.IsPlaying)
		{
			return true;
		}

		return !string.IsNullOrEmpty(current.TrackName)
			&& !string.Equals(previous.TrackName, current.TrackName, StringComparison.Ordinal);
	}
}
