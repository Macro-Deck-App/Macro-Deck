using System.Text.Json;
using MacroDeck.Sdk.Events;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Events;

internal static class GitHubTriggerDemands
{
	public const int PageSize = 30;

	public const string AssignedQuery = "is:open is:issue assignee:@me sort:updated-desc";

	public const string ReviewQuery = "is:open is:pr review-requested:@me sort:updated-desc";

	private const string EqualsOperator = "==";

	public static readonly GitHubDemand Assigned = GitHubDemand.Search(AssignedQuery, PageSize);

	public static readonly GitHubDemand Review = GitHubDemand.Search(ReviewQuery, PageSize);

	public static readonly GitHubDemand Notifications = GitHubDemand.Of(GitHubDemandKind.Notifications,
		new GitHubDemandParams { Limit = GitHubPageSizes.Notifications });

	public static GitHubDemand Issues(string repository)
	{
		return GitHubDemand.Of(GitHubDemandKind.Issues,
			new GitHubDemandParams { Repository = repository, State = "all", Sort = "created", Limit = PageSize });
	}

	public static GitHubDemand IssueEvents(string repository)
	{
		return GitHubDemand.ForRepository(GitHubDemandKind.IssueEvents, repository, PageSize);
	}

	public static GitHubDemand Merged(string repository)
	{
		return GitHubDemand.Of(GitHubDemandKind.PullRequests,
			new GitHubDemandParams { Repository = repository, State = "closed", Sort = "updated", Limit = PageSize });
	}

	public static IEnumerable<GitHubDemand> Runs(string repository, string? workflow)
	{
		foreach (var status in new[] { null, "in_progress", "queued" })
		{
			yield return GitHubDemand.Of(GitHubDemandKind.WorkflowRuns,
				new GitHubDemandParams
				{
					Repository = repository,
					Workflow = workflow,
					State = status,
					Limit = GitHubPageSizes.WorkflowRuns
				});
		}
	}

	public static GitHubDemand Run(string repository, long runId)
	{
		return GitHubDemand.Of(GitHubDemandKind.WorkflowRun,
			new GitHubDemandParams { Repository = repository, Number = runId });
	}

	public static GitHubDemand Timeline(string repository, long number)
	{
		return GitHubDemand.Of(GitHubDemandKind.Timeline,
			new GitHubDemandParams { Repository = repository, Number = number });
	}

	public static GitHubDemand Releases(string repository)
	{
		return GitHubDemand.ForRepository(GitHubDemandKind.Releases, repository, GitHubPageSizes.Releases);
	}

	public static GitHubDemand Deployments(string repository, string? environment)
	{
		return GitHubDemand.Of(GitHubDemandKind.Deployments,
			new GitHubDemandParams
				{ Repository = repository, Environment = environment, Limit = GitHubPageSizes.Deployments });
	}

	public static GitHubDemand Alerts(string repository, string tool)
	{
		var kind = tool switch
		{
			GitHubEventValues.CodeScanning => GitHubDemandKind.CodeScanningAlerts,
			GitHubEventValues.SecretScanning => GitHubDemandKind.SecretScanningAlerts,
			_ => GitHubDemandKind.DependabotAlerts
		};
		return GitHubDemand.ForRepository(kind, repository, PageSize);
	}

	public static string? AlertTool(GitHubDemandKind kind)
	{
		return kind switch
		{
			GitHubDemandKind.DependabotAlerts => GitHubEventValues.Dependabot,
			GitHubDemandKind.CodeScanningAlerts => GitHubEventValues.CodeScanning,
			GitHubDemandKind.SecretScanningAlerts => GitHubEventValues.SecretScanning,
			_ => null
		};
	}

	public static string WorkflowFile(string? workflow)
	{
		var text = workflow?.Trim() ?? string.Empty;
		var slash = text.LastIndexOf('/');
		return slash >= 0 ? text[(slash + 1)..] : text;
	}

