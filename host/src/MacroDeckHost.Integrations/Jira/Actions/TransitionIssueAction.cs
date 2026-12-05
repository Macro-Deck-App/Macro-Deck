using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.Protocol;
using MacroDeckHost.Integrations.Jira.State;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Actions.TransitionIssue;
using Errors = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Errors;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Params;

namespace MacroDeckHost.Integrations.Jira.Actions;

internal sealed class TransitionIssueAction : JiraAction
{
	public const string ActionId = "transition-issue";

	public const string IssueKeyParameter = "issueKey";

	public const string TransitionParameter = "transition";

	public TransitionIssueAction(IJiraActionTarget target)
		: base(ActionId,
			ActionStrings.Name(),
			ActionStrings.Description(),
			target,
			[
				ActionParameter.Text(IssueKeyParameter,
					Params.IssueKey(),
					Params.IssueKeyDescription(),
					JiraWatchSettings.ExampleIssueKey,
					required: true),
				ActionParameter.DynamicChoice(TransitionParameter,
					Params.Transition(),
					Params.TransitionDescription(),
					required: true)
			])
	{
	}

	internal static JiraTransition? Match(IReadOnlyList<JiraTransition> transitions, string wanted)
	{
		return transitions.FirstOrDefault(transition
				=> string.Equals(transition.Name, wanted, StringComparison.OrdinalIgnoreCase))
			?? transitions.FirstOrDefault(transition
				=> string.Equals(transition.ToStatus, wanted, StringComparison.OrdinalIgnoreCase));
	}

	protected override async Task<IReadOnlyList<ActionParameterOption>> OptionsAsync(
		DynamicOptionsContext context,
		JiraActionSession session,
		CancellationToken cancellationToken)
	{
		var entered = Text(context.CurrentParameters.GetValueOrDefault(IssueKeyParameter));
		var key = JiraWatchSettings.NormalizeIssueKey(entered);
		if (context.ParameterName != TransitionParameter || key is null)
		{
			return [];
		}

		var transitions = await session.Client.GetTransitionsAsync(key, cancellationToken);
		return
		[
			.. transitions.Select(transition => new ActionParameterOption
			{
				Value = transition.Name,
				Label = transition.ToStatus is { } status
					&& !string.Equals(status, transition.Name, StringComparison.OrdinalIgnoreCase)
						? Params.TransitionOption(transition.Name, status)
						: transition.Name
			})
		];
	}

	protected override async Task<ActionResult> RunAsync(JiraActionSession session, ActionExecutionContext context)
	{
		var key = JiraWatchSettings.NormalizeIssueKey(Text(context.Parameters.GetValueOrDefault(IssueKeyParameter)));
		if (key is null)
		{
			return InvalidIssueKey();
		}

		if (Text(context.Parameters.GetValueOrDefault(TransitionParameter)) is not { } wanted)
		{
			return ActionResult.Failed(ActionErrorCodes.InvalidParameter, Errors.SelectTransition());
		}

		IReadOnlyList<JiraTransition> transitions;
		try
		{
			transitions = await session.Client.GetTransitionsAsync(key, context.CancellationToken);
		}
		catch (JiraException exception) when (exception.Failure == JiraFailure.NotFound)
		{
			return ActionResult.Failed(ActionErrorCodes.NotFound, Errors.IssueNotFound(key));
		}

		if (Match(transitions, wanted) is not { } transition)
		{
			return ActionResult.Failed(ActionErrorCodes.NotFound, Errors.TransitionNotFound(key, wanted));
		}

		await session.Client.TransitionAsync(key, transition.Id, context.CancellationToken);
		Target.Refresh(session.Snapshot.EntryId);
		return ActionResult.Success();
	}
}
