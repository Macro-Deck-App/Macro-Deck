using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeckHost.Integrations.GitHub.Auth;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Protocol;

internal sealed partial class GitHubClient
{
	public async Task<GitHubResponse<GitHubViewer>> GetViewerAsync(CancellationToken cancellationToken)
	{
		var response = await GetAsync("user", GitHubRateBucket.Core, cancellationToken);
		using var document = Parse(response.Body, "user");
		var root = document.RootElement;
		if (GitHubJson.String(root, "login") is not { Length: > 0 } login)
		{
			throw Invalid("user");
		}

		var viewer = new GitHubViewer
		{
			Login = login,
			Name = GitHubJson.String(root, "name"),
			Id = GitHubJson.Long(root, "id") ?? 0,
			AvatarUrl = GitHubJson.String(root, "avatar_url"),
			Url = GitHubJson.String(root, "html_url"),
			Scopes = response.Scopes is null
				? GitHubGrantedScopes.Unknown
				: GitHubGrantedScopes.Of(response.Scopes.Split(','))
		};
		return new GitHubResponse<GitHubViewer>(viewer, response.Date) { NotModified = response.NotModified };
	}

	public async Task<GitHubResponse<GitHubList<GitHubIssue>>> GetIssuesAsync(
		string repository,
		GitHubIssueQuery query,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(query);

		var path = $"{Repo(repository)}/issues?state={Escape(query.State)}&sort={Escape(query.Sort)}&direction=desc";
		if (query.Since is { } since)
		{
			var stamp = since.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
			path += "&since=" + Escape(stamp);
		}

		var page = await GetPagedAsync(path, null, query.Limit, GitHubRateBucket.Core, cancellationToken);
		return Response(GitHubList.From(page.Items.Select(ParseIssue).OfType<GitHubIssue>()), page);
	}

	public async Task<GitHubResponse<GitHubList<GitHubPullRequest>>> GetPullRequestsAsync(
		string repository,
		string state,
		string sort,
		int limit,
		CancellationToken cancellationToken)
	{
		var path = $"{Repo(repository)}/pulls?state={Escape(state)}&sort={Escape(sort)}&direction=desc";
		var page = await GetPagedAsync(path,
			null,
			limit,
			GitHubRateBucket.Core,
			cancellationToken);
		return Response(GitHubList.From(page.Items.Select(ParsePullRequest).OfType<GitHubPullRequest>()), page);
	}

	public async Task<GitHubResponse<GitHubList<GitHubIssueEvent>>> GetIssueEventsAsync(
		string repository,
		int limit,
		CancellationToken cancellationToken)
	{
		var page = await GetPagedAsync($"{Repo(repository)}/issues/events",
			null,
			limit,
			GitHubRateBucket.Core,
			cancellationToken);
		return Response(GitHubList.From(page.Items.Select(ParseIssueEvent).OfType<GitHubIssueEvent>()), page);
	}

	public async Task<GitHubResponse<GitHubList<GitHubWorkflow>>> GetWorkflowsAsync(
		string repository,
		CancellationToken cancellationToken)
	{
		var page = await GetPagedAsync($"{Repo(repository)}/actions/workflows",
			"workflows",
			100,
			GitHubRateBucket.Core,
			cancellationToken);
		return Response(GitHubList.From(page.Items.Select(item => new GitHubWorkflow(GitHubJson.Long(item, "id") ?? 0,
				GitHubJson.String(item, "name") ?? string.Empty,
				GitHubJson.String(item, "path") ?? string.Empty,
				GitHubJson.String(item, "state") ?? string.Empty,
				GitHubJson.String(item, "html_url")))),
			page);
	}

	public async Task<GitHubResponse<GitHubWorkflowRuns>> GetWorkflowRunsAsync(
		string repository,
		string? workflow,
		string? status,
		string? branch,
		int limit,
		CancellationToken cancellationToken)
	{
		var path = workflow is { Length: > 0 }
			? $"{Repo(repository)}/actions/workflows/{Escape(workflow)}/runs"
			: $"{Repo(repository)}/actions/runs";
		path += string.Create(CultureInfo.InvariantCulture, $"?per_page={Math.Clamp(limit, 1, 100)}");
		if (status is { Length: > 0 })
		{
			path += "&status=" + Escape(status);
		}

		if (branch is { Length: > 0 })
		{
			path += "&branch=" + Escape(branch);
		}

		var response = await GetAsync(path, GitHubRateBucket.Core, cancellationToken);
		using var document = Parse(response.Body, path);
		var root = document.RootElement;
		var runs = new GitHubWorkflowRuns(GitHubJson.Long(root, "total_count") ?? 0,
			GitHubList.From(GitHubJson.Array(root, "workflow_runs").Select(ParseRun).OfType<GitHubWorkflowRun>()));
		return new GitHubResponse<GitHubWorkflowRuns>(runs, response.Date) { NotModified = response.NotModified };
	}

