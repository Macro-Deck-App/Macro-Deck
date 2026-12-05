namespace MacroDeckHost.Integrations.Jira.Widgets;

public static class JiraWidgetType
{
	public const string OwnerId = "app.macro-deck.jira";

	public const string LocalId = "jira";

	public const string QualifiedId = OwnerId + "::" + LocalId;

	public const string InstanceKey = "instance";

	public const string DisplayNameKey = "displayName";

	public const string ViewKey = "view";

	public const string QueryKey = "query";

	public const string JqlKey = "jql";

	public const string IssueKeyKey = "issueKey";

	public const string BoardKey = "board";

	public const string BackgroundColorKey = "backgroundColor";

	public const string AssignedView = "assigned";

	public const string QueryView = "query";

	public const string SprintView = "sprint";

	public const string IssueView = "issue";

	public static IReadOnlyList<string> Views { get; } = [AssignedView, QueryView, SprintView, IssueView];
}
