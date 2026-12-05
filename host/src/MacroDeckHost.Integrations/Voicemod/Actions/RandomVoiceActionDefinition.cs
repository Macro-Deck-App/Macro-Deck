using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.Voicemod.Connections;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.Voicemod.Actions;

namespace MacroDeckHost.Integrations.Voicemod.Actions;

internal sealed class RandomVoiceActionDefinition(Func<VoicemodConnection?> connection) : IActionDefinition
{
	public const string AllVoices = "AllVoices";
	public const string FreeVoices = "FreeVoices";
	public const string FavoriteVoices = "FavoriteVoices";
	public const string CustomVoices = "CustomVoices";

	public string Id => VoicemodActions.RandomVoiceId;

	public LocalizedText Name => ActionStrings.RandomVoice.Name();

	public LocalizedText Description => ActionStrings.RandomVoice.Description();

	public IReadOnlyList<ActionParameter> Parameters { get; } =
	[
		ActionParameter.Choice(VoicemodActions.ModeParameter,
			[
				new ActionParameterOption { Value = AllVoices, Label = ActionStrings.RandomVoice.AllVoicesOption() },
				new ActionParameterOption { Value = FreeVoices, Label = ActionStrings.RandomVoice.FreeVoicesOption() },
				new ActionParameterOption
				{
					Value = FavoriteVoices,
					Label = ActionStrings.RandomVoice.FavoriteVoicesOption()
				},
				new ActionParameterOption
				{
					Value = CustomVoices,
					Label = ActionStrings.RandomVoice.CustomVoicesOption()
				}
			],
			ActionStrings.RandomVoice.ModeLabel(),
			ActionStrings.RandomVoice.ModeDescription(),
			AllVoices)
	];

	public IActionExecutor CreateExecutor()
	{
		return new Executor(connection);
	}

	private sealed class Executor(Func<VoicemodConnection?> connection) : IActionExecutor
	{
		public async Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
		{
			var requested = context.Parameters.GetValueOrDefault(VoicemodActions.ModeParameter);
			var mode = VoicemodActions.Text(requested) switch
			{
				FreeVoices => FreeVoices,
				FavoriteVoices => FavoriteVoices,
				CustomVoices => CustomVoices,
				_ => AllVoices
			};

			var current = connection();
			return current is not null
				&& await current.SelectRandomVoiceAsync(mode, context.CancellationToken).ConfigureAwait(false)
					? ActionResult.Success()
					: VoicemodActions.NotConnected(current);
		}
	}
}
