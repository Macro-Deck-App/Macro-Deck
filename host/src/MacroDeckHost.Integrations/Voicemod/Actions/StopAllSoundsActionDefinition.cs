using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.Voicemod.Connections;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.Voicemod.Actions;

namespace MacroDeckHost.Integrations.Voicemod.Actions;

internal sealed class StopAllSoundsActionDefinition(Func<VoicemodConnection?> connection) : IActionDefinition
{
	public string Id => VoicemodActions.StopAllSoundsId;

	public LocalizedText Name => ActionStrings.StopAllSounds.Name();

	public LocalizedText Description => ActionStrings.StopAllSounds.Description();

	public IReadOnlyList<ActionParameter> Parameters => [];

	public IActionExecutor CreateExecutor()
	{
		return new Executor(connection);
	}

	private sealed class Executor(Func<VoicemodConnection?> connection) : IActionExecutor
	{
		public async Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
		{
			var current = connection();
			return current is not null
				&& await current.StopAllSoundsAsync(context.CancellationToken).ConfigureAwait(false)
					? ActionResult.Success()
					: VoicemodActions.NotConnected(current);
		}
	}
}
