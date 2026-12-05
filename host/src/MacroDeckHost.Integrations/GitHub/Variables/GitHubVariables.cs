using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Sdk.Identity;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Widgets;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Variables;

namespace MacroDeckHost.Integrations.GitHub.Variables;

internal enum GitHubVariableKind
{
	UnreadNotifications,

	AssignedIssues,

	AuthoredPullRequests,

	ReviewRequests,

	ContributionsToday,

	CurrentStreak,

	LongestStreak,

	Stars,

	Forks,

	Watchers,

	OpenIssues,

	OpenPullRequests,

	ReleaseTag,

	ReleaseDownloads,

	SecurityAlerts,

	DeploymentStatus,

	MilestoneProgress,

	WorkflowStatus,

	WorkflowConclusion,

	WorkflowDuration
}

internal sealed record GitHubVariableRef(
	string EntryId,
	GitHubVariableKind Kind,
	string? Repository = null,
	GitHubWatchedWorkflow? Workflow = null);

internal static class GitHubVariables
{
	public const string Prefix = "github_";

	public const int MaximumKeyLength = 20;

	private const string RepositoryInfix = "_repo_";

	private const string WorkflowInfix = "_workflow_";

	private const string LongestRepositorySuffix = "_open_pull_requests";

	private const string LongestWorkflowSuffix = "_conclusion";

	private const string Me = "@me";

	private static readonly TimeSpan _refreshInterval = TimeSpan.FromSeconds(5);

	private static readonly IReadOnlyList<(string Suffix, GitHubVariableKind Kind)> _accountFields =
	[
		("unread_notifications", GitHubVariableKind.UnreadNotifications),
		("assigned_issues", GitHubVariableKind.AssignedIssues),
		("open_pull_requests", GitHubVariableKind.AuthoredPullRequests),
		("review_requests", GitHubVariableKind.ReviewRequests),
		("contributions_today", GitHubVariableKind.ContributionsToday),
		("current_streak", GitHubVariableKind.CurrentStreak),
		("longest_streak", GitHubVariableKind.LongestStreak)
	];

	private static readonly IReadOnlyList<(string Suffix, GitHubVariableKind Kind)> _repositoryFields =
	[
		("stars", GitHubVariableKind.Stars),
		("forks", GitHubVariableKind.Forks),
		("watchers", GitHubVariableKind.Watchers),
		("open_issues", GitHubVariableKind.OpenIssues),
		("open_pull_requests", GitHubVariableKind.OpenPullRequests),
		("release_tag", GitHubVariableKind.ReleaseTag),
		("release_downloads", GitHubVariableKind.ReleaseDownloads),
		("security_alerts", GitHubVariableKind.SecurityAlerts),
		("deployment_status", GitHubVariableKind.DeploymentStatus),
		("milestone_progress", GitHubVariableKind.MilestoneProgress)
	];

	private static readonly IReadOnlyList<(string Suffix, GitHubVariableKind Kind)> _workflowFields =
	[
		("status", GitHubVariableKind.WorkflowStatus),
		("conclusion", GitHubVariableKind.WorkflowConclusion),
		("duration", GitHubVariableKind.WorkflowDuration)
	];

	internal static GitHubDemand Notifications { get; } = GitHubDemand.Of(GitHubDemandKind.Notifications,
		new GitHubDemandParams { Limit = GitHubPageSizes.Notifications });

	internal static GitHubDemand Contributions { get; } = GitHubDemand.Of(GitHubDemandKind.Contributions,
		new GitHubDemandParams { Days = 365 });

	public static IReadOnlyList<VariableDefinition> Template()
	{
		var repository = (VariableNameTemplate.Placeholder("repository"), (LocalizedText)Strings.TemplateRepository());
		var workflow = (VariableNameTemplate.Placeholder("workflow"),
			(LocalizedText)Strings.TemplateRepository(),
			(LocalizedText)Strings.TemplateWorkflow());
		return [.. Definitions(VariableNameTemplate.Placeholder("account"), [repository], [workflow])];
	}

