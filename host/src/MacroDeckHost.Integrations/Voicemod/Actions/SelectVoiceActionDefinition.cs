using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.Voicemod.Connections;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.Voicemod.Actions;
using Errors = MacroDeckHost.Localization.AppStrings.Integrations.Voicemod.Errors;

namespace MacroDeckHost.Integrations.Voicemod.Actions;

internal sealed class SelectVoiceActionDefinition(Func<VoicemodConnection?> connection)
	: IDynamicOptionsActionDefinition, IStateProviderActionDefinition
{
	public string Id => VoicemodActions.SelectVoiceId;

	public LocalizedText Name => ActionStrings.SelectVoice.Name();

	public LocalizedText Description => ActionStrings.SelectVoice.Description();

	public IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		ActionParameter.DynamicChoice(VoicemodActions.VoiceParameter,
			ActionStrings.SelectVoice.VoiceLabel(),
			ActionStrings.SelectVoice.VoiceDescription(),
			required: true)
	];

	public IActionExecutor CreateExecutor()
	{
		return new Executor(connection);
	}

	public async Task<DynamicOptionsResult> GetDynamicOptionsAsync(
		DynamicOptionsContext context,
		CancellationToken cancellationToken)
	{
		if (connection() is not { IsConnected: true } current)
		{
			return VoicemodActions.Unavailable();
		}

		var state = await current.RefreshCatalogAsync(VoicemodActions.CatalogRefreshTimeout, cancellationToken)
			.ConfigureAwait(false);
		var filter = context.Filter?.Trim();
		return new DynamicOptionsResult
		{
			Options =
			[
				.. state.Voices
					.Where(voice => string.IsNullOrEmpty(filter)
						|| voice.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
					.OrderBy(voice => voice.Name, StringComparer.CurrentCultureIgnoreCase)
					.Select(voice => new ActionParameterOption { Value = voice.Id, Label = voice.Name })
			],
			CacheSeconds = 0
		};
	}

	public Task<ActionStateSnapshot?> GetActionStateAsync(
		IReadOnlyDictionary<string, object?> parameters,
		CancellationToken cancellationToken)
	{
		var state = connection()?.State;
		var voiceId = VoicemodActions.Text(parameters.GetValueOrDefault(VoicemodActions.VoiceParameter));
		var voice = state is { IsConnected: true } ? state.FindVoice(voiceId) : null;
		if (voice is null)
		{
			return Task.FromResult<ActionStateSnapshot?>(null);
		}

		var states = ActionStates.Pair(VoicemodStateIds.For("inactive", voice.Id),
			voice.Name,
			VoicemodStateIds.For("active", voice.Id),
			voice.Name);
		var active = string.Equals(state!.CurrentVoiceId, voice.Id, StringComparison.Ordinal);
		return Task.FromResult<ActionStateSnapshot?>(ActionStates.Snapshot(states, active));
	}

	private sealed class Executor(Func<VoicemodConnection?> connection) : IActionExecutor
	{
		public async Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
		{
			var voice = context.Parameters.GetValueOrDefault(VoicemodActions.VoiceParameter);
			if (VoicemodActions.Text(voice) is not { } voiceId)
			{
				return ActionResult.Failed(ActionErrorCodes.InvalidParameter, Errors.VoiceRequired());
			}

			var current = connection();
			return current is not null
				&& await current.LoadVoiceAsync(voiceId, context.CancellationToken).ConfigureAwait(false)
					? ActionResult.Success()
					: VoicemodActions.NotConnected(current);
		}
	}
}
