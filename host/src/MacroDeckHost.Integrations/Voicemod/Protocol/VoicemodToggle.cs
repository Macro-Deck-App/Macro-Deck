namespace MacroDeckHost.Integrations.Voicemod.Protocol;

internal enum VoicemodToggle
{
	VoiceChanger,
	HearMyself,
	Background,
	MicMuted
}

internal sealed record VoicemodToggleProtocol(
	VoicemodToggle Toggle,
	string ToggleAction,
	string StatusAction,
	IReadOnlyList<string> ValueTypes,
	IReadOnlyList<string> EnabledEvents,
	IReadOnlyList<string> DisabledEvents)
{
	// A status getter answers under the toggle's own action type, and Voicemod renamed several of them.
	public static IReadOnlyList<VoicemodToggleProtocol> All { get; } =
	[
		new(VoicemodToggle.VoiceChanger,
			"toggleVoiceChanger",
			"getVoiceChangerStatus",
			["toggleVoiceChanger"],
			["voiceChangerEnabledEvent"],
			["voiceChangerDisabledEvent"]),
		new(VoicemodToggle.HearMyself,
			"toggleHearMyVoice",
			"getHearMyselfStatus",
			["toggleHearMyVoice"],
			["hearMySelfEnabledEvent"],
			["hearMySelfDisabledEvent"]),
		new(VoicemodToggle.Background,
			"toggleBackground",
			"getBackgroundEffectStatus",
			["toggleBackground"],
			["backgroundEffectsEnabledEvent"],
			["backgroundEffectsDisabledEvent"]),
		new(VoicemodToggle.MicMuted,
			"toggleMuteMic",
			"getMuteMicStatus",
			["toggleMuteMic", "toggleMute"],
			["muteMicrophoneEnabledEvent"],
			["muteMicrophoneDisabledEvent"])
	];

	public static VoicemodToggleProtocol For(VoicemodToggle toggle)
	{
		return All.First(protocol => protocol.Toggle == toggle);
	}
}