	public static IReadOnlyList<VariableDefinition> Declare(GitHubAccountSnapshot account, IGitHubHub hub)
	{
		ArgumentNullException.ThrowIfNull(account);
		ArgumentNullException.ThrowIfNull(hub);

		var configuration = new VariableConfiguration(account.EntryId, account.Title);
		var repositorySlugs = RepositorySlugs(account.VariableKey, account.Repositories);
		var workflowSlugs = WorkflowSlugs(account.VariableKey, account.Workflows);
		return
		[
			.. Definitions(account.VariableKey,
					[.. account.Repositories.Zip(repositorySlugs, (name, slug) => (slug, (LocalizedText)name))],
					[
						.. account.Workflows.Zip(workflowSlugs,
							(workflow, slug) => (slug,
								(LocalizedText)workflow.Repository,
								(LocalizedText)workflow.Workflow))
					])
				.Select(definition => definition with { Configuration = configuration })
		];
	}

	public static IReadOnlyList<GitHubDemand> Demands(GitHubAccountSnapshot account)
	{
		ArgumentNullException.ThrowIfNull(account);

		var demands = new List<GitHubDemand>
		{
			Notifications,
			AssignedIssues(account),
			AuthoredPullRequests(account),
			ReviewRequests(account),
			Contributions
		};

		foreach (var repository in account.Repositories)
		{
			demands.AddRange(RepositoryDemands(repository));
		}

		demands.AddRange(account.Workflows.Select(WorkflowRuns));
		return [.. demands.Distinct()];
	}

	public static IReadOnlyDictionary<string, GitHubVariableRef> Index(IEnumerable<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var index = new Dictionary<string, GitHubVariableRef>(StringComparer.Ordinal);
		foreach (var account in accounts)
		{
			foreach (var (name, reference) in Names(account.EntryId,
				account.VariableKey,
				account.Repositories,
				account.Workflows))
			{
				if (VariableDefinitionId.FromName(name) is { } id)
				{
					index[id] = reference;
				}
			}
		}

		return index;
	}

	public static IReadOnlySet<string> DefinitionIds(
		string variableKey,
		IReadOnlyList<string> repositories,
		IReadOnlyList<GitHubWatchedWorkflow> workflows)
	{
		ArgumentNullException.ThrowIfNull(variableKey);
		ArgumentNullException.ThrowIfNull(repositories);
		ArgumentNullException.ThrowIfNull(workflows);

		return Names(string.Empty, variableKey, repositories, workflows)
			.Select(pair => VariableDefinitionId.FromName(pair.Name))
			.OfType<string>()
			.ToHashSet(StringComparer.Ordinal);
	}

	public static bool IsOwnDefinitionId(string definitionId)
	{
		return definitionId.Replace('-', '_').StartsWith(Prefix, StringComparison.Ordinal);
	}

	public static VariableReading Read(IGitHubHub hub, GitHubVariableRef reference, DateOnly today)
	{
		ArgumentNullException.ThrowIfNull(hub);
		ArgumentNullException.ThrowIfNull(reference);

		if (hub.Find(reference.EntryId) is not { } account)
		{
			return VariableReading.Unavailable;
		}

		var value = reference.Kind switch
		{
			GitHubVariableKind.UnreadNotifications => Data<GitHubNotifications>(hub, account, Notifications)
				?.UnreadCount,
			GitHubVariableKind.AssignedIssues => Data<GitHubIssueSearch>(hub, account, AssignedIssues(account))?.Total,
			GitHubVariableKind.AuthoredPullRequests => Data<GitHubIssueSearch>(hub,
					account,
					AuthoredPullRequests(account))
				?.Total,
			GitHubVariableKind.ReviewRequests => Data<GitHubIssueSearch>(hub, account, ReviewRequests(account))?.Total,
			GitHubVariableKind.ContributionsToday
				or GitHubVariableKind.CurrentStreak
				or GitHubVariableKind.LongestStreak => Contribution(
					Data<GitHubContributions>(hub, account, Contributions),
					reference.Kind,
					today),
			GitHubVariableKind.WorkflowStatus
				or GitHubVariableKind.WorkflowConclusion
				or GitHubVariableKind.WorkflowDuration => reference.Workflow is { } workflow
					? Workflow(Data<GitHubWorkflowRuns>(hub, account, WorkflowRuns(workflow)), reference.Kind)
					: null,
			_ => reference.Repository is { } repository ? Repository(hub, account, repository, reference.Kind) : null
		};

		return value is null ? VariableReading.Unavailable : VariableReading.Of(value);
	}

	internal static GitHubDemand AssignedIssues(GitHubAccountSnapshot account)
	{
		return GitHubIssuesWidget.Demand(new GitHubIssuesOptions(), account.Login);
	}