	public async Task<GitHubResponse<GitHubWorkflowRun>> GetWorkflowRunAsync(
		string repository,
		long runId,
		CancellationToken cancellationToken)
	{
		var path = $"{Repo(repository)}/actions/runs/{runId.ToString(CultureInfo.InvariantCulture)}";
		var response = await GetAsync(path, GitHubRateBucket.Core, cancellationToken);
		using var document = Parse(response.Body, path);
		return new GitHubResponse<GitHubWorkflowRun>(ParseRun(document.RootElement) ?? throw Invalid(path),
			response.Date) { NotModified = response.NotModified };
	}

	public async Task<GitHubResponse<GitHubNotifications>> GetNotificationsAsync(
		bool all,
		string? repository,
		int limit,
		CancellationToken cancellationToken)
	{
		var path = (repository is { Length: > 0 } ? $"{Repo(repository)}/notifications" : "notifications")
			+ (all ? "?all=true" : "?all=false");
		var page = await GetPagedAsync(path, null, limit, GitHubRateBucket.Core, cancellationToken);
		var notifications = new GitHubNotifications(
			GitHubList.From(page.Items.Select(ParseNotification).OfType<GitHubNotification>()));
		return Response(notifications, page);
	}

	public async Task<GitHubResponse<GitHubRepository>> GetRepositoryAsync(
		string repository,
		CancellationToken cancellationToken)
	{
		var path = Repo(repository);
		var response = await GetAsync(path, GitHubRateBucket.Core, cancellationToken);
		GitHubRepository parsed;
		using (var document = Parse(response.Body, path))
		{
			var root = document.RootElement;
			parsed = new GitHubRepository
			{
				FullName = GitHubJson.String(root, "full_name") ?? repository,
				Description = GitHubJson.String(root, "description"),
				Url = GitHubJson.String(root, "html_url"),
				Private = GitHubJson.Bool(root, "private"),
				DefaultBranch = GitHubJson.String(root, "default_branch"),
				Language = GitHubJson.String(root, "language"),
				Stars = GitHubJson.Long(root, "stargazers_count") ?? 0,
				Forks = GitHubJson.Long(root, "forks_count") ?? 0,
				Watchers = GitHubJson.Long(root, "subscribers_count") ?? 0,
				PushedAt = GitHubJson.Date(root, "pushed_at")
			};
		}

		var (openIssues, openPullRequests) = await OpenCountsAsync(repository, cancellationToken);
		return new GitHubResponse<GitHubRepository>(parsed with
			{
				OpenIssues = openIssues,
				OpenPullRequests = openPullRequests
			},
			response.Date);
	}

	public async Task<string?> GetDefaultBranchAsync(string repository, CancellationToken cancellationToken)
	{
		var path = Repo(repository);
		var response = await GetAsync(path, GitHubRateBucket.Core, cancellationToken);
		using var document = Parse(response.Body, path);
		return GitHubJson.String(document.RootElement, "default_branch");
	}

	public async Task<GitHubResponse<GitHubLatestRelease>> GetLatestReleaseAsync(
		string repository,
		CancellationToken cancellationToken)
	{
		var path = $"{Repo(repository)}/releases/latest";
		RawResponse response;
		try
		{
			response = await GetAsync(path, GitHubRateBucket.Core, cancellationToken);
		}
		catch (GitHubException exception) when (exception.Kind == GitHubFailureKind.NotFound)
		{
			return new GitHubResponse<GitHubLatestRelease>(new GitHubLatestRelease(null), null);
		}

		using var document = Parse(response.Body, path);
		return new GitHubResponse<GitHubLatestRelease>(new GitHubLatestRelease(ParseRelease(document.RootElement)),
			response.Date) { NotModified = response.NotModified };
	}

