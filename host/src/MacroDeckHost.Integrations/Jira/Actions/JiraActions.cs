using MacroDeck.Sdk.Actions;

namespace MacroDeckHost.Integrations.Jira.Actions;

internal static class JiraActions
{
	public static IReadOnlyList<IActionDefinition> Create(IJiraActionTarget target)
	{
		return
		[
			new OpenInBrowserAction(target),
			new CreateIssueAction(target),
			new TransitionIssueAction(target),
			new AssignToMeAction(target)
		];
	}
}