	internal static GitHubDemand AuthoredPullRequests(GitHubAccountSnapshot account)
	{
		return PullRequestSearch("author", account);
	}

	internal static GitHubDemand ReviewRequests(GitHubAccountSnapshot account)
	{
		return PullRequestSearch("review-requested", account);
	}

	internal static IReadOnlyList<GitHubDemand> RepositoryDemands(string repository)
	{
		return
		[
			GitHubDemand.ForRepository(GitHubDemandKind.Repository, repository),
			GitHubDemand.ForRepository(GitHubDemandKind.LatestRelease, repository),
			.. SecurityDemands(repository),
			Deployments(repository),
			Milestones(repository)
		];
	}

	internal static GitHubDemand Deployments(string repository)
	{
		return GitHubDemand.ForRepository(GitHubDemandKind.Deployments, repository, GitHubPageSizes.Deployments);
	}

	internal static GitHubDemand Milestones(string repository)
	{
		return GitHubDemand.Of(GitHubDemandKind.Milestones,
			new GitHubDemandParams { Repository = repository, State = "open", Limit = GitHubPageSizes.Milestones });
	}

	internal static IReadOnlyList<GitHubDemand> SecurityDemands(string repository)
	{
		return
		[
			GitHubDemand.ForRepository(GitHubDemandKind.DependabotAlerts, repository, GitHubPageSizes.Alerts),
			GitHubDemand.ForRepository(GitHubDemandKind.CodeScanningAlerts, repository, GitHubPageSizes.Alerts),
			GitHubDemand.ForRepository(GitHubDemandKind.SecretScanningAlerts, repository, GitHubPageSizes.Alerts)
		];
	}

	internal static GitHubDemand WorkflowRuns(GitHubWatchedWorkflow workflow)
	{
		return GitHubDemand.Of(GitHubDemandKind.WorkflowRuns,
			new GitHubDemandParams
			{
				Repository = workflow.Repository, Workflow = workflow.Workflow, Limit = GitHubPageSizes.WorkflowRuns
			});
	}

	private static GitHubDemand PullRequestSearch(string qualifier, GitHubAccountSnapshot account)
	{
		var login = account.Login ?? Me;
		return GitHubDemand.Search($"is:pr is:open archived:false {qualifier}:{login} sort:created-desc",
			GitHubIssuesOptions.Limit);
	}

	private static T? Data<T>(IGitHubHub hub, GitHubAccountSnapshot account, GitHubDemand demand)
		where T : class
	{
		return hub.Result(account.EntryId, demand)?.As<T>();
	}

	private static long? Contribution(GitHubContributions? contributions, GitHubVariableKind kind, DateOnly today)
	{
		if (contributions is null)
		{
			return null;
		}

		var stats = GitHubActivityCalendar.Compute(contributions, today);
		return kind switch
		{
			GitHubVariableKind.ContributionsToday => stats.Today,
			GitHubVariableKind.CurrentStreak => stats.CurrentStreak,
			_ => stats.LongestStreak
		};
	}

	private static object? Workflow(GitHubWorkflowRuns? runs, GitHubVariableKind kind)
	{
		if (runs is null)
		{
			return null;
		}

		if (runs.Items.Count == 0)
		{
			return kind == GitHubVariableKind.WorkflowDuration ? null : string.Empty;
		}

		var run = runs.Items[0];

		return kind switch
		{
			GitHubVariableKind.WorkflowStatus => run.Status,
			GitHubVariableKind.WorkflowConclusion => run.Conclusion ?? string.Empty,
			_ => run.UpdatedAt is { } updated && (run.RunStartedAt ?? run.CreatedAt) is { } started
				? Math.Max(0, (long)Math.Round((updated - started).TotalSeconds))
				: null
		};
	}