	public async Task<GitHubResponse<GitHubList<GitHubRelease>>> GetReleasesAsync(
		string repository,
		int limit,
		CancellationToken cancellationToken)
	{
		var page = await GetPagedAsync($"{Repo(repository)}/releases",
			null,
			limit,
			GitHubRateBucket.Core,
			cancellationToken);
		return Response(GitHubList.From(page.Items.Select(ParseRelease).OfType<GitHubRelease>()), page);
	}

	public async Task<GitHubResponse<GitHubList<GitHubCommit>>> GetCommitsAsync(
		string repository,
		string? branch,
		int limit,
		CancellationToken cancellationToken)
	{
		var path = $"{Repo(repository)}/commits"
			+ (branch is { Length: > 0 } ? "?sha=" + Escape(branch) : string.Empty);
		var page = await GetPagedAsync(path, null, limit, GitHubRateBucket.Core, cancellationToken);
		return Response(GitHubList.From(page.Items.Select(item => new GitHubCommit
			{
				Sha = GitHubJson.String(item, "sha") ?? string.Empty,
				Message = GitHubJson.FirstLine(GitHubJson.Path(item, "commit", "message").ValueKind
					== JsonValueKind.String
						? GitHubJson.Path(item, "commit", "message").GetString()
						: null),
				Author = GitHubJson.NestedString(item, "author", "login")
					?? GitHubJson.String(GitHubJson.Path(item, "commit", "author"), "name"),
				Url = GitHubJson.String(item, "html_url"),
				Date = GitHubJson.Date(GitHubJson.Path(item, "commit", "author"), "date")
			})),
			page);
	}

	public async Task<GitHubResponse<GitHubCommitActivity>> GetCommitActivityAsync(
		string repository,
		CancellationToken cancellationToken)
	{
		var path = $"{Repo(repository)}/stats/commit_activity";
		var response = await GetAsync(path, GitHubRateBucket.Core, cancellationToken);
		using var document = Parse(response.Body, path);
		var root = document.RootElement;

		// GitHub answers 202 with an empty body while it computes the statistics in the background.
		if (root.ValueKind != JsonValueKind.Array)
		{
			return new GitHubResponse<GitHubCommitActivity>(new GitHubCommitActivity(true, []), response.Date);
		}

		var weeks = GitHubList.From(root.EnumerateArray()
			.Select(item => new GitHubWeeklyCommits(DateOnly.FromDateTime(DateTimeOffset
					.FromUnixTimeSeconds(GitHubJson.Long(item, "week") ?? 0)
					.UtcDateTime),
				(int)(GitHubJson.Long(item, "total") ?? 0),
				GitHubList.From(GitHubJson.Array(item, "days")
					.Select(day => day.TryGetInt32(out var count) ? count : 0)))));
		return new GitHubResponse<GitHubCommitActivity>(new GitHubCommitActivity(false, weeks), response.Date)
		{
			NotModified = response.NotModified
		};
	}

	public async Task<GitHubResponse<GitHubList<GitHubEvent>>> GetRepositoryEventsAsync(
		string repository,
		int limit,
		CancellationToken cancellationToken)
	{
		var page = await GetPagedAsync($"{Repo(repository)}/events",
			null,
			limit,
			GitHubRateBucket.Core,
			cancellationToken);
		return Response(GitHubList.From(page.Items.Select(ParseEvent).OfType<GitHubEvent>()), page);
	}

	public async Task<GitHubResponse<GitHubList<GitHubEvent>>> GetReceivedEventsAsync(
		string login,
		int limit,
		CancellationToken cancellationToken)
	{
		var page = await GetPagedAsync($"users/{Escape(login)}/received_events",
			null,
			limit,
			GitHubRateBucket.Core,
			cancellationToken);
		return Response(GitHubList.From(page.Items.Select(ParseEvent).OfType<GitHubEvent>()), page);
	}

