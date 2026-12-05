using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.Voicemod.Connections;
using MacroDeckHost.Integrations.Voicemod.Protocol;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.Voicemod.Actions;
using Errors = MacroDeckHost.Localization.AppStrings.Integrations.Voicemod.Errors;

namespace MacroDeckHost.Integrations.Voicemod.Actions;

internal sealed class VoicemodToggleActionDefinition : IActionDefinition, IStateProviderActionDefinition
{
	public const string ToggleMode = "toggle";
	public const string OnMode = "on";
	public const string OffMode = "off";

	private readonly Func<VoicemodConnection?> _connection;
	private readonly VoicemodToggle _toggle;
	private readonly IReadOnlyList<ActionStateDefinition> _states;

	public VoicemodToggleActionDefinition(
		Func<VoicemodConnection?> connection,
		VoicemodToggle toggle,
		string id,
		LocalizedText name,
		LocalizedText description,
		LocalizedText onLabel,
		LocalizedText offLabel,
		IReadOnlyList<ActionStateDefinition> states)
	{
		_connection = connection;
		_toggle = toggle;
		_states = states;
		Id = id;
		Name = name;
		Description = description;
		Parameters =
		[
			ActionParameter.Choice(VoicemodActions.ModeParameter,
				[
					new ActionParameterOption { Value = ToggleMode, Label = ActionStrings.ToggleOption() },
					new ActionParameterOption { Value = OnMode, Label = onLabel },
					new ActionParameterOption { Value = OffMode, Label = offLabel }
				],
				ActionStrings.ModeLabel(),
				defaultValue: ToggleMode)
		];
	}

	public string Id { get; }

	public LocalizedText Name { get; }

	public LocalizedText Description { get; }

	public IReadOnlyList<ActionParameter> Parameters { get; }

	public IActionExecutor CreateExecutor()
	{
		return new Executor(_connection, _toggle);
	}

	public Task<ActionStateSnapshot?> GetActionStateAsync(
		IReadOnlyDictionary<string, object?> parameters,
		CancellationToken cancellationToken)
	{
		var state = _connection()?.State;
		var active = state is { IsConnected: true } ? state.Get(_toggle) : null;
		return Task.FromResult<ActionStateSnapshot?>(ActionStates.Snapshot(_states, active));
	}

	private sealed class Executor(Func<VoicemodConnection?> connection, VoicemodToggle toggle) : IActionExecutor
	{
		public async Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
		{
			var mode = context.Parameters.GetValueOrDefault(VoicemodActions.ModeParameter);
			bool? target = VoicemodActions.Text(mode) switch
			{
				OnMode => true,
				OffMode => false,
				_ => null
			};

			var current = connection();
			if (current is null)
			{
				return VoicemodActions.NotConnected(current);
			}

			return await current.SetToggleAsync(toggle, target, context.CancellationToken).ConfigureAwait(false) switch
			{
				VoicemodToggleOutcome.Done => ActionResult.Success(),
				VoicemodToggleOutcome.StateUnknown => ActionResult.Failed(ActionErrorCodes.Unavailable,
					Errors.StateUnknown()),
				_ => VoicemodActions.NotConnected(current)
			};
		}
	}
}