	private static object? Repository(
		IGitHubHub hub,
		GitHubAccountSnapshot account,
		string repository,
		GitHubVariableKind kind)
	{
		switch (kind)
		{
			case GitHubVariableKind.ReleaseTag or GitHubVariableKind.ReleaseDownloads:
			{
				var latest = Data<GitHubLatestRelease>(hub,
					account,
					GitHubDemand.ForRepository(GitHubDemandKind.LatestRelease, repository));
				if (latest is null)
				{
					return null;
				}

				return kind == GitHubVariableKind.ReleaseTag
					? latest.Release?.TagName ?? string.Empty
					: latest.Release?.Downloads ?? 0L;
			}
			case GitHubVariableKind.SecurityAlerts:
			{
				var readable = SecurityDemands(repository)
					.Select(demand => Data<GitHubList<GitHubSecurityAlert>>(hub, account, demand))
					.OfType<GitHubList<GitHubSecurityAlert>>()
					.ToList();
				return readable.Count == 0 ? null : (long)readable.Sum(alerts => alerts.Count);
			}
			case GitHubVariableKind.DeploymentStatus:
			{
				var deployments = Data<GitHubList<GitHubDeployment>>(hub,
					account,
					Deployments(repository));
				if (deployments is null)
				{
					return null;
				}

				return deployments.Count == 0 ? string.Empty : deployments[0].LatestStatus?.State ?? string.Empty;
			}
			case GitHubVariableKind.MilestoneProgress:
			{
				var milestones = Data<GitHubList<GitHubMilestone>>(hub,
					account,
					Milestones(repository));
				var nearest = milestones?.Where(milestone => milestone.State == "open")
					.OrderBy(milestone => milestone.DueOn is null)
					.ThenBy(milestone => milestone.DueOn)
					.FirstOrDefault();
				return nearest is null ? null : Math.Round(nearest.Progress * 100, 1);
			}
		}

		var details = Data<GitHubRepository>(hub,
			account,
			GitHubDemand.ForRepository(GitHubDemandKind.Repository, repository));
		return kind switch
		{
			GitHubVariableKind.Stars => details?.Stars,
			GitHubVariableKind.Forks => details?.Forks,
			GitHubVariableKind.Watchers => details?.Watchers,
			GitHubVariableKind.OpenIssues => details?.OpenIssues,
			GitHubVariableKind.OpenPullRequests => details?.OpenPullRequests,
			_ => null
		};
	}

	private static List<string> RepositorySlugs(string variableKey, IReadOnlyList<string> repositories)
	{
		var room = MacroDeckId.MaxDeclaredLocalIdLength
			- Prefix.Length
			- variableKey.Length
			- RepositoryInfix.Length
			- LongestRepositorySuffix.Length;
		return Slugs(repositories, room);
	}

	private static List<string> WorkflowSlugs(string variableKey, IReadOnlyList<GitHubWatchedWorkflow> workflows)
	{
		var room = MacroDeckId.MaxDeclaredLocalIdLength
			- Prefix.Length
			- variableKey.Length
			- WorkflowInfix.Length
			- LongestWorkflowSuffix.Length;
		return Slugs([.. workflows.Select(WorkflowName)], room);
	}

	private static string WorkflowName(GitHubWatchedWorkflow workflow)
	{
		var name = workflow.Repository[(workflow.Repository.IndexOf('/', StringComparison.Ordinal) + 1)..];
		return $"{name} {Path.GetFileNameWithoutExtension(workflow.Workflow)}";
	}

	private static List<string> Slugs(IReadOnlyList<string> names, int room)
	{
		var used = new HashSet<string>(StringComparer.Ordinal);
		var slugs = new List<string>(names.Count);
		for (var index = 0; index < names.Count; index++)
		{
			var sanitized = ConfigurationIdentityAllocator.Sanitize(names[index]);
			var baseSlug = sanitized.Length == 0 ? (index + 1).ToString(CultureInfo.InvariantCulture) : sanitized;
			var slug = Truncate(baseSlug, room);
			var suffix = 2;
			while (!used.Add(slug))
			{
				var tail = "_" + suffix.ToString(CultureInfo.InvariantCulture);
				slug = Truncate(baseSlug, room - tail.Length) + tail;
				suffix++;
			}

			slugs.Add(slug);
		}

		return slugs;
	}