	public async Task<GitHubResponse<GitHubList<GitHubDeployment>>> GetDeploymentsAsync(
		string repository,
		string? environment,
		int limit,
		CancellationToken cancellationToken)
	{
		var path = $"{Repo(repository)}/deployments"
			+ (environment is { Length: > 0 } ? "?environment=" + Escape(environment) : string.Empty);
		var page = await GetPagedAsync(path, null, limit, GitHubRateBucket.Core, cancellationToken);
		var deployments = new List<GitHubDeployment>();
		var newestPerEnvironment = page.Items
			.GroupBy(item => GitHubJson.String(item, "environment") ?? string.Empty, StringComparer.Ordinal)
			.Select(group => group.First());
		foreach (var item in newestPerEnvironment)
		{
			var id = GitHubJson.Long(item, "id") ?? 0;
			var statuses = await GetDeploymentStatusesAsync(repository, id, 1, cancellationToken);
			deployments.Add(new GitHubDeployment
			{
				Id = id,
				Environment = GitHubJson.String(item, "environment") ?? string.Empty,
				Ref = GitHubJson.String(item, "ref"),
				Sha = GitHubJson.String(item, "sha"),
				Creator = GitHubJson.NestedString(item, "creator", "login"),
				CreatedAt = GitHubJson.Date(item, "created_at"),
				LatestStatus = statuses.Data.Count > 0 ? statuses.Data[0] : null
			});
		}

		return new GitHubResponse<GitHubList<GitHubDeployment>>(GitHubList.From(deployments), page.Date);
	}

	public async Task<GitHubResponse<GitHubList<GitHubDeploymentStatus>>> GetDeploymentStatusesAsync(
		string repository,
		long deploymentId,
		int limit,
		CancellationToken cancellationToken)
	{
		var page = await GetPagedAsync(
			$"{Repo(repository)}/deployments/{deploymentId.ToString(CultureInfo.InvariantCulture)}/statuses",
			null,
			limit,
			GitHubRateBucket.Core,
			cancellationToken);
		return Response(GitHubList.From(page.Items.Select(item => new GitHubDeploymentStatus
			{
				Id = GitHubJson.Long(item, "id") ?? 0,
				State = GitHubJson.String(item, "state") ?? string.Empty,
				Description = GitHubJson.String(item, "description"),
				Url = GitHubJson.String(item, "environment_url") ?? GitHubJson.String(item, "log_url"),
				CreatedAt = GitHubJson.Date(item, "created_at")
			})),
			page);
	}

	public async Task<GitHubResponse<GitHubList<GitHubEnvironment>>> GetEnvironmentsAsync(
		string repository,
		CancellationToken cancellationToken)
	{
		var page = await GetPagedAsync($"{Repo(repository)}/environments",
			"environments",
			100,
			GitHubRateBucket.Core,
			cancellationToken);
		return Response(GitHubList.From(page.Items.Select(item => new GitHubEnvironment(
				GitHubJson.String(item, "name") ?? string.Empty,
				GitHubJson.String(item, "html_url"),
				GitHubJson.Date(item, "updated_at")))),
			page);
	}

	public Task<GitHubResponse<GitHubList<GitHubSecurityAlert>>> GetDependabotAlertsAsync(
		string repository,
		int limit,
		CancellationToken cancellationToken)
	{
		return AlertsAsync($"{Repo(repository)}/dependabot/alerts?state=open",
			"dependabot",
			limit,
			item => (GitHubJson.String(GitHubJson.Property(item, "security_advisory"), "severity"),
				GitHubJson.String(GitHubJson.Property(item, "security_advisory"), "summary"),
				GitHubJson.String(GitHubJson.Path(item, "dependency", "package"), "name")),
			cancellationToken);
	}

	public Task<GitHubResponse<GitHubList<GitHubSecurityAlert>>> GetCodeScanningAlertsAsync(
		string repository,
		int limit,
		CancellationToken cancellationToken)
	{
		return AlertsAsync($"{Repo(repository)}/code-scanning/alerts?state=open",
			"code-scanning",
			limit,
			item => (GitHubJson.String(GitHubJson.Property(item, "rule"), "security_severity_level")
				?? GitHubJson.String(GitHubJson.Property(item, "rule"), "severity"),
				GitHubJson.String(GitHubJson.Property(item, "rule"), "description"),
				null),
			cancellationToken);
	}

	public Task<GitHubResponse<GitHubList<GitHubSecurityAlert>>> GetSecretScanningAlertsAsync(
		string repository,
		int limit,
		CancellationToken cancellationToken)
	{
		return AlertsAsync($"{Repo(repository)}/secret-scanning/alerts?state=open",
			"secret-scanning",
			limit,
			item => (null, GitHubJson.String(item, "secret_type_display_name"), null),
			cancellationToken);
	}

