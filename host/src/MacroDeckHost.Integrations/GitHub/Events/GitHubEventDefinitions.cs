using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Events;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Events.Params;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Events;

namespace MacroDeckHost.Integrations.GitHub.Events;

// Event ids, payload names and option values are bound in users' triggers, so the spellings are frozen.
internal static class GitHubEventIds
{
	public const string NewIssue = "new-issue";

	public const string IssueAssigned = "issue-assigned";

	public const string IssueClosed = "issue-closed";

	public const string NewPullRequest = "new-pull-request";

	public const string ReviewRequested = "review-requested";

	public const string PullRequestMerged = "pull-request-merged";

	public const string WorkflowStarted = "workflow-started";

	public const string WorkflowCompleted = "workflow-completed";

	public const string WorkflowFailed = "workflow-failed";

	public const string NewNotification = "new-notification";

	public const string NewRelease = "new-release";

	public const string DeploymentStatusChanged = "deployment-status-changed";

	public const string NewSecurityAlert = "new-security-alert";

	public const string StatusChanged = "github-status-changed";
}

internal static class GitHubEventPayload
{
	public const string Account = "account";

	public const string AccountLogin = "accountLogin";

	public const string Repository = "repository";

	public const string Number = "number";

	public const string Title = "title";

	public const string Url = "url";

	public const string Author = "author";

	public const string Actor = "actor";

	public const string Assignee = "assignee";

	public const string Time = "time";

	public const string Head = "head";

	public const string Base = "base";

	public const string Workflow = "workflow";

	public const string WorkflowName = "workflowName";

	public const string RunId = "runId";

	public const string RunNumber = "runNumber";

	public const string Attempt = "attempt";

	public const string Branch = "branch";

	public const string Trigger = "trigger";

	public const string Status = "status";

	public const string Conclusion = "conclusion";

	public const string ThreadId = "threadId";

	public const string Type = "type";

	public const string Reason = "reason";

	public const string Tag = "tag";

	public const string Name = "name";

	public const string ReleaseType = "releaseType";

	public const string Environment = "environment";

	public const string State = "state";

	public const string PreviousState = "previousState";

	public const string Description = "description";

	public const string Ref = "ref";

	public const string Sha = "sha";

	public const string Tool = "tool";

	public const string Severity = "severity";

	public const string Summary = "summary";

	public const string Package = "package";

	public const string Kind = "kind";

	public const string PreviousStatus = "previousStatus";

	public const string Impact = "impact";

	public const string Indicator = "indicator";
}

internal static class GitHubEventValues
{
	public const string Release = "release";

	public const string Prerelease = "prerelease";

	public const string Dependabot = "dependabot";

	public const string CodeScanning = "code-scanning";

	public const string SecretScanning = "secret-scanning";

	public const string Component = "component";

	public const string Incident = "incident";

	public const string Resolved = "resolved";
}

