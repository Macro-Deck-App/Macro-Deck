using MacroDeck.Localization;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.Voicemod.Protocol;
using MacroDeckHost.Integrations.Voicemod.State;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.Voicemod.Actions;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.Voicemod.Variables;

namespace MacroDeckHost.Integrations.Voicemod.Variables;

internal static class VoicemodVariables
{
	public const string IsConnected = "voicemod_is_connected";
	public const string CurrentVoice = "voicemod_current_voice";
	public const string VoiceChanger = "voicemod_voice_changer";
	public const string HearMyself = "voicemod_hear_myself";
	public const string Background = "voicemod_background_effects";
	public const string MicMuted = "voicemod_microphone_muted";

	private static readonly TimeSpan _refreshInterval = TimeSpan.FromSeconds(5);

	public static IReadOnlyList<VariableDefinition> All { get; } =
	[
		Define(IsConnected, VariableType.Boolean, MacroDeckStrings.Connection.Connected()),
		Define(CurrentVoice, VariableType.Text, Strings.CurrentVoice()),
		Define(VoiceChanger, VariableType.Boolean, ActionStrings.VoiceChanger.Name()),
		Define(HearMyself, VariableType.Boolean, ActionStrings.HearMyself.Name()),
		Define(Background, VariableType.Boolean, ActionStrings.BackgroundEffects.Name()),
		Define(MicMuted, VariableType.Boolean, Strings.MicrophoneMuted())
	];

	public static VariableReading Read(string localId, VoicemodState state)
	{
		var name = localId.Replace('-', '_');
		if (name == IsConnected)
		{
			return VariableReading.Of(state.IsConnected);
		}

		if (!state.IsConnected)
		{
			return VariableReading.Unavailable;
		}

		return name switch
		{
			CurrentVoice => VariableReading.Of(state.CurrentVoice?.Name ?? state.CurrentVoiceId),
			VoiceChanger => Toggle(state, VoicemodToggle.VoiceChanger),
			HearMyself => Toggle(state, VoicemodToggle.HearMyself),
			Background => Toggle(state, VoicemodToggle.Background),
			MicMuted => Toggle(state, VoicemodToggle.MicMuted),
			_ => VariableReading.Unavailable
		};
	}

	private static VariableReading Toggle(VoicemodState state, VoicemodToggle toggle)
	{
		return state.Get(toggle) is { } value ? VariableReading.Of(value) : VariableReading.Unavailable;
	}

	private static VariableDefinition Define(string name, VariableType type, LocalizedText displayName)
	{
		return VariableDefinition.Eager(name, type, refreshInterval: _refreshInterval) with
		{
			DisplayName = displayName
		};
	}
}
