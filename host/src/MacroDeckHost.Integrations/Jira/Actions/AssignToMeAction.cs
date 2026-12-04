using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.Protocol;
using MacroDeckHost.Integrations.Jira.State;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Actions.AssignToMe;
using Errors = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Errors;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Params;

namespace MacroDeckHost.Integrations.Jira.Actions;

internal sealed class AssignToMeAction : JiraAction
{
	public const string ActionId = "assign-to-me";

	public const string IssueKeyParameter = "issueKey";

	public AssignToMeAction(IJiraActionTarget target)
		: base(ActionId,
			ActionStrings.Name(),
			ActionStrings.Description(),
			target,
			[
				ActionParameter.Text(IssueKeyParameter,
					Params.IssueKey(),
					Params.IssueKeyDescription(),
					JiraWatchSettings.ExampleIssueKey,
					required: true)
			])
	{
	}

	protected override async Task<ActionResult> RunAsync(JiraActionSession session, ActionExecutionContext context)
	{
		var key = JiraWatchSettings.NormalizeIssueKey(Text(context.Parameters.GetValueOrDefault(IssueKeyParameter)));
		if (key is null)
		{
			return InvalidIssueKey();
		}

		var accountId = session.Snapshot.AccountId
			?? (await session.Client.GetMyselfAsync(context.CancellationToken)).AccountId;

		try
		{
			await session.Client.AssignAsync(key, accountId, context.CancellationToken);
		}
		catch (JiraException exception) when (exception.Failure == JiraFailure.NotFound)
		{
			return ActionResult.Failed(ActionErrorCodes.NotFound, Errors.IssueNotFound(key));
		}

		Target.Refresh(session.Snapshot.EntryId);
		return ActionResult.Success();
	}
}