internal static class GitHubEventDefinitions
{
	public static IReadOnlyList<EventDefinition> All { get; } =
	[
		Event(GitHubEventIds.NewIssue,
			Strings.NewIssueName(),
			Strings.NewIssueDescription(),
			Strings.IssuesCategory(),
			[Repository()],
			[.. Item(), Text(GitHubEventPayload.Author, Params.Author()), Time()]),
		Event(GitHubEventIds.IssueAssigned,
			Strings.IssueAssignedName(),
			Strings.IssueAssignedDescription(),
			Strings.IssuesCategory(),
			[
				Repository(),
				ActionParameter.DynamicChoice(GitHubEventPayload.Assignee,
					Params.Assignee(),
					Params.AssigneeDescription(),
					placeholder: Params.Anyone())
			],
			[
				.. Item(),
				Selectable(GitHubEventPayload.Assignee, Params.Assignee()),
				Text(GitHubEventPayload.Actor, Params.Actor()),
				Time()
			]),
		Event(GitHubEventIds.IssueClosed,
			Strings.IssueClosedName(),
			Strings.IssueClosedDescription(),
			Strings.IssuesCategory(),
			[Repository()],
			[.. Item(), Text(GitHubEventPayload.Actor, Params.Actor()), Time()]),
		Event(GitHubEventIds.NewPullRequest,
			Strings.NewPullRequestName(),
			Strings.NewPullRequestDescription(),
			Strings.PullRequestsCategory(),
			[Repository()],
			[.. Item(), Text(GitHubEventPayload.Author, Params.Author()), Time()]),
		Event(GitHubEventIds.ReviewRequested,
			Strings.ReviewRequestedName(),
			Strings.ReviewRequestedDescription(),
			Strings.PullRequestsCategory(),
			[Repository()],
			[
				.. Item(),
				Text(GitHubEventPayload.Author, Params.Author()),
				Text(GitHubEventPayload.Actor, Params.Actor()),
				Time()
			]),
		Event(GitHubEventIds.PullRequestMerged,
			Strings.PullRequestMergedName(),
			Strings.PullRequestMergedDescription(),
			Strings.PullRequestsCategory(),
			[Repository()],
			[
				.. Item(),
				Text(GitHubEventPayload.Author, Params.Author()),
				Text(GitHubEventPayload.Head, Params.Head()),
				Text(GitHubEventPayload.Base, Params.Base()),
				Time()
			]),
		Run(GitHubEventIds.WorkflowStarted, Strings.WorkflowStartedName(), Strings.WorkflowStartedDescription()),
		Run(GitHubEventIds.WorkflowCompleted,
			Strings.WorkflowCompletedName(),
			Strings.WorkflowCompletedDescription()),
		Run(GitHubEventIds.WorkflowFailed, Strings.WorkflowFailedName(), Strings.WorkflowFailedDescription()),
		Event(GitHubEventIds.NewNotification,
			Strings.NewNotificationName(),
			Strings.NewNotificationDescription(),
			Strings.ActivityCategory(),
			[Repository()],
			[
				Text(GitHubEventPayload.Repository, Params.Repository()),
				Text(GitHubEventPayload.ThreadId, Params.ThreadId()),
				Text(GitHubEventPayload.Title, Params.Title()),
				Text(GitHubEventPayload.Type, Params.Type()),
				Text(GitHubEventPayload.Reason, Params.Reason()),
				Text(GitHubEventPayload.Url, Params.Url()),
				Time()
			]),
		Event(GitHubEventIds.NewRelease,
			Strings.NewReleaseName(),
			Strings.NewReleaseDescription(),
			Strings.ActivityCategory(),
			[
				Repository(),
				ActionParameter.DynamicChoice(GitHubEventPayload.ReleaseType,
					Params.ReleaseType(),
					Params.ReleaseTypeDescription(),
					placeholder: Params.AllReleaseTypes())
			],
			[
				Text(GitHubEventPayload.Repository, Params.Repository()),
				Text(GitHubEventPayload.Tag, Params.Tag()),
				Text(GitHubEventPayload.Name, Params.Name()),
				Selectable(GitHubEventPayload.ReleaseType, Params.ReleaseType()),
				Text(GitHubEventPayload.Author, Params.Author()),
				Text(GitHubEventPayload.Url, Params.Url()),
				Time()
			]),
		Event(GitHubEventIds.DeploymentStatusChanged,
			Strings.DeploymentStatusChangedName(),
			Strings.DeploymentStatusChangedDescription(),
			Strings.ActivityCategory(),
			[
				Repository(),
				ActionParameter.Text(GitHubEventPayload.Environment,
					Params.Environment(),
					Params.EnvironmentDescription(),
					Params.AllEnvironments())
			],
			[
				Text(GitHubEventPayload.Repository, Params.Repository()),
				Text(GitHubEventPayload.Environment, Params.Environment()),
				Text(GitHubEventPayload.State, Params.State()),
				Text(GitHubEventPayload.PreviousState, Params.PreviousState()),
				Text(GitHubEventPayload.Description, Params.Description()),
				Text(GitHubEventPayload.Ref, Params.Ref()),
				Text(GitHubEventPayload.Sha, Params.Sha()),
				Text(GitHubEventPayload.Actor, Params.Actor()),
				Text(GitHubEventPayload.Url, Params.Url()),
				Time()
			]),
		Event(GitHubEventIds.NewSecurityAlert,
			Strings.NewSecurityAlertName(),
			Strings.NewSecurityAlertDescription(),
			Strings.ActivityCategory(),
			[
				Repository(),
				ActionParameter.DynamicChoice(GitHubEventPayload.Tool,
					Params.Tool(),
					Params.ToolDescription(),
					placeholder: Params.AllTools())
			],
			[
				Text(GitHubEventPayload.Repository, Params.Repository()),
				Selectable(GitHubEventPayload.Tool, Params.Tool()),
				ActionParameter.Number(GitHubEventPayload.Number, Params.Number()),
				Text(GitHubEventPayload.Severity, Params.Severity()),
				Text(GitHubEventPayload.Summary, Params.Summary()),
				Text(GitHubEventPayload.Package, Params.Package()),
				Text(GitHubEventPayload.Url, Params.Url()),
				Time()
			]),
		new()
		{
			Id = GitHubEventIds.StatusChanged,
			Name = Strings.StatusChangedName(),
			Description = Strings.StatusChangedDescription(),
			Category = Strings.StatusCategory(),
			ConfigurationParameters =
			[
				ActionParameter.DynamicChoice(GitHubEventPayload.Kind,
					Params.Kind(),
					Params.KindDescription(),
					placeholder: Params.AllKinds())
			],
			PayloadParameters =
			[
				Selectable(GitHubEventPayload.Kind, Params.Kind()),
				Text(GitHubEventPayload.Name, Params.Name()),
				Text(GitHubEventPayload.Status, Params.Status()),
				Text(GitHubEventPayload.PreviousStatus, Params.PreviousStatus()),
				Text(GitHubEventPayload.Impact, Params.Impact()),
				Text(GitHubEventPayload.Indicator, Params.Indicator()),
				Text(GitHubEventPayload.Description, Params.Description()),
				Text(GitHubEventPayload.Url, Params.Url())
			]
		}
	];

