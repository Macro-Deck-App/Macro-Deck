using MacroDeckHost.Integrations.Voicemod.Protocol;

namespace MacroDeckHost.Integrations.Voicemod.State;

internal sealed record VoicemodVoice(string Id, string Name);

internal sealed record VoicemodIcon(string Version, string MediaType, byte[] Data);

internal sealed record VoicemodSound(string Id, string Name, VoicemodIcon? Icon);

internal sealed record VoicemodState
{
	public static VoicemodState Disconnected { get; } = new();

	public bool IsConnected { get; init; }

	public IReadOnlyList<VoicemodVoice> Voices { get; init; } = [];

	public string? CurrentVoiceId { get; init; }

	public IReadOnlyList<VoicemodSound> Sounds { get; init; } = [];

	public bool? VoiceChanger { get; init; }

	public bool? HearMyself { get; init; }

	public bool? Background { get; init; }

	public bool? MicMuted { get; init; }

	public VoicemodVoice? CurrentVoice => Voices.FirstOrDefault(voice
		=> string.Equals(voice.Id, CurrentVoiceId, StringComparison.Ordinal));

	public bool? Get(VoicemodToggle toggle)
	{
		return toggle switch
		{
			VoicemodToggle.VoiceChanger => VoiceChanger,
			VoicemodToggle.HearMyself => HearMyself,
			VoicemodToggle.Background => Background,
			VoicemodToggle.MicMuted => MicMuted,
			_ => null
		};
	}

	public VoicemodState With(VoicemodToggle toggle, bool? value)
	{
		return toggle switch
		{
			VoicemodToggle.VoiceChanger => this with { VoiceChanger = value },
			VoicemodToggle.HearMyself => this with { HearMyself = value },
			VoicemodToggle.Background => this with { Background = value },
			VoicemodToggle.MicMuted => this with { MicMuted = value },
			_ => this
		};
	}

	public VoicemodSound? FindSound(string? id)
	{
		return string.IsNullOrEmpty(id)
			? null
			: Sounds.FirstOrDefault(sound => string.Equals(sound.Id, id, StringComparison.Ordinal));
	}

	public VoicemodVoice? FindVoice(string? id)
	{
		return string.IsNullOrEmpty(id)
			? null
			: Voices.FirstOrDefault(voice => string.Equals(voice.Id, id, StringComparison.Ordinal));
	}
}
