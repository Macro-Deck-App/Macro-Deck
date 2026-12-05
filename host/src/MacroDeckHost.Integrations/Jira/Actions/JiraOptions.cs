using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.Jira.Protocol;

namespace MacroDeckHost.Integrations.Jira.Actions;

internal static class JiraOptions
{
	public static IReadOnlyList<ActionParameterOption> Projects(IReadOnlyList<JiraProject> projects)
	{
		return
		[
			.. projects.OrderBy(project => project.Name, StringComparer.CurrentCultureIgnoreCase)
				.Select(project => new ActionParameterOption
				{
					Value = project.Key,
					Label = $"{project.Name} ({project.Key})"
				})
		];
	}

	public static IReadOnlyList<ActionParameterOption> Named(IReadOnlyList<JiraNamedItem> items)
	{
		return [.. items.Select(item => new ActionParameterOption { Value = item.Id, Label = item.Name })];
	}
}