	public async Task<GitHubResponse<GitHubComparison>> CompareAsync(
		string repository,
		string baseRef,
		string headRef,
		CancellationToken cancellationToken)
	{
		var path = $"{Repo(repository)}/compare/{Escape(baseRef)}...{Escape(headRef)}?per_page=1";
		var response = await GetAsync(path, GitHubRateBucket.Core, cancellationToken);
		using var document = Parse(response.Body, path);
		var root = document.RootElement;
		return new GitHubResponse<GitHubComparison>(new GitHubComparison(
				GitHubJson.String(root, "status") ?? string.Empty,
				(int)(GitHubJson.Long(root, "ahead_by") ?? 0),
				(int)(GitHubJson.Long(root, "behind_by") ?? 0),
				(int)(GitHubJson.Long(root, "total_commits") ?? 0),
				GitHubJson.String(root, "html_url")),
			response.Date) { NotModified = response.NotModified };
	}

	public async Task<GitHubResponse<GitHubCombinedStatus>> GetCombinedStatusAsync(
		string repository,
		string reference,
		CancellationToken cancellationToken)
	{
		var path = $"{Repo(repository)}/commits/{Escape(reference)}/status";
		var response = await GetAsync(path, GitHubRateBucket.Core, cancellationToken);
		using var document = Parse(response.Body, path);
		var root = document.RootElement;
		return new GitHubResponse<GitHubCombinedStatus>(new GitHubCombinedStatus(
				GitHubJson.String(root, "state") ?? string.Empty,
				(int)(GitHubJson.Long(root, "total_count") ?? 0),
				GitHubList.From(GitHubJson.Array(root, "statuses")
					.Select(item => new GitHubCommitStatus(GitHubJson.String(item, "context") ?? string.Empty,
						GitHubJson.String(item, "state") ?? string.Empty,
						GitHubJson.String(item, "description"),
						GitHubJson.String(item, "target_url"))))),
			response.Date) { NotModified = response.NotModified };
	}

	public async Task<GitHubResponse<GitHubCheckRuns>> GetCheckRunsAsync(
		string repository,
		string reference,
		int limit,
		CancellationToken cancellationToken)
	{
		var path = $"{Repo(repository)}/commits/{Escape(reference)}/check-runs"
			+ string.Create(CultureInfo.InvariantCulture, $"?per_page={Math.Clamp(limit, 1, 100)}");
		var response = await GetAsync(path, GitHubRateBucket.Core, cancellationToken);
		using var document = Parse(response.Body, path);
		var root = document.RootElement;
		return new GitHubResponse<GitHubCheckRuns>(new GitHubCheckRuns(GitHubJson.Long(root, "total_count") ?? 0,
				GitHubList.From(GitHubJson.Array(root, "check_runs")
					.Select(item => new GitHubCheckRun(GitHubJson.Long(item, "id") ?? 0,
						GitHubJson.String(item, "name") ?? string.Empty,
						GitHubJson.String(item, "status") ?? string.Empty,
						GitHubJson.String(item, "conclusion"),
						GitHubJson.String(item, "html_url"))))),
			response.Date) { NotModified = response.NotModified };
	}

	public async Task<GitHubResponse<GitHubList<GitHubMilestone>>> GetMilestonesAsync(
		string repository,
		string state,
		int limit,
		CancellationToken cancellationToken)
	{
		var page = await GetPagedAsync($"{Repo(repository)}/milestones?state={Escape(state)}",
			null,
			limit,
			GitHubRateBucket.Core,
			cancellationToken);
		return Response(GitHubList.From(page.Items.Select(item => new GitHubMilestone
			{
				Number = GitHubJson.Long(item, "number") ?? 0,
				Title = GitHubJson.String(item, "title") ?? string.Empty,
				State = GitHubJson.String(item, "state") ?? "open",
				OpenIssues = GitHubJson.Long(item, "open_issues") ?? 0,
				ClosedIssues = GitHubJson.Long(item, "closed_issues") ?? 0,
				DueOn = GitHubJson.Date(item, "due_on"),
				Url = GitHubJson.String(item, "html_url")
			})),
			page);
	}

	public Task<GitHubResponse<GitHubTraffic>> GetTrafficViewsAsync(
		string repository,
		CancellationToken cancellationToken)
	{
		return TrafficAsync($"{Repo(repository)}/traffic/views", "views", cancellationToken);
	}

	public Task<GitHubResponse<GitHubTraffic>> GetTrafficClonesAsync(
		string repository,
		CancellationToken cancellationToken)
	{
		return TrafficAsync($"{Repo(repository)}/traffic/clones", "clones", cancellationToken);
	}