	private static IEnumerable<(string Name, GitHubVariableRef Reference)> Names(
		string entryId,
		string variableKey,
		IReadOnlyList<string> repositories,
		IReadOnlyList<GitHubWatchedWorkflow> workflows)
	{
		var root = Prefix + variableKey;
		foreach (var (suffix, kind) in _accountFields)
		{
			yield return ($"{root}_{suffix}", new GitHubVariableRef(entryId, kind));
		}

		foreach (var (repository, slug) in repositories.Zip(RepositorySlugs(variableKey, repositories)))
		{
			foreach (var (suffix, kind) in _repositoryFields)
			{
				yield return ($"{root}{RepositoryInfix}{slug}_{suffix}",
					new GitHubVariableRef(entryId, kind, repository));
			}
		}

		foreach (var (workflow, slug) in workflows.Zip(WorkflowSlugs(variableKey, workflows)))
		{
			foreach (var (suffix, kind) in _workflowFields)
			{
				yield return ($"{root}{WorkflowInfix}{slug}_{suffix}",
					new GitHubVariableRef(entryId, kind, null, workflow));
			}
		}
	}

	private static IEnumerable<VariableDefinition> Definitions(
		string variableKey,
		IReadOnlyList<(string Slug, LocalizedText Name)> repositories,
		IReadOnlyList<(string Slug, LocalizedText Repository, LocalizedText Workflow)> workflows)
	{
		var root = Prefix + variableKey;
		yield return Define($"{root}_unread_notifications", VariableType.Numeric, Strings.UnreadNotifications(), 0);
		yield return Define($"{root}_assigned_issues", VariableType.Numeric, Strings.AssignedIssues(), 0);
		yield return Define($"{root}_open_pull_requests", VariableType.Numeric, Strings.AuthoredPullRequests(), 0);
		yield return Define($"{root}_review_requests", VariableType.Numeric, Strings.ReviewRequests(), 0);
		yield return Define($"{root}_contributions_today", VariableType.Numeric, Strings.ContributionsToday(), 0);
		yield return Define($"{root}_current_streak", VariableType.Numeric, Strings.CurrentStreak(), 0);
		yield return Define($"{root}_longest_streak", VariableType.Numeric, Strings.LongestStreak(), 0);

		foreach (var (slug, name) in repositories)
		{
			var repositoryRoot = $"{root}{RepositoryInfix}{slug}";
			yield return Define($"{repositoryRoot}_stars", VariableType.Numeric, Strings.Stars(name), 0);
			yield return Define($"{repositoryRoot}_forks", VariableType.Numeric, Strings.Forks(name), 0);
			yield return Define($"{repositoryRoot}_watchers", VariableType.Numeric, Strings.Watchers(name), 0);
			yield return Define($"{repositoryRoot}_open_issues", VariableType.Numeric, Strings.OpenIssues(name), 0);
			yield return Define($"{repositoryRoot}_open_pull_requests",
				VariableType.Numeric,
				Strings.OpenPullRequests(name),
				0);
			yield return Define($"{repositoryRoot}_release_tag", VariableType.Text, Strings.ReleaseTag(name));
			yield return Define($"{repositoryRoot}_release_downloads",
				VariableType.Numeric,
				Strings.ReleaseDownloads(name),
				0);
			yield return Define($"{repositoryRoot}_security_alerts",
				VariableType.Numeric,
				Strings.SecurityAlerts(name),
				0);
			yield return Define($"{repositoryRoot}_deployment_status",
				VariableType.Text,
				Strings.DeploymentStatus(name));
			var progress = Define($"{repositoryRoot}_milestone_progress",
				VariableType.Numeric,
				Strings.MilestoneProgress(name),
				1);
			yield return progress with { Unit = "%", SemanticKind = VariableSemanticKinds.Percentage };
		}

		foreach (var (slug, repository, workflow) in workflows)
		{
			var workflowRoot = $"{root}{WorkflowInfix}{slug}";
			yield return Define($"{workflowRoot}_status",
				VariableType.Text,
				Strings.WorkflowStatus(workflow, repository));
			yield return Define($"{workflowRoot}_conclusion",
				VariableType.Text,
				Strings.WorkflowConclusion(workflow, repository));
			var duration = Define($"{workflowRoot}_duration",
				VariableType.Numeric,
				Strings.WorkflowDuration(workflow, repository),
				0);
			yield return duration with { SemanticKind = VariableSemanticKinds.Duration };
		}
	}

	private static VariableDefinition Define(
		string name,
		VariableType type,
		LocalizedText label,
		int? decimalPlaces = null)
	{
		return VariableDefinition.Eager(name, type, decimalPlaces, _refreshInterval) with { DisplayName = label };
	}

	private static string Truncate(string value, int room)
	{
		return value.Length <= room ? value : value[..Math.Max(1, room)].TrimEnd('_');
	}
}
