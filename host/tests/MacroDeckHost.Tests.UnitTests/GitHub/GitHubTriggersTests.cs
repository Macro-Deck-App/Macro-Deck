using System.Text.Json;
using MacroDeck.Sdk.Events;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.Events;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Tests.UnitTests.Delegation;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubTriggersTests
{
	private const string WorkId = "6a4c0d2e-0000-0000-0000-000000000031";
	private const string HomeId = "6a4c0d2e-0000-0000-0000-000000000032";
	private const string App = "octo/app";
	private const string Site = "hubot/site";

	private static readonly DateTimeOffset _start = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

	private GitHubHub _hub = null!;
	private FakeGitHubEventPublisher _events = null!;
	private GitHubTriggers _triggers = null!;

	[SetUp]
	public void SetUp()
	{
		_hub = new GitHubHub();
		_hub.Replace([Account(WorkId, "octocat", App), Account(HomeId, "hubot", Site)]);
		_events = new FakeGitHubEventPublisher();
		_triggers = new GitHubTriggers(_hub, new FakeTimeProvider { Now = _start });
	}

	[TearDown]
	public void TearDown()
	{
		_triggers.Dispose();
	}

	[Test]
	public void Nothing_fires_for_what_already_exists_when_watching_starts()
	{
		Bind(GitHubEventIds.NewIssue, (GitHubEventPayload.Account, WorkId));
		Bind(GitHubEventIds.WorkflowCompleted, (GitHubEventPayload.Account, WorkId));
		Bind(GitHubEventIds.StatusChanged);

		Feed(WorkId, GitHubTriggerDemands.Issues(App), Issues(Issue(1, 1, _start.AddDays(-1))), _start);
		Feed(WorkId,
			RunsDemand(App, null),
			Runs(Run(10, 1, "completed", "failure", _start.AddMinutes(-5), _start.AddMinutes(-1))),
			_start);
		Feed(GitHubHub.GlobalEntryId,
			GitHubDemand.Status,
			Summary([Component("api", "major_outage")], [Incident("inc", "investigating")]),
			_start);

		Assert.That(_events.Published, Is.Empty);
	}

	[Test]
	public void A_new_issue_and_a_new_pull_request_each_fire_once()
	{
		Bind(GitHubEventIds.NewIssue);
		Bind(GitHubEventIds.NewPullRequest);
		var demand = GitHubTriggerDemands.Issues(App);
		Feed(WorkId, demand, Issues(Issue(1, 1, _start.AddDays(-1))), _start);

		var later = Issues(Issue(3, 3, _start.AddMinutes(3), true),
			Issue(2, 2, _start.AddMinutes(2)),
			Issue(1, 1, _start.AddDays(-1)));
		Feed(WorkId, demand, later, _start.AddMinutes(5));
		Feed(WorkId, demand, later, _start.AddMinutes(10));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.NewIssue, GitHubEventIds.NewPullRequest }));
		var issue = _events.Published[0].Payload!;
		Assert.Multiple(() =>
		{
			Assert.That(issue[GitHubEventPayload.Number], Is.EqualTo(2L));
			Assert.That(issue[GitHubEventPayload.Repository], Is.EqualTo(App));
			Assert.That(issue[GitHubEventPayload.Account], Is.EqualTo(WorkId));
			Assert.That(issue[GitHubEventPayload.AccountLogin], Is.EqualTo("octocat"));
		});
	}

	[Test]
	public void Old_items_that_only_move_into_a_capped_page_fire_nothing()
	{
		Bind(GitHubEventIds.NewIssue);
		Bind(GitHubEventIds.IssueClosed);
		Bind(GitHubEventIds.PullRequestMerged);
		Bind(GitHubEventIds.NewRelease);
		var issues = GitHubTriggerDemands.Issues(App);
		var issueEvents = GitHubTriggerDemands.IssueEvents(App);
		var merged = GitHubTriggerDemands.Merged(App);
		var releases = GitHubTriggerDemands.Releases(App);
		Feed(WorkId, issues, Issues(Issue(9, 9, _start.AddDays(-1))), _start);
		Feed(WorkId, issueEvents, Events(IssueEvent(90, "closed", 9, _start.AddDays(-1))), _start);
		Feed(WorkId, merged, Pulls(Pull(70, 7, _start.AddDays(-1))), _start);
		Feed(WorkId, releases, Releases(Release(50, "v5", _start.AddDays(-1))), _start);

		var later = _start.AddMinutes(5);
		Feed(WorkId, issues, Issues(Issue(8, 8, _start.AddDays(-3))), later);
		Feed(WorkId, issueEvents, Events(IssueEvent(80, "closed", 8, _start.AddDays(-3))), later);
		Feed(WorkId, merged, Pulls(Pull(60, 6, _start.AddDays(-3))), later);
		Feed(WorkId, releases, Releases(Release(40, "v4", _start.AddDays(-3))), later);

		Assert.That(_events.Published, Is.Empty);
	}

	[Test]
	public void Changing_the_repository_filter_fires_nothing_for_what_the_new_repository_already_has()
	{
		var binding = Bind(GitHubEventIds.NewIssue, (GitHubEventPayload.Account, WorkId));
		Feed(WorkId, GitHubTriggerDemands.Issues(App), Issues(Issue(1, 1, _start.AddDays(-1))), _start);

		_events.Bindings.Remove(binding);
		Bind(GitHubEventIds.NewIssue,
			(GitHubEventPayload.Account, WorkId),
			(GitHubEventPayload.Repository, "octo/docs"));
		_events.RaiseBindingsChanged();
		var docs = GitHubTriggerDemands.Issues("octo/docs");
		Feed(WorkId, docs, Issues(Issue(5, 5, _start.AddMinutes(1))), _start.AddMinutes(5));

		Assert.Multiple(() =>
		{
			Assert.That(_events.Published, Is.Empty);
			Assert.That(_hub.DemandsFor(WorkId), Is.EquivalentTo(new[] { docs }));
		});
	}

	[Test]
	public void After_a_failed_refresh_only_the_real_changes_fire()
	{
		Bind(GitHubEventIds.NewIssue);
		Bind(GitHubEventIds.NewNotification);
		var issues = GitHubTriggerDemands.Issues(App);
		var known = Issues(Issue(1, 1, _start.AddDays(-1)));
		var thread = Notification("t1", _start.AddHours(-1));
		Feed(WorkId, issues, known, _start);
		Feed(WorkId, GitHubTriggerDemands.Notifications, Notifications(thread), _start);

		Fail(WorkId, issues, known);
		Fail(WorkId, GitHubTriggerDemands.Notifications, Notifications(thread));
		Feed(WorkId,
			issues,
			Issues(Issue(2, 2, _start.AddMinutes(4)), Issue(1, 1, _start.AddDays(-1))),
			_start.AddMinutes(6));
		Feed(WorkId,
			GitHubTriggerDemands.Notifications,
			Notifications(thread, Notification("t2", _start.AddMinutes(5))),
			_start.AddMinutes(6));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.NewIssue, GitHubEventIds.NewNotification }));
	}

	[Test]
	public void A_notification_fires_again_only_when_its_thread_gets_new_activity()
	{
		Bind(GitHubEventIds.NewNotification);
		var demand = GitHubTriggerDemands.Notifications;
		Feed(WorkId, demand, Notifications(Notification("t1", _start.AddHours(-1))), _start);

		Feed(WorkId, demand, Notifications(Notification("t1", _start.AddMinutes(1))), _start.AddMinutes(2));
		Feed(WorkId, demand, Notifications(Notification("t1", _start.AddMinutes(1))), _start.AddMinutes(3));
		Feed(WorkId, demand, Notifications(Notification("t1", _start.AddMinutes(4), false)), _start.AddMinutes(5));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.NewNotification }));
	}

	[Test]
	public void Issue_events_report_closings_and_assignments_once()
	{
		Bind(GitHubEventIds.IssueClosed);
		Bind(GitHubEventIds.IssueAssigned);
		var demand = GitHubTriggerDemands.IssueEvents(App);
		Feed(WorkId, demand, Events(IssueEvent(1, "assigned", 4, _start.AddDays(-2), "octocat")), _start);

		var later = Events(IssueEvent(3, "closed", 4, _start.AddMinutes(2)),
			IssueEvent(2, "assigned", 5, _start.AddMinutes(1), "monalisa"),
			IssueEvent(1, "assigned", 4, _start.AddDays(-2), "octocat"));
		Feed(WorkId, demand, later, _start.AddMinutes(5));
		Feed(WorkId, demand, later, _start.AddMinutes(10));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.IssueAssigned, GitHubEventIds.IssueClosed }));
		Assert.That(_events.Published[0].Payload![GitHubEventPayload.Assignee], Is.EqualTo("monalisa"));
	}

	[Test]
	public void An_old_assigned_issue_receiving_a_comment_fires_nothing_on_the_repository_path()
	{
		Bind(GitHubEventIds.IssueAssigned);
		var demand = GitHubTriggerDemands.IssueEvents(App);
		var events = Events(IssueEvent(1, "assigned", 4, _start.AddDays(-2), "octocat"));
		Feed(WorkId, demand, events, _start);

		Feed(WorkId, demand, events, _start.AddMinutes(5));

		Assert.That(_events.Published, Is.Empty);
	}

	[Test]
	public void An_old_assigned_issue_receiving_a_comment_fires_nothing_on_the_account_path()
	{
		_hub.Replace([Account(WorkId, "octocat")]);
		Bind(GitHubEventIds.IssueAssigned, (GitHubEventPayload.Account, WorkId));
		var search = GitHubTriggerDemands.Assigned;
		Feed(WorkId, search, Search(SearchItem("I_new", 2)), _start);

		Feed(WorkId, search, Search(SearchItem("I_old", 1), SearchItem("I_new", 2)), _start.AddMinutes(5));
		var timeline = GitHubTriggerDemands.Timeline(App, 1);
		Assert.That(_hub.DemandsFor(WorkId), Does.Contain(timeline));
		Feed(WorkId, timeline, Timeline(Assigned("AE_old", "octocat", _start.AddDays(-30))), _start.AddMinutes(6));

		Assert.Multiple(() =>
		{
			Assert.That(_events.Published, Is.Empty);
			Assert.That(_hub.DemandsFor(WorkId), Does.Not.Contain(timeline));
		});
	}

	[Test]
	public void An_assignment_to_the_account_found_by_search_fires_once()
	{
		_hub.Replace([Account(WorkId, "octocat")]);
		Bind(GitHubEventIds.IssueAssigned, (GitHubEventPayload.Account, WorkId));
		var search = GitHubTriggerDemands.Assigned;
		Feed(WorkId, search, Search(), _start);

		Feed(WorkId, search, Search(SearchItem("I_3", 3)), _start.AddMinutes(5));
		Feed(WorkId,
			GitHubTriggerDemands.Timeline(App, 3),
			Timeline(Assigned("AE_1", "monalisa", _start.AddMinutes(1)),
				Assigned("AE_2", "octocat", _start.AddMinutes(2))),
			_start.AddMinutes(6));
		Feed(WorkId, search, Search(SearchItem("I_3", 3)), _start.AddMinutes(10));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.IssueAssigned }));
		Assert.That(_events.Published[0].Payload![GitHubEventPayload.Assignee], Is.EqualTo("octocat"));
	}

	[Test]
	public void A_review_request_for_the_account_fires_once()
	{
		Bind(GitHubEventIds.ReviewRequested, (GitHubEventPayload.Account, WorkId));
		var search = GitHubTriggerDemands.Review;
		Feed(WorkId, search, Search(), _start);

		Feed(WorkId, search, Search(SearchItem("PR_8", 8, true)), _start.AddMinutes(5));
		Feed(WorkId,
			GitHubTriggerDemands.Timeline(App, 8),
			Timeline(ReviewRequested("RR_1", "octocat", _start.AddMinutes(3))),
			_start.AddMinutes(6));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.ReviewRequested }));
		Assert.That(_events.Published[0].Payload![GitHubEventPayload.Number], Is.EqualTo(8L));
	}

	[Test]
	public void A_review_request_for_several_of_the_accounts_teams_fires_once()
	{
		Bind(GitHubEventIds.ReviewRequested, (GitHubEventPayload.Account, WorkId));
		var search = GitHubTriggerDemands.Review;
		Feed(WorkId, search, Search(), _start);

		Feed(WorkId, search, Search(SearchItem("PR_9", 9, true)), _start.AddMinutes(5));
		Feed(WorkId,
			GitHubTriggerDemands.Timeline(App, 9),
			Timeline(ReviewRequested("RR_2", "core-team", _start.AddMinutes(3), true),
				ReviewRequested("RR_3", "docs-team", _start.AddMinutes(3), true)),
			_start.AddMinutes(6));
		Feed(WorkId, search, Search(SearchItem("PR_9", 9, true)), _start.AddMinutes(10));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.ReviewRequested }));
	}

	[Test]
	public void A_merged_pull_request_fires_once()
	{
		Bind(GitHubEventIds.PullRequestMerged);
		var demand = GitHubTriggerDemands.Merged(App);
		Feed(WorkId, demand, Pulls(Pull(1, 1, _start.AddDays(-1))), _start);

		var later = Pulls(Pull(2, 2, _start.AddMinutes(2)), Pull(3, 3, null), Pull(1, 1, _start.AddDays(-1)));
		Feed(WorkId, demand, later, _start.AddMinutes(5));
		Feed(WorkId, demand, later, _start.AddMinutes(10));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.PullRequestMerged }));
	}

	[Test]
	public void A_published_release_fires_once_and_a_draft_never()
	{
		Bind(GitHubEventIds.NewRelease);
		var demand = GitHubTriggerDemands.Releases(App);
		Feed(WorkId, demand, Releases(Release(1, "v1", _start.AddDays(-1))), _start);

		var later = Releases(Release(3, "v3-draft", null, true),
			Release(2, "v2-rc", _start.AddMinutes(2), prerelease: true),
			Release(1, "v1", _start.AddDays(-1)));
		Feed(WorkId, demand, later, _start.AddMinutes(5));
		Feed(WorkId, demand, later, _start.AddMinutes(10));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.NewRelease }));
		Assert.That(_events.Published[0].Payload![GitHubEventPayload.ReleaseType], Is.EqualTo("prerelease"));
	}

	[Test]
	public void A_deployment_status_change_fires_once_with_the_previous_state()
	{
		Bind(GitHubEventIds.DeploymentStatusChanged);
		var demand = GitHubTriggerDemands.Deployments(App, null);
		Feed(WorkId,
			demand,
			Deployments(Deployment(1, "production", 11, "in_progress", _start.AddMinutes(-2))),
			_start);

		var later = Deployments(Deployment(1, "production", 12, "success", _start.AddMinutes(2)));
		Feed(WorkId, demand, later, _start.AddMinutes(5));
		Feed(WorkId, demand, later, _start.AddMinutes(10));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.DeploymentStatusChanged }));
		var payload = _events.Published[0].Payload!;
		Assert.Multiple(() =>
		{
			Assert.That(payload[GitHubEventPayload.State], Is.EqualTo("success"));
			Assert.That(payload[GitHubEventPayload.PreviousState], Is.EqualTo("in_progress"));
		});
	}

	[Test]
	public void A_trigger_added_while_a_widget_already_shows_the_data_reports_the_next_change()
	{
		var demand = GitHubTriggerDemands.Deployments(App, null);
		using var widget = _hub.Subscribe(WorkId, demand);
		Feed(WorkId,
			demand,
			Deployments(Deployment(1, "production", 11, "in_progress", _start.AddMinutes(-2))),
			_start);

		Bind(GitHubEventIds.DeploymentStatusChanged);
		Feed(WorkId,
			demand,
			Deployments(Deployment(1, "production", 12, "failure", _start.AddMinutes(2))),
			_start.AddMinutes(5));

		Assert.Multiple(() =>
		{
			Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.DeploymentStatusChanged }));
			Assert.That(_events.Published.Select(published => published.Payload![GitHubEventPayload.PreviousState]),
				Is.EqualTo(new[] { "in_progress" }));
		});
	}

	[Test]
	public void A_new_security_alert_fires_once()
	{
		Bind(GitHubEventIds.NewSecurityAlert, (GitHubEventPayload.Tool, "dependabot"));
		var demand = GitHubTriggerDemands.Alerts(App, "dependabot");
		Assert.That(_hub.DemandsFor(WorkId), Is.EquivalentTo(new[] { demand }));
		Feed(WorkId, demand, Alerts(Alert(1, _start.AddDays(-1))), _start);

		var later = Alerts(Alert(2, _start.AddMinutes(2)), Alert(1, _start.AddDays(-1)));
		Feed(WorkId, demand, later, _start.AddMinutes(5));
		Feed(WorkId, demand, later, _start.AddMinutes(10));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.NewSecurityAlert }));
	}

	[Test]
	public void A_run_in_progress_at_startup_reports_only_its_completion_once()
	{
		BindWorkflows();
		var newest = RunsDemand(App, null);
		Feed(WorkId,
			newest,
			Runs(Run(10, 1, "in_progress", null, _start.AddMinutes(-5), _start.AddMinutes(-1))),
			_start);

		var finished = Runs(Run(10, 1, "completed", "success", _start.AddMinutes(-5), _start.AddMinutes(3)));
		Feed(WorkId, newest, finished, _start.AddMinutes(5));
		Feed(WorkId, newest, finished, _start.AddMinutes(10));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.WorkflowCompleted }));
	}

	[Test]
	public void A_run_that_starts_and_finishes_between_two_refreshes_reports_both()
	{
		BindWorkflows();
		var newest = RunsDemand(App, null);
		Feed(WorkId, newest, Runs(), _start);

		Feed(WorkId,
			newest,
			Runs(Run(20, 1, "completed", "failure", _start.AddMinutes(1), _start.AddMinutes(3))),
			_start.AddMinutes(5));

		Assert.That(Fired(),
			Is.EqualTo(new[]
			{
				GitHubEventIds.WorkflowStarted, GitHubEventIds.WorkflowCompleted, GitHubEventIds.WorkflowFailed
			}));
	}

	[Test]
	public void A_run_that_started_before_another_trigger_began_watching_still_reports_its_start()
	{
		BindWorkflows();
		Feed(WorkId, RunsDemand(App, null), Runs(), _start);

		var started = Run(30, 1, "in_progress", null, _start.AddMinutes(1), _start.AddMinutes(1));
		Feed(WorkId, RunsDemand(App, "in_progress"), Runs(started), _start.AddMinutes(2));
		Feed(WorkId, RunsDemand(App, null), Runs(started), _start.AddMinutes(5));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.WorkflowStarted }));
	}

	[Test]
	public void A_rerun_of_an_old_run_reports_its_start_and_its_completion()
	{
		BindWorkflows();
		var running = RunsDemand(App, "in_progress");
		Feed(WorkId, RunsDemand(App, null), Runs(), _start);
		Feed(WorkId, running, Runs(), _start);

		var rerun = Run(5, 2, "in_progress", null, _start.AddMinutes(1), _start.AddMinutes(1), _start.AddDays(-20));
		Feed(WorkId, running, Runs(rerun), _start.AddMinutes(5));
		Feed(WorkId, running, Runs(), _start.AddMinutes(10));
		var watched = GitHubTriggerDemands.Run(App, 5);
		Assert.That(_hub.DemandsFor(WorkId), Does.Contain(watched));
		Feed(WorkId,
			watched,
			rerun with { Status = "completed", Conclusion = "success", UpdatedAt = _start.AddMinutes(8) },
			_start.AddMinutes(12));

		Assert.Multiple(() =>
		{
			Assert.That(Fired(),
				Is.EqualTo(new[] { GitHubEventIds.WorkflowStarted, GitHubEventIds.WorkflowCompleted }));
			Assert.That(_events.Published[0].Payload![GitHubEventPayload.Attempt], Is.EqualTo(2));
			Assert.That(_hub.DemandsFor(WorkId), Does.Not.Contain(watched));
		});
	}

	[Test]
	public void A_rerun_requested_through_an_action_and_finished_within_one_interval_reports_both()
	{
		BindWorkflows();
		var old = Run(5, 1, "completed", "failure", _start.AddDays(-1), _start.AddDays(-1));
		Feed(WorkId, RunsDemand(App, null), Runs(old), _start);

		_triggers.WatchRun(WorkId, App, 5);
		Feed(WorkId,
			GitHubTriggerDemands.Run(App, 5),
			old with
			{
				RunAttempt = 2,
				Conclusion = "success",
				RunStartedAt = _start.AddMinutes(1),
				UpdatedAt = _start.AddMinutes(2)
			},
			_start.AddMinutes(3));

		Assert.That(Fired(), Is.EqualTo(new[] { GitHubEventIds.WorkflowStarted, GitHubEventIds.WorkflowCompleted }));
	}

	[Test]
	public void An_unset_account_reacts_to_every_account()
	{
		Bind(GitHubEventIds.NewIssue);
		var demand = GitHubTriggerDemands.Issues(Site);
		Feed(HomeId, demand, Issues(), _start);

		Feed(HomeId, demand, Issues(Issue(1, 1, _start.AddMinutes(1))), _start.AddMinutes(5));

		var payload = _events.Published.Single().Payload!;
		Assert.Multiple(() =>
		{
			Assert.That(payload[GitHubEventPayload.Account], Is.EqualTo(HomeId));
			Assert.That(payload[GitHubEventPayload.AccountLogin], Is.EqualTo("hubot"));
			Assert.That(payload[GitHubEventPayload.Repository], Is.EqualTo(Site));
		});
	}

	[Test]
	public void A_bound_repository_adds_its_demand_until_the_binding_goes_away()
	{
		_hub.Replace([Account(WorkId, "octocat")]);
		var literal = Bind(GitHubEventIds.NewRelease, (GitHubEventPayload.Repository, "octo/extra"));
		var resolved = new EventBinding
		{
			EventId = GitHubEventIds.NewRelease,
			Parameters = new Dictionary<string, EventBindingValue>
			{
				[GitHubEventPayload.Repository] = new(JsonSerializer.SerializeToElement("{{ repo }}"), "==")
				{
					ResolvedValue = JsonSerializer.SerializeToElement("octo/variable")
				}
			}
		};
		_events.Bindings.Add(resolved);
		_events.RaiseBindingsChanged();
		var before = _hub.DemandsFor(WorkId);

		_events.Bindings.Remove(literal);
		_events.Bindings.Remove(resolved);
		_events.RaiseBindingsChanged();

		Assert.Multiple(() =>
		{
			Assert.That(before,
				Is.EquivalentTo(new[]
				{
					GitHubTriggerDemands.Releases("octo/extra"), GitHubTriggerDemands.Releases("octo/variable")
				}));
			Assert.That(_hub.DemandsFor(WorkId), Is.Empty);
		});
	}

	[Test]
	public void Status_transitions_of_components_and_incidents_fire_once_each()
	{
		Bind(GitHubEventIds.StatusChanged);
		var demand = GitHubDemand.Status;
		Feed(GitHubHub.GlobalEntryId, demand, Summary([Component("api", "operational")], []), _start);

		var investigating = Summary([Component("api", "degraded_performance")], [Incident("inc", "investigating")]);
		Feed(GitHubHub.GlobalEntryId, demand, investigating, _start.AddMinutes(5));
		Feed(GitHubHub.GlobalEntryId, demand, investigating, _start.AddMinutes(10));
		Feed(GitHubHub.GlobalEntryId,
			demand,
			Summary([Component("api", "degraded_performance")], [Incident("inc", "identified")]),
			_start.AddMinutes(15));
		Feed(GitHubHub.GlobalEntryId, demand, Summary([Component("api", "operational")], []), _start.AddMinutes(20));

		var statuses = _events.Published.Select(published => (
				published.Payload![GitHubEventPayload.Kind],
				published.Payload[GitHubEventPayload.Status],
				published.Payload[GitHubEventPayload.PreviousStatus]))
			.ToList();
		Assert.That(statuses,
			Is.EqualTo(new (object?, object?, object?)[]
			{
				("component", "degraded_performance", "operational"),
				("incident", "investigating", ""),
				("incident", "identified", "investigating"),
				("component", "operational", "degraded_performance"),
				("incident", "resolved", "identified")
			}));
	}

	private EventBinding Bind(string eventId, params (string Name, string Value)[] parameters)
	{
		var binding = new EventBinding
		{
			EventId = eventId,
			Parameters = parameters.ToDictionary(parameter => parameter.Name,
				parameter => new EventBindingValue(JsonSerializer.SerializeToElement(parameter.Value), "=="))
		};
		_events.Bindings.Add(binding);
		_triggers.Attach(_events);
		return binding;
	}

	private void BindWorkflows()
	{
		_hub.Replace([Account(WorkId, "octocat", App)]);
		Bind(GitHubEventIds.WorkflowStarted);
		Bind(GitHubEventIds.WorkflowCompleted);
		Bind(GitHubEventIds.WorkflowFailed);
	}

	private void Feed(string entryId, GitHubDemand demand, object data, DateTimeOffset date)
	{
		_hub.Publish(entryId, demand, new GitHubDemandResult { Data = data, FetchedAt = date });
	}

	private void Fail(string entryId, GitHubDemand demand, object previous)
	{
		_hub.Publish(entryId,
			demand,
			new GitHubDemandResult
			{
				Data = previous,
				Failure = new GitHubFailure(GitHubFailureKind.Unreachable),
				Stale = true,
				FetchedAt = _start
			});
	}

	private string[] Fired()
	{
		return [.. _events.Published.Select(published => published.EventId)];
	}

	private static GitHubAccountSnapshot Account(string entryId, string login, params string[] repositories)
	{
		return new GitHubAccountSnapshot
		{
			EntryId = entryId,
			Title = login,
			VariableKey = login,
			Endpoints = GitHubEndpoints.GitHubCom,
			Login = login,
			Repositories = GitHubList.From(repositories),
			Connection = GitHubConnection.Connected
		};
	}

	private static GitHubDemand RunsDemand(string repository, string? status)
	{
		return GitHubTriggerDemands.Runs(repository, null)
			.Single(demand => demand.Params.State == status);
	}

	private static GitHubList<GitHubIssue> Issues(params GitHubIssue[] issues)
	{
		return GitHubList.From(issues);
	}

	private static GitHubIssue Issue(long id, long number, DateTimeOffset created, bool pullRequest = false)
	{
		return new GitHubIssue
		{
			Id = id,
			Number = number,
			Title = $"Item {number}",
			Url = $"https://github.com/{App}/issues/{number}",
			IsPullRequest = pullRequest,
			Author = "monalisa",
			CreatedAt = created,
			UpdatedAt = created
		};
	}

	private static GitHubList<GitHubIssueEvent> Events(params GitHubIssueEvent[] events)
	{
		return GitHubList.From(events);
	}

	private static GitHubIssueEvent IssueEvent(
		long id,
		string name,
		long number,
		DateTimeOffset created,
		string? assignee = null)
	{
		return new GitHubIssueEvent
		{
			Id = id,
			Event = name,
			Actor = "monalisa",
			Assignee = assignee,
			IssueNumber = number,
			IssueTitle = $"Item {number}",
			CreatedAt = created
		};
	}

	private static GitHubList<GitHubPullRequest> Pulls(params GitHubPullRequest[] pulls)
	{
		return GitHubList.From(pulls);
	}

	private static GitHubPullRequest Pull(long id, long number, DateTimeOffset? merged)
	{
		return new GitHubPullRequest
		{
			Id = id,
			Number = number,
			Title = $"Change {number}",
			Url = $"https://github.com/{App}/pull/{number}",
			State = "closed",
			ClosedAt = merged ?? _start.AddMinutes(1),
			UpdatedAt = merged ?? _start.AddMinutes(1),
			MergedAt = merged
		};
	}

	private static GitHubList<GitHubRelease> Releases(params GitHubRelease[] releases)
	{
		return GitHubList.From(releases);
	}

	private static GitHubRelease Release(
		long id,
		string tag,
		DateTimeOffset? published,
		bool draft = false,
		bool prerelease = false)
	{
		return new GitHubRelease
		{
			Id = id,
			TagName = tag,
			Draft = draft,
			Prerelease = prerelease,
			PublishedAt = published
		};
	}

	private static GitHubList<GitHubDeployment> Deployments(params GitHubDeployment[] deployments)
	{
		return GitHubList.From(deployments);
	}

	private static GitHubDeployment Deployment(
		long id,
		string environment,
		long statusId,
		string state,
		DateTimeOffset statusCreated)
	{
		return new GitHubDeployment
		{
			Id = id,
			Environment = environment,
			CreatedAt = _start.AddHours(-1),
			LatestStatus = new GitHubDeploymentStatus { Id = statusId, State = state, CreatedAt = statusCreated }
		};
	}

	private static GitHubList<GitHubSecurityAlert> Alerts(params GitHubSecurityAlert[] alerts)
	{
		return GitHubList.From(alerts);
	}

	private static GitHubSecurityAlert Alert(long number, DateTimeOffset created)
	{
		return new GitHubSecurityAlert { Number = number, Tool = "dependabot", CreatedAt = created };
	}

	private static GitHubNotifications Notifications(params GitHubNotification[] notifications)
	{
		return new GitHubNotifications(GitHubList.From(notifications));
	}

	private static GitHubNotification Notification(string id, DateTimeOffset updated, bool unread = true)
	{
		return new GitHubNotification
		{
			Id = id,
			Repository = App,
			Title = "Thread " + id,
			SubjectType = "Issue",
			Unread = unread,
			UpdatedAt = updated
		};
	}

	private static GitHubWorkflowRuns Runs(params GitHubWorkflowRun[] runs)
	{
		return new GitHubWorkflowRuns(runs.Length, GitHubList.From(runs));
	}

	private static GitHubWorkflowRun Run(
		long id,
		int attempt,
		string status,
		string? conclusion,
		DateTimeOffset started,
		DateTimeOffset updated,
		DateTimeOffset? created = null)
	{
		return new GitHubWorkflowRun
		{
			Id = id,
			Name = "CI",
			Path = ".github/workflows/ci.yml",
			Status = status,
			Conclusion = conclusion,
			RunAttempt = attempt,
			Branch = "main",
			CreatedAt = created ?? started,
			RunStartedAt = started,
			UpdatedAt = updated
		};
	}

	private static GitHubIssueSearch Search(params GitHubIssueItem[] items)
	{
		return new GitHubIssueSearch(items.Length, GitHubList.From(items));
	}

	private static GitHubIssueItem SearchItem(string id, long number, bool pullRequest = false)
	{
		return new GitHubIssueItem
		{
			Id = id,
			Number = number,
			Title = $"Item {number}",
			Url = $"https://github.com/{App}/issues/{number}",
			Repository = App,
			IsPullRequest = pullRequest
		};
	}

	private static GitHubList<GitHubTimelineEvent> Timeline(params GitHubTimelineEvent[] entries)
	{
		return GitHubList.From(entries);
	}

	private static GitHubTimelineEvent Assigned(string id, string assignee, DateTimeOffset created)
	{
		return new GitHubTimelineEvent
		{
			Id = id,
			Type = "AssignedEvent",
			Actor = "monalisa",
			Subject = assignee,
			CreatedAt = created
		};
	}

	private static GitHubTimelineEvent ReviewRequested(
		string id,
		string reviewer,
		DateTimeOffset created,
		bool team = false)
	{
		return new GitHubTimelineEvent
		{
			Id = id,
			Type = "ReviewRequestedEvent",
			Actor = "monalisa",
			Subject = reviewer,
			SubjectIsTeam = team,
			CreatedAt = created
		};
	}

	private static GitHubStatusSummary Summary(GitHubStatusComponent[] components, GitHubStatusIncident[] incidents)
	{
		return new GitHubStatusSummary
		{
			Indicator = "minor",
			Components = GitHubList.From(components),
			Incidents = GitHubList.From(incidents)
		};
	}

	private static GitHubStatusComponent Component(string id, string status)
	{
		return new GitHubStatusComponent(id, id.ToUpperInvariant(), status);
	}

	private static GitHubStatusIncident Incident(string id, string status)
	{
		return new GitHubStatusIncident { Id = id, Name = "Degraded API", Status = status };
	}
}