	public async Task<GitHubCreatedIssue> CreateIssueAsync(
		string repository,
		string title,
		string? body,
		IReadOnlyList<string> labels,
		IReadOnlyList<string> assignees,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(labels);
		ArgumentNullException.ThrowIfNull(assignees);

		var request = new JsonObject { ["title"] = title };
		if (!string.IsNullOrEmpty(body))
		{
			request["body"] = body;
		}

		if (labels.Count > 0)
		{
			request["labels"] = new JsonArray([.. labels.Select(label => JsonValue.Create(label))]);
		}

		if (assignees.Count > 0)
		{
			request["assignees"] = new JsonArray([.. assignees.Select(login => JsonValue.Create(login))]);
		}

		var path = $"{Repo(repository)}/issues";
		var response = await SendAsync(HttpMethod.Post, Api(path), GitHubRateBucket.Core, request, cancellationToken);
		using var document = Parse(response.Body, path);
		var root = document.RootElement;
		return new GitHubCreatedIssue(GitHubJson.Long(root, "number") ?? throw Invalid(path),
			GitHubJson.String(root, "html_url") ?? string.Empty);
	}

	public async Task DispatchWorkflowAsync(
		string repository,
		string workflow,
		string reference,
		IReadOnlyDictionary<string, string> inputs,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(inputs);

		var values = new JsonObject();
		foreach (var (name, value) in inputs)
		{
			values[name] = value;
		}

		await SendAsync(HttpMethod.Post,
			Api($"{Repo(repository)}/actions/workflows/{Escape(workflow)}/dispatches"),
			GitHubRateBucket.Core,
			new JsonObject { ["ref"] = reference, ["inputs"] = values },
			cancellationToken);
	}

	public Task RerunWorkflowRunAsync(string repository, long runId, CancellationToken cancellationToken)
	{
		return RunCommandAsync(repository, runId, "rerun", cancellationToken);
	}

	public Task RerunFailedJobsAsync(string repository, long runId, CancellationToken cancellationToken)
	{
		return RunCommandAsync(repository, runId, "rerun-failed-jobs", cancellationToken);
	}

	public Task CancelWorkflowRunAsync(string repository, long runId, CancellationToken cancellationToken)
	{
		return RunCommandAsync(repository, runId, "cancel", cancellationToken);
	}

	public async Task MarkThreadReadAsync(string threadId, CancellationToken cancellationToken)
	{
		await SendAsync(HttpMethod.Patch,
			Api($"notifications/threads/{Escape(threadId)}"),
			GitHubRateBucket.Core,
			null,
			cancellationToken);
	}

	public async Task MarkRepositoryNotificationsReadAsync(string repository, CancellationToken cancellationToken)
	{
		await SendAsync(HttpMethod.Put,
			Api($"{Repo(repository)}/notifications"),
			GitHubRateBucket.Core,
			new JsonObject(),
			cancellationToken);
	}

	public async Task MarkAllNotificationsReadAsync(CancellationToken cancellationToken)
	{
		await SendAsync(HttpMethod.Put,
			Api("notifications"),
			GitHubRateBucket.Core,
			new JsonObject(),
			cancellationToken);
	}

	private async Task RunCommandAsync(
		string repository,
		long runId,
		string command,
		CancellationToken cancellationToken)
	{
		await SendAsync(HttpMethod.Post,
			Api($"{Repo(repository)}/actions/runs/{runId.ToString(CultureInfo.InvariantCulture)}/{command}"),
			GitHubRateBucket.Core,
			new JsonObject(),
			cancellationToken);
	}

	private async Task<GitHubResponse<GitHubList<GitHubSecurityAlert>>> AlertsAsync(
		string path,
		string tool,
		int limit,
		Func<JsonElement, (string? Severity, string? Summary, string? Package)> details,
		CancellationToken cancellationToken)
	{
		var page = await GetPagedAsync(path, null, limit, GitHubRateBucket.Core, cancellationToken);
		return Response(GitHubList.From(page.Items.Select(item =>
			{
				var (severity, summary, package) = details(item);
				return new GitHubSecurityAlert
				{
					Number = GitHubJson.Long(item, "number") ?? 0,
					Tool = tool,
					State = GitHubJson.String(item, "state") ?? "open",
					Severity = severity,
					Summary = summary,
					Package = package,
					Url = GitHubJson.String(item, "html_url"),
					CreatedAt = GitHubJson.Date(item, "created_at")
				};
			})),
			page);
	}

