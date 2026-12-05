using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.Voicemod.Connections;
using MacroDeckHost.Integrations.Voicemod.State;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.Voicemod.Actions;
using Errors = MacroDeckHost.Localization.AppStrings.Integrations.Voicemod.Errors;

namespace MacroDeckHost.Integrations.Voicemod.Actions;

internal sealed class PlaySoundActionDefinition(Func<VoicemodConnection?> connection)
	: IDynamicOptionsActionDefinition, IStateProviderActionDefinition, IIconProviderActionDefinition
{
	public string Id => VoicemodActions.PlaySoundId;

	public LocalizedText Name => ActionStrings.PlaySound.Name();

	public LocalizedText Description => ActionStrings.PlaySound.Description();

	public IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		ActionParameter.DynamicChoice(VoicemodActions.SoundParameter,
			ActionStrings.PlaySound.SoundLabel(),
			ActionStrings.PlaySound.SoundDescription(),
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
				.. state.Sounds
					.Where(sound => string.IsNullOrEmpty(filter)
						|| sound.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)
						|| sound.Soundboard.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
					.Select(sound => new ActionParameterOption { Value = sound.Id, Label = Label(sound) })
			],
			CacheSeconds = 0
		};
	}

	public Task<ActionStateSnapshot?> GetActionStateAsync(
		IReadOnlyDictionary<string, object?> parameters,
		CancellationToken cancellationToken)
	{
		if (Resolve(parameters) is not { } sound)
		{
			return Task.FromResult<ActionStateSnapshot?>(null);
		}

		var id = VoicemodStateIds.For("sound", sound.Id);
		return Task.FromResult<ActionStateSnapshot?>(
			new ActionStateSnapshot([new ActionStateDefinition(id, sound.Name)], id));
	}

	public Task<ActionIconSnapshot?> GetActionIconAsync(
		IReadOnlyDictionary<string, object?> parameters,
		CancellationToken cancellationToken)
	{
		var icon = Resolve(parameters) is { } sound ? connection()?.TryGetIcon(sound) : null;
		return Task.FromResult(icon is null
			? null
			: new ActionIconSnapshot { Version = icon.Version, MediaType = icon.MediaType });
	}

	public Task<ActionIconContent?> GetActionIconContentAsync(
		IReadOnlyDictionary<string, object?> parameters,
		string version,
		CancellationToken cancellationToken)
	{
		var icon = Resolve(parameters) is { } sound ? connection()?.TryGetIcon(sound) : null;
		return Task.FromResult(icon is not null && icon.Version == version
			? new ActionIconContent(icon.Data, icon.MediaType)
			: null);
	}

	private static string Label(VoicemodSound sound)
	{
		return string.IsNullOrEmpty(sound.Soundboard) ? sound.Name : $"{sound.Soundboard} / {sound.Name}";
	}

	private VoicemodSound? Resolve(IReadOnlyDictionary<string, object?> parameters)
	{
		var state = connection()?.State;
		var soundId = VoicemodActions.Text(parameters.GetValueOrDefault(VoicemodActions.SoundParameter));
		return state is { IsConnected: true } ? state.FindSound(soundId) : null;
	}

	private sealed class Executor(Func<VoicemodConnection?> connection) : IActionExecutor
	{
		public async Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
		{
			var sound = context.Parameters.GetValueOrDefault(VoicemodActions.SoundParameter);
			if (VoicemodActions.Text(sound) is not { } soundId)
			{
				return ActionResult.Failed(ActionErrorCodes.InvalidParameter, Errors.SoundRequired());
			}

			var current = connection();
			return current is not null
				&& await current.PlaySoundAsync(soundId, context.CancellationToken).ConfigureAwait(false)
					? ActionResult.Success()
					: VoicemodActions.NotConnected(current);
		}
	}
}