	public static bool IsKnown(string eventId)
	{
		return All.Any(definition => string.Equals(definition.Id, eventId, StringComparison.Ordinal));
	}

	private static EventDefinition Run(string id, LocalizedText name, LocalizedText description)
	{
		return Event(id,
			name,
			description,
			Strings.ActionsCategory(),
			[
				Repository(),
				ActionParameter.Autocomplete(GitHubEventPayload.Workflow,
					Params.Workflow(),
					Params.WorkflowDescription(),
					placeholder: Params.AllWorkflows()),
				ActionParameter.Text(GitHubEventPayload.Branch,
					Params.Branch(),
					Params.BranchDescription(),
					Params.AllBranches())
			],
			[
				Text(GitHubEventPayload.Repository, Params.Repository()),
				Text(GitHubEventPayload.Workflow, Params.Workflow()),
				Text(GitHubEventPayload.WorkflowName, Params.WorkflowName()),
				ActionParameter.Number(GitHubEventPayload.RunId, Params.RunId()),
				ActionParameter.Number(GitHubEventPayload.RunNumber, Params.RunNumber()),
				ActionParameter.Number(GitHubEventPayload.Attempt, Params.Attempt()),
				Text(GitHubEventPayload.Branch, Params.Branch()),
				Text(GitHubEventPayload.Trigger, Params.Trigger()),
				Text(GitHubEventPayload.Actor, Params.Actor()),
				Text(GitHubEventPayload.Status, Params.Status()),
				Text(GitHubEventPayload.Conclusion, Params.Conclusion()),
				Text(GitHubEventPayload.Url, Params.Url()),
				Time()
			]);
	}

	private static EventDefinition Event(
		string id,
		LocalizedText name,
		LocalizedText description,
		LocalizedText category,
		IReadOnlyList<ActionParameter> configuration,
		IReadOnlyList<ActionParameter> payload)
	{
		return new EventDefinition
		{
			Id = id,
			Name = name,
			Description = description,
			Category = category,
			ConfigurationParameters = [Account(), .. configuration],
			PayloadParameters =
			[
				Selectable(GitHubEventPayload.Account, Params.Account()),
				Text(GitHubEventPayload.AccountLogin, Params.AccountLogin()),
				.. payload
			]
		};
	}

	private static ActionParameter[] Item()
	{
		return
		[
			Text(GitHubEventPayload.Repository, Params.Repository()),
			ActionParameter.Number(GitHubEventPayload.Number, Params.Number()),
			Text(GitHubEventPayload.Title, Params.Title()),
			Text(GitHubEventPayload.Url, Params.Url())
		];
	}

	private static ActionParameter Account()
	{
		return ActionParameter.DynamicChoice(GitHubEventPayload.Account,
			Params.Account(),
			Params.AccountDescription(),
			placeholder: Params.AllAccounts());
	}

	private static ActionParameter Repository()
	{
		return ActionParameter.Autocomplete(GitHubEventPayload.Repository,
			Params.Repository(),
			Params.RepositoryDescription(),
			placeholder: Params.WatchedRepositories());
	}

	private static ActionParameter Time()
	{
		return Text(GitHubEventPayload.Time, Params.Time());
	}

	private static ActionParameter Text(string name, LocalizedText label)
	{
		return ActionParameter.Text(name, label);
	}

	private static ActionParameter Selectable(string name, LocalizedText label)
	{
		return ActionParameter.DynamicChoice(name, label);
	}
}