	public static IEnumerable<(string EntryId, GitHubDemand Demand)> For(
		IReadOnlyList<EventBinding> bindings,
		IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		var demands = new HashSet<(string EntryId, GitHubDemand Demand)>();
		foreach (var binding in bindings.Where(binding => GitHubEventDefinitions.IsKnown(binding.EventId)))
		{
			if (binding.EventId == GitHubEventIds.StatusChanged)
			{
				demands.Add((GitHubHub.GlobalEntryId, GitHubDemand.Status));
				continue;
			}

			var account = Literal(binding, GitHubEventPayload.Account);
			foreach (var snapshot in accounts.Where(snapshot
				=> account is null || string.Equals(snapshot.EntryId, account, StringComparison.Ordinal)))
			{
				foreach (var demand in ForAccount(binding, snapshot))
				{
					demands.Add((snapshot.EntryId, demand));
				}
			}
		}

		return demands;
	}

	public static string? Literal(EventBinding binding, string name)
	{
		if (!binding.Parameters.TryGetValue(name, out var value) || value.Operator != EqualsOperator)
		{
			return null;
		}

		var element = value.ResolvedValue ?? value.Value;
		var text = element is { ValueKind: JsonValueKind.String } json ? json.GetString()?.Trim() : null;
		return string.IsNullOrEmpty(text) ? null : text;
	}

	private static IEnumerable<GitHubDemand> ForAccount(EventBinding binding, GitHubAccountSnapshot account)
	{
		var explicitRepository = GitHubUrls.NormalizeRepository(Literal(binding, GitHubEventPayload.Repository));
		var repositories = explicitRepository is null ? account.Repositories : [explicitRepository];

		switch (binding.EventId)
		{
			case GitHubEventIds.NewIssue or GitHubEventIds.NewPullRequest:
				return repositories.Select(Issues);
			case GitHubEventIds.IssueClosed:
				return repositories.Select(IssueEvents);
			case GitHubEventIds.IssueAssigned:
				var assignee = Literal(binding, GitHubEventPayload.Assignee);
				var toMe = repositories.Count == 0
					|| assignee is not null
					&& string.Equals(assignee, account.Login, StringComparison.OrdinalIgnoreCase);
				return toMe ? [.. repositories.Select(IssueEvents), Assigned] : repositories.Select(IssueEvents);
			case GitHubEventIds.ReviewRequested:
				return [Review];
			case GitHubEventIds.PullRequestMerged:
				return repositories.Select(Merged);
			case GitHubEventIds.WorkflowStarted or GitHubEventIds.WorkflowCompleted or GitHubEventIds.WorkflowFailed:
				return RunDemands(binding, account, explicitRepository);
			case GitHubEventIds.NewNotification:
				return [Notifications];
			case GitHubEventIds.NewRelease:
				return repositories.Select(Releases);
			case GitHubEventIds.DeploymentStatusChanged:
				var environment = Literal(binding, GitHubEventPayload.Environment);
				return repositories.Select(repository => Deployments(repository, environment));
			case GitHubEventIds.NewSecurityAlert:
				var tool = Literal(binding, GitHubEventPayload.Tool);
				string[] tools = tool is GitHubEventValues.Dependabot
					or GitHubEventValues.CodeScanning
					or GitHubEventValues.SecretScanning
					? [tool]
					: [GitHubEventValues.Dependabot, GitHubEventValues.CodeScanning, GitHubEventValues.SecretScanning];
				return repositories.SelectMany(repository => tools.Select(name => Alerts(repository, name)));
			default:
				return [];
		}
	}

	private static IEnumerable<GitHubDemand> RunDemands(
		EventBinding binding,
		GitHubAccountSnapshot account,
		string? explicitRepository)
	{
		var workflow = Literal(binding, GitHubEventPayload.Workflow) is { } named ? WorkflowFile(named) : null;
		if (explicitRepository is not null)
		{
			return Runs(explicitRepository, workflow);
		}

		var watched = account.Workflows
			.Where(candidate => workflow is null
				|| string.Equals(WorkflowFile(candidate.Workflow), workflow, StringComparison.OrdinalIgnoreCase))
			.SelectMany(candidate => Runs(candidate.Repository, WorkflowFile(candidate.Workflow)));
		return account.Repositories.SelectMany(repository => Runs(repository, workflow)).Concat(watched);
	}
}
