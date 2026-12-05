using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.Voicemod.Connections;
using MacroDeckHost.Integrations.Voicemod.Protocol;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.Voicemod.Actions;
using Errors = MacroDeckHost.Localization.AppStrings.Integrations.Voicemod.Errors;

namespace MacroDeckHost.Integrations.Voicemod.Actions;

internal static class VoicemodActions
{
	public const string SelectVoiceId = "select-voice";
	public const string RandomVoiceId = "random-voice";
	public const string PlaySoundId = "play-sound";
	public const string StopAllSoundsId = "stop-all-sounds";
	public const string VoiceParameter = "voice";
	public const string SoundParameter = "sound";
	public const string ModeParameter = "mode";

	public static readonly TimeSpan CatalogRefreshTimeout = TimeSpan.FromSeconds(2);

	public static IReadOnlyList<IActionDefinition> Create(Func<VoicemodConnection?> connection)
	{
		return
		[
			new SelectVoiceActionDefinition(connection),
			new RandomVoiceActionDefinition(connection),
			new VoicemodToggleActionDefinition(connection,
				VoicemodToggle.VoiceChanger,
				"voice-changer",
				ActionStrings.VoiceChanger.Name(),
				ActionStrings.VoiceChanger.Description(),
				ActionStrings.TurnOnOption(),
				ActionStrings.TurnOffOption(),
				ActionStates.OnOff),
			new VoicemodToggleActionDefinition(connection,
				VoicemodToggle.HearMyself,
				"hear-myself",
				ActionStrings.HearMyself.Name(),
				ActionStrings.HearMyself.Description(),
				ActionStrings.TurnOnOption(),
				ActionStrings.TurnOffOption(),
				ActionStates.OnOff),
			new VoicemodToggleActionDefinition(connection,
				VoicemodToggle.Background,
				"background-effects",
				ActionStrings.BackgroundEffects.Name(),
				ActionStrings.BackgroundEffects.Description(),
				ActionStrings.TurnOnOption(),
				ActionStrings.TurnOffOption(),
				ActionStates.OnOff),
			new VoicemodToggleActionDefinition(connection,
				VoicemodToggle.MicMuted,
				"mute-microphone",
				ActionStrings.MuteMicrophone.Name(),
				ActionStrings.MuteMicrophone.Description(),
				ActionStrings.MuteOption(),
				ActionStrings.UnmuteOption(),
				ActionStates.Mute),
			new PlaySoundActionDefinition(connection),
			new StopAllSoundsActionDefinition(connection)
		];
	}

	public static ActionResult NotConnected(VoicemodConnection? connection)
	{
		return connection is null
			? ActionResult.Failed(ActionErrorCodes.NotConfigured, Errors.NotSetUp())
			: ActionResult.Failed(ActionErrorCodes.NotConnected, Errors.NotConnected());
	}

	public static string? Text(object? value)
	{
		return value is string { Length: > 0 } text ? text : null;
	}

	public static DynamicOptionsResult Unavailable()
	{
		return new DynamicOptionsResult { Options = [], Error = Errors.NotConnected() };
	}
}