	private async Task<GitHubResponse<GitHubTraffic>> TrafficAsync(
		string path,
		string property,
		CancellationToken cancellationToken)
	{
		var response = await GetAsync(path, GitHubRateBucket.Core, cancellationToken);
		using var document = Parse(response.Body, path);
		var root = document.RootElement;
		return new GitHubResponse<GitHubTraffic>(new GitHubTraffic(GitHubJson.Long(root, "count") ?? 0,
				GitHubJson.Long(root, "uniques") ?? 0,
				GitHubList.From(GitHubJson.Array(root, property)
					.Select(item => new GitHubTrafficDay(GitHubJson.Day(item, "timestamp") ?? default,
						GitHubJson.Long(item, "count") ?? 0,
						GitHubJson.Long(item, "uniques") ?? 0)))),
			response.Date) { NotModified = response.NotModified };
	}

	private static GitHubResponse<T> Response<T>(
		T data,
		(List<JsonElement> Items, DateTimeOffset? Date, bool NotModified, TimeSpan? PollInterval) page)
	{
		return new GitHubResponse<T>(data, page.Date, page.PollInterval) { NotModified = page.NotModified };
	}

	private static GitHubIssue? ParseIssue(JsonElement item)
	{
		if (GitHubJson.Long(item, "id") is not { } id || GitHubJson.Long(item, "number") is not { } number)
		{
			return null;
		}

		return new GitHubIssue
		{
			Id = id,
			Number = number,
			Title = GitHubJson.String(item, "title") ?? string.Empty,
			Url = GitHubJson.String(item, "html_url") ?? string.Empty,
			State = GitHubJson.String(item, "state") ?? "open",
			IsPullRequest = GitHubJson.Property(item, "pull_request").ValueKind == JsonValueKind.Object,
			Author = GitHubJson.NestedString(item, "user", "login"),
			Assignees = GitHubJson.Logins(GitHubJson.Property(item, "assignees")),
			Labels = GitHubJson.Labels(GitHubJson.Property(item, "labels")),
			CreatedAt = GitHubJson.Date(item, "created_at"),
			UpdatedAt = GitHubJson.Date(item, "updated_at"),
			ClosedAt = GitHubJson.Date(item, "closed_at")
		};
	}

	private static GitHubPullRequest? ParsePullRequest(JsonElement item)
	{
		if (GitHubJson.Long(item, "id") is not { } id || GitHubJson.Long(item, "number") is not { } number)
		{
			return null;
		}

		return new GitHubPullRequest
		{
			Id = id,
			Number = number,
			Title = GitHubJson.String(item, "title") ?? string.Empty,
			Url = GitHubJson.String(item, "html_url") ?? string.Empty,
			State = GitHubJson.String(item, "state") ?? "open",
			IsDraft = GitHubJson.Bool(item, "draft"),
			Author = GitHubJson.NestedString(item, "user", "login"),
			Head = GitHubJson.NestedString(item, "head", "ref"),
			Base = GitHubJson.NestedString(item, "base", "ref"),
			CreatedAt = GitHubJson.Date(item, "created_at"),
			UpdatedAt = GitHubJson.Date(item, "updated_at"),
			ClosedAt = GitHubJson.Date(item, "closed_at"),
			MergedAt = GitHubJson.Date(item, "merged_at")
		};
	}

	private static GitHubIssueEvent? ParseIssueEvent(JsonElement item)
	{
		if (GitHubJson.Long(item, "id") is not { } id || GitHubJson.String(item, "event") is not { } name)
		{
			return null;
		}

		var issue = GitHubJson.Property(item, "issue");
		return new GitHubIssueEvent
		{
			Id = id,
			Event = name,
			Actor = GitHubJson.NestedString(item, "actor", "login"),
			Assignee = GitHubJson.NestedString(item, "assignee", "login"),
			IssueNumber = GitHubJson.Long(issue, "number") ?? 0,
			IssueTitle = GitHubJson.String(issue, "title"),
			IssueUrl = GitHubJson.String(issue, "html_url"),
			IsPullRequest = GitHubJson.Property(issue, "pull_request").ValueKind == JsonValueKind.Object,
			CreatedAt = GitHubJson.Date(item, "created_at")
		};
	}

