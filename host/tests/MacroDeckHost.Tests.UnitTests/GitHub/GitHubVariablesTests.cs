using System.Globalization;
using System.Net;
using System.Text.Json;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.GitHub;
using MacroDeckHost.Integrations.GitHub.Auth;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Variables;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Delegation;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubVariablesTests
{
	private const string WorkId = "work";

	private const string HomeId = "home";

	private const string Repository = "octocat/hello-world";

	private static readonly GitHubWatchedWorkflow _workflow = new(Repository, "ci.yml");
	private static readonly DateOnly _today = new(2026, 12, 5);

	private GitHubHub _hub = null!;

	private List<IDisposable> _subscriptions = null!;

	[SetUp]
	public void SetUp()
	{
		_hub = new GitHubHub();
		_subscriptions = [];
	}

	[TearDown]
	public void TearDown()
	{
		foreach (var subscription in _subscriptions)
		{
			subscription.Dispose();
		}
	}

	[Test]
	public void An_account_declares_its_own_variables_and_one_set_per_watched_repository_and_workflow()
	{
		var account = Account(WorkId, "work", [Repository], [_workflow]);

		var definitions = GitHubVariables.Declare(account, _hub);
		var names = definitions.Select(definition => definition.Name).ToList();

		Assert.Multiple(() =>
		{
			Assert.That(names,
				Is.SupersetOf(new[]
				{
					"github_work_unread_notifications",
					"github_work_assigned_issues",
					"github_work_open_pull_requests",
					"github_work_review_requests",
					"github_work_contributions_today",
					"github_work_current_streak",
					"github_work_longest_streak",
					"github_work_repo_octocat_hello_world_stars",
					"github_work_repo_octocat_hello_world_watchers",
					"github_work_repo_octocat_hello_world_security_alerts",
					"github_work_repo_octocat_hello_world_milestone_progress",
					"github_work_workflow_hello_world_ci_status",
					"github_work_workflow_hello_world_ci_conclusion",
					"github_work_workflow_hello_world_ci_duration"
				}));
			Assert.That(names, Has.Count.EqualTo(20));
			Assert.That(names, Is.Unique);
			Assert.That(definitions.Select(definition => definition.ResolvedId), Has.None.Null);
			Assert.That(definitions.Select(definition => definition.Configuration?.Key), Has.All.EqualTo(WorkId));
		});
	}

	[Test]
	public void The_ids_kept_by_orphan_cleanup_and_the_read_index_match_the_declared_variables()
	{
		var account = Account(WorkId,
			"a_rather_long_key_20",
			["octocat/hello-world", "octocat/hello-world-but-much-longer", "octo-cat/hello-world"],
			[_workflow, new GitHubWatchedWorkflow(Repository, "release.yml")]);

		var declared = GitHubVariables.Declare(account, _hub).Select(definition => definition.ResolvedId!).ToHashSet();
		var kept = GitHubVariables.DefinitionIds(account.VariableKey, account.Repositories, account.Workflows);
		var indexed = GitHubVariables.Index([account]).Keys.ToHashSet();

		Assert.Multiple(() =>
		{
			Assert.That(kept, Is.EquivalentTo(declared));
			Assert.That(indexed, Is.EquivalentTo(declared));
			Assert.That(declared, Has.Count.EqualTo(7 + 3 * 10 + 2 * 3));
		});
	}

	[Test]
	public void Removing_a_watched_repository_orphans_only_its_variables()
	{
		var before = GitHubVariables.DefinitionIds("work", [Repository, "octocat/spoon-knife"], [_workflow]);
		var handles = before.Select(Handle).ToList();
		var entry = Stored("work", [Repository], [_workflow]);

		var orphaned = GitHubIntegration.OrphanedVariables(handles, [entry]);
		var orphanedIds = handles.Where(handle => orphaned.Contains(handle.Id))
			.Select(handle => handle.DefinitionId)
			.ToList();

		Assert.Multiple(() =>
		{
			Assert.That(orphanedIds, Has.Count.EqualTo(10));
			Assert.That(orphanedIds, Has.All.StartWith("github-work-repo-octocat-spoon-knife-"));
		});
	}

	[Test]
	public void Variables_read_the_values_published_for_the_account()
	{
		var account = Account(WorkId, "work", [Repository], [_workflow]);
		Subscribe(account);
		var started = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
		var release = new GitHubRelease
		{
			Id = 1,
			TagName = "v2.1.0",
			Assets = [new GitHubReleaseAsset("a.zip", 40, 1, null), new GitHubReleaseAsset("b.zip", 2, 1, null)]
		};
		GitHubList<GitHubDeployment> deployments =
		[
			new()
			{
				Id = 1,
				Environment = "production",
				LatestStatus = new GitHubDeploymentStatus { Id = 1, State = "success" }
			}
		];
		GitHubList<GitHubMilestone> milestones =
		[
			Milestone(1, new DateTimeOffset(2027, 3, 1, 0, 0, 0, TimeSpan.Zero), 1, 1),
			Milestone(2, new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), 1, 3),
			Milestone(3, null, 0, 9)
		];
		var run = new GitHubWorkflowRun
		{
			Id = 9,
			Name = "CI",
			Status = "completed",
			Conclusion = "failure",
			RunStartedAt = started,
			UpdatedAt = started.AddSeconds(95)
		};
		var details = new GitHubRepository
		{
			FullName = Repository,
			Stars = 120,
			Forks = 7,
			Watchers = 9,
			OpenIssues = 11,
			OpenPullRequests = 3
		};

		Publish(WorkId,
			GitHubVariables.Notifications,
			new GitHubNotifications([Notification("1", true), Notification("2", false), Notification("3", true)]));
		Publish(WorkId, GitHubVariables.AssignedIssues(account), Search(4));
		Publish(WorkId, GitHubVariables.AuthoredPullRequests(account), Search(2));
		Publish(WorkId, GitHubVariables.ReviewRequests(account), Search(5));
		var calendar = Calendar(_today, [3, 1, 0, 2, 4, 1, 0, 1, 2]);
		Publish(WorkId, GitHubVariables.Contributions, calendar);
		Publish(WorkId, GitHubDemand.ForRepository(GitHubDemandKind.Repository, Repository), details);
		Publish(WorkId,
			GitHubDemand.ForRepository(GitHubDemandKind.LatestRelease, Repository),
			new GitHubLatestRelease(release));
		Publish(WorkId, RepositoryDemand(GitHubDemandKind.Deployments), deployments);
		Publish(WorkId, RepositoryDemand(GitHubDemandKind.Milestones), milestones);
		Publish(WorkId, GitHubVariables.WorkflowRuns(_workflow), new GitHubWorkflowRuns(1, [run]));

		Assert.Multiple(() =>
		{
			Assert.That(Read(account, "unread_notifications"), Is.EqualTo(2));
			Assert.That(Read(account, "assigned_issues"), Is.EqualTo(4));
			Assert.That(Read(account, "open_pull_requests"), Is.EqualTo(2));
			Assert.That(Read(account, "review_requests"), Is.EqualTo(5));
			Assert.That(Read(account, "contributions_today"), Is.EqualTo(2));
			Assert.That(Read(account, "current_streak"), Is.EqualTo(2));
			Assert.That(Read(account, "longest_streak"), Is.EqualTo(3));
			Assert.That(Read(account, "repo_octocat_hello_world_stars"), Is.EqualTo(120));
			Assert.That(Read(account, "repo_octocat_hello_world_forks"), Is.EqualTo(7));
			Assert.That(Read(account, "repo_octocat_hello_world_watchers"), Is.EqualTo(9));
			Assert.That(Read(account, "repo_octocat_hello_world_open_issues"), Is.EqualTo(11));
			Assert.That(Read(account, "repo_octocat_hello_world_open_pull_requests"), Is.EqualTo(3));
			Assert.That(Read(account, "repo_octocat_hello_world_release_tag"), Is.EqualTo("v2.1.0"));
			Assert.That(Read(account, "repo_octocat_hello_world_release_downloads"), Is.EqualTo(42));
			Assert.That(Read(account, "repo_octocat_hello_world_deployment_status"), Is.EqualTo("success"));
			Assert.That(Read(account, "repo_octocat_hello_world_milestone_progress"), Is.EqualTo(75));
			Assert.That(Read(account, "workflow_hello_world_ci_status"), Is.EqualTo("completed"));
			Assert.That(Read(account, "workflow_hello_world_ci_conclusion"), Is.EqualTo("failure"));
			Assert.That(Read(account, "workflow_hello_world_ci_duration"), Is.EqualTo(95));
		});
	}

	[Test]
	public void Contribution_variables_count_the_hosts_day_like_the_activity_widget()
	{
		var account = Account(WorkId, "work", [], []);
		Subscribe(account);
		var aheadOfTheHost = Calendar(_today.AddDays(1), [1, 1, 1, 0, 5]);
		Publish(WorkId, GitHubVariables.Contributions, aheadOfTheHost);
		var widget = GitHubActivityCalendar.Compute(aheadOfTheHost, _today);

		Assert.Multiple(() =>
		{
			Assert.That(Read(account, "contributions_today"), Is.EqualTo(0));
			Assert.That(Read(account, "current_streak"), Is.EqualTo(3));
			Assert.That(Read(account, "contributions_today"), Is.EqualTo(widget.Today));
			Assert.That(Read(account, "current_streak"), Is.EqualTo(widget.CurrentStreak));
		});
	}

	[Test]
	public void Variables_without_data_are_unavailable()
	{
		var account = Account(WorkId, "work", [Repository], [_workflow]);
		Subscribe(account);
		_hub.Publish(WorkId,
			GitHubVariables.Notifications,
			new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.FeatureUnavailable) });
		_hub.Publish(WorkId,
			GitHubDemand.ForRepository(GitHubDemandKind.Repository, Repository),
			new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.NotFound) });
		foreach (var demand in GitHubVariables.SecurityDemands(Repository))
		{
			_hub.Publish(WorkId,
				demand,
				new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.MissingPermission) });
		}

		Assert.Multiple(() =>
		{
			Assert.That(Reading(account, "unread_notifications"), Is.SameAs(VariableReading.Unavailable));
			Assert.That(Reading(account, "repo_octocat_hello_world_stars"), Is.SameAs(VariableReading.Unavailable));
			Assert.That(Reading(account, "repo_octocat_hello_world_security_alerts"),
				Is.SameAs(VariableReading.Unavailable));
			Assert.That(Reading(account, "assigned_issues"), Is.SameAs(VariableReading.Unavailable));
			Assert.That(Reading(account, "workflow_hello_world_ci_duration"), Is.SameAs(VariableReading.Unavailable));
		});
	}

	[Test]
	public void Security_alerts_count_only_the_alert_types_the_token_can_read()
	{
		var account = Account(WorkId, "work", [Repository], []);
		Subscribe(account);
		var demands = GitHubVariables.SecurityDemands(Repository);
		GitHubList<GitHubSecurityAlert> dependabot = [Alert(1, "dependabot"), Alert(2, "dependabot")];
		GitHubList<GitHubSecurityAlert> secrets = [Alert(3, "secret-scanning")];
		Publish(WorkId, demands[0], dependabot);
		_hub.Publish(WorkId,
			demands[1],
			new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.FeatureDisabled) });
		Publish(WorkId, demands[2], secrets);

		Assert.That(Read(account, "repo_octocat_hello_world_security_alerts"), Is.EqualTo(3));
	}

	[Test]
	public void An_account_never_reads_another_accounts_data()
	{
		var work = Account(WorkId, "work", [Repository], []);
		var home = Account(HomeId, "home", [Repository], []);
		Subscribe(work);
		Subscribe(home);
		var repository = GitHubDemand.ForRepository(GitHubDemandKind.Repository, Repository);
		Publish(WorkId, repository, new GitHubRepository { FullName = Repository, Stars = 50 });

		Assert.Multiple(() =>
		{
			Assert.That(Read(work, "repo_octocat_hello_world_stars"), Is.EqualTo(50));
			Assert.That(Reading(home, "repo_octocat_hello_world_stars"), Is.SameAs(VariableReading.Unavailable));
		});
	}

	[Test]
	public async Task Assigned_issues_share_one_fetch_with_an_issues_widget_on_its_defaults()
	{
		var time = new FakeTimeProvider();
		var account = Account(WorkId, "work", [], []);
		using var http = new GitHubHttpHandler
		{
			Respond = request => request.Path == "/graphql"
				? GitHubHttpHandler.Json(HttpStatusCode.OK, """{"data":{"search":{"issueCount":6,"nodes":[]}}}""")
				: GitHubHttpHandler.Json(HttpStatusCode.NotFound, "{}")
		};
		Subscribe(account);
		var settings = new GitHubAccountSettings
		{
			Connection = new GitHubConnectionSettings(GitHubEndpoints.GitHubCom, "test-token"),
			Login = "octocat"
		};
		await using var poller = new GitHubAccount(account,
			settings,
			GitHubTestClients.Client(http, time),
			_hub,
			time);
		using var document = JsonDocument.Parse("{}");
		foreach (var demand in new GitHubIssuesWidget().Demands(document.RootElement, account))
		{
			_subscriptions.Add(_hub.Subscribe(WorkId, demand));
		}

		await poller.PollAsync(CancellationToken.None);
		var assignedSearches = http.To("/graphql")
			.Count(request => request.Body?.Contains("assignee:octocat", StringComparison.Ordinal) == true);

		Assert.Multiple(() =>
		{
			Assert.That(assignedSearches, Is.EqualTo(1));
			Assert.That(Read(account, "assigned_issues"), Is.EqualTo(6));
		});
	}

	private static GitHubAccountSnapshot Account(
		string entryId,
		string key,
		IReadOnlyList<string> repositories,
		IReadOnlyList<GitHubWatchedWorkflow> workflows)
	{
		return new GitHubAccountSnapshot
		{
			EntryId = entryId,
			Title = entryId,
			VariableKey = key,
			Endpoints = GitHubEndpoints.GitHubCom,
			Login = "octocat",
			TokenKind = GitHubTokenKind.Classic,
			Repositories = GitHubList.From(repositories),
			Workflows = GitHubList.From(workflows),
			Connection = GitHubConnection.Connected
		};
	}

	private static GitHubIssueSearch Search(long total)
	{
		return new GitHubIssueSearch(total, GitHubList<GitHubIssueItem>.Empty);
	}

	private static GitHubNotification Notification(string id, bool unread)
	{
		return new GitHubNotification
		{
			Id = id,
			Repository = Repository,
			Title = id,
			SubjectType = "Issue",
			Unread = unread
		};
	}

	private static GitHubContributions Calendar(DateOnly today, IReadOnlyList<int> counts)
	{
		var days = counts.Select((count, index) => new GitHubContributionDay(today.AddDays(index - counts.Count + 1),
			count,
			0,
			null));
		return new GitHubContributions(counts.Sum(), GitHubList.From(days));
	}

	private static GitHubMilestone Milestone(long number, DateTimeOffset? due, long open, long closed)
	{
		return new GitHubMilestone
		{
			Number = number,
			Title = number.ToString(CultureInfo.InvariantCulture),
			DueOn = due,
			OpenIssues = open,
			ClosedIssues = closed
		};
	}

	private static GitHubSecurityAlert Alert(long number, string tool)
	{
		return new GitHubSecurityAlert { Number = number, Tool = tool };
	}

	private static VariableHandle Handle(string definitionId)
	{
		return new VariableHandle(Guid.NewGuid(), definitionId.Replace('-', '_'), VariableType.Numeric, null, null)
		{
			DefinitionId = definitionId
		};
	}

	private static StoredConfigEntry Stored(
		string key,
		IReadOnlyList<string> repositories,
		IReadOnlyList<GitHubWatchedWorkflow> workflows)
	{
		return new StoredConfigEntry
		{
			Id = Guid.NewGuid(),
			Title = key,
			Values = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
			{
				[GitHubConfigKeys.VariableKey] = JsonSerializer.SerializeToElement(key),
				[GitHubConfigKeys.Repositories] =
					JsonSerializer.SerializeToElement(GitHubAccountSettings.SerializeRepositories(repositories)),
				[GitHubConfigKeys.Workflows] =
					JsonSerializer.SerializeToElement(GitHubAccountSettings.SerializeWorkflows(workflows))
			}
		};
	}

	private void Subscribe(GitHubAccountSnapshot account)
	{
		_hub.Replace([.. _hub.Accounts.Where(existing => existing.EntryId != account.EntryId), account]);
		foreach (var demand in GitHubVariables.Demands(account))
		{
			_subscriptions.Add(_hub.Subscribe(account.EntryId, demand));
		}
	}

	private static GitHubDemand RepositoryDemand(GitHubDemandKind kind)
	{
		return GitHubVariables.RepositoryDemands(Repository).Single(demand => demand.Kind == kind);
	}

	private void Publish(string entryId, GitHubDemand demand, object data)
	{
		_hub.Publish(entryId, demand, new GitHubDemandResult { Data = data, FetchedAt = DateTimeOffset.UnixEpoch });
	}

	private VariableReading Reading(GitHubAccountSnapshot account, string field)
	{
		var id = VariableDefinitionId.FromName($"github_{account.VariableKey}_{field}")!;
		return GitHubVariables.Read(_hub, GitHubVariables.Index(_hub.Accounts)[id], _today);
	}

	private object? Read(GitHubAccountSnapshot account, string field)
	{
		var reading = Reading(account, field);
		return reading.Value is IConvertible convertible and not string
			? convertible.ToDouble(CultureInfo.InvariantCulture)
			: reading.Value;
	}
}