	private static GitHubWorkflowRun? ParseRun(JsonElement item)
	{
		if (GitHubJson.Long(item, "id") is not { } id)
		{
			return null;
		}

		return new GitHubWorkflowRun
		{
			Id = id,
			Name = GitHubJson.String(item, "name") ?? GitHubJson.String(item, "display_title") ?? string.Empty,
			Status = GitHubJson.String(item, "status") ?? string.Empty,
			Conclusion = GitHubJson.String(item, "conclusion"),
			WorkflowId = GitHubJson.Long(item, "workflow_id") ?? 0,
			Path = GitHubJson.String(item, "path"),
			RunNumber = (int)(GitHubJson.Long(item, "run_number") ?? 0),
			RunAttempt = (int)(GitHubJson.Long(item, "run_attempt") ?? 1),
			Event = GitHubJson.String(item, "event"),
			Branch = GitHubJson.String(item, "head_branch"),
			HeadSha = GitHubJson.String(item, "head_sha"),
			Actor = GitHubJson.NestedString(item, "actor", "login"),
			Url = GitHubJson.String(item, "html_url"),
			CreatedAt = GitHubJson.Date(item, "created_at"),
			UpdatedAt = GitHubJson.Date(item, "updated_at"),
			RunStartedAt = GitHubJson.Date(item, "run_started_at")
		};
	}

	private GitHubNotification? ParseNotification(JsonElement item)
	{
		if (GitHubJson.String(item, "id") is not { } id)
		{
			return null;
		}

		var repository = GitHubJson.NestedString(item, "repository", "full_name") ?? string.Empty;
		var subject = GitHubJson.Property(item, "subject");
		var type = GitHubJson.String(subject, "type") ?? string.Empty;
		var apiUrl = GitHubJson.String(subject, "url");
		return new GitHubNotification
		{
			Id = id,
			Repository = repository,
			Title = GitHubJson.String(subject, "title") ?? string.Empty,
			SubjectType = type,
			Reason = GitHubJson.String(item, "reason"),
			Unread = GitHubJson.Bool(item, "unread"),
			SubjectApiUrl = apiUrl,
			Url = GitHubUrls.NotificationTarget(Endpoints, repository, type, apiUrl).AbsoluteUri,
			UpdatedAt = GitHubJson.Date(item, "updated_at")
		};
	}

	private static GitHubRelease? ParseRelease(JsonElement item)
	{
		if (GitHubJson.Long(item, "id") is not { } id)
		{
			return null;
		}

		return new GitHubRelease
		{
			Id = id,
			TagName = GitHubJson.String(item, "tag_name") ?? string.Empty,
			Name = GitHubJson.String(item, "name"),
			Url = GitHubJson.String(item, "html_url"),
			Draft = GitHubJson.Bool(item, "draft"),
			Prerelease = GitHubJson.Bool(item, "prerelease"),
			Author = GitHubJson.NestedString(item, "author", "login"),
			PublishedAt = GitHubJson.Date(item, "published_at"),
			Assets = GitHubList.From(GitHubJson.Array(item, "assets")
				.Select(asset => new GitHubReleaseAsset(GitHubJson.String(asset, "name") ?? string.Empty,
					GitHubJson.Long(asset, "download_count") ?? 0,
					GitHubJson.Long(asset, "size") ?? 0,
					GitHubJson.String(asset, "browser_download_url"))))
		};
	}

	private static GitHubEvent? ParseEvent(JsonElement item)
	{
		if (GitHubJson.String(item, "id") is not { } id || GitHubJson.String(item, "type") is not { } type)
		{
			return null;
		}

		var payload = GitHubJson.Property(item, "payload");
		var subject = GitHubJson.Property(payload, "issue");
		if (subject.ValueKind != JsonValueKind.Object)
		{
			subject = GitHubJson.Property(payload, "pull_request");
		}

		var release = GitHubJson.Property(payload, "release");
		return new GitHubEvent
		{
			Id = id,
			Type = type,
			Actor = GitHubJson.NestedString(item, "actor", "login"),
			Repository = GitHubJson.NestedString(item, "repo", "name"),
			Action = GitHubJson.String(payload, "action"),
			Ref = GitHubJson.String(payload, "ref"),
			Number = GitHubJson.Long(subject, "number"),
			Title = GitHubJson.String(subject, "title")
				?? GitHubJson.String(release, "name")
				?? GitHubJson.String(release, "tag_name"),
			Url = GitHubJson.String(subject, "html_url") ?? GitHubJson.String(release, "html_url"),
			Size = (int)(GitHubJson.Long(payload, "size") ?? GitHubJson.Array(payload, "commits").Count()),
			CreatedAt = GitHubJson.Date(item, "created_at")
		};
	}
}
