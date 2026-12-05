using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Protocol;

internal sealed partial class GitHubClient
{
	private const string RateLimitFields = "rateLimit { cost remaining resetAt }";

	private const string ItemFields = """
									  __typename
									  ... on Issue {
									    id number title url state createdAt updatedAt closedAt
									    repository { nameWithOwner }
									    author { login }
									    labels(first: 10) { nodes { name color } }
									    assignees(first: 10) { nodes { login } }
									    milestone { title }
									    comments { totalCount }
									  }
									  ... on PullRequest {
									    id number title url state isDraft createdAt updatedAt closedAt mergedAt reviewDecision mergeable
									    repository { nameWithOwner }
									    author { login }
									    labels(first: 10) { nodes { name color } }
									    assignees(first: 10) { nodes { login } }
									    milestone { title }
									    comments { totalCount }
									    commits(last: 1) { nodes { commit { statusCheckRollup { state } } } }
									  }
									  """;

	private const string SearchQuery = "query($q: String!, $n: Int!) { search(query: $q, type: ISSUE, first: $n) "
		+ "{ issueCount nodes { "
		+ ItemFields
		+ " } } "
		+ RateLimitFields
		+ " }";

	private const string ContributionsQuery = "query($login: String!, $from: DateTime!, $to: DateTime!) "
		+ "{ user(login: $login) { contributionsCollection(from: $from, to: $to) { contributionCalendar "
		+ "{ totalContributions weeks { contributionDays { date contributionCount contributionLevel color } } } } } "
		+ RateLimitFields
		+ " }";

	private const string CountsQuery
		= "query($owner: String!, $name: String!) { repository(owner: $owner, name: $name) "
		+ "{ issues(states: OPEN) { totalCount } pullRequests(states: OPEN) { totalCount } } "
		+ RateLimitFields
		+ " }";

	private const string TimelineQuery = "query($owner: String!, $name: String!, $number: Int!) "
		+ "{ repository(owner: $owner, name: $name) { issueOrPullRequest(number: $number) { "
		+ "... on Issue { timelineItems(last: 50, itemTypes: [ASSIGNED_EVENT, REVIEW_REQUESTED_EVENT]) { nodes { "
		+ TimelineFields
		+ " } } } "
		+ "... on PullRequest { timelineItems(last: 50, itemTypes: [ASSIGNED_EVENT, REVIEW_REQUESTED_EVENT]) { nodes { "
		+ TimelineFields
		+ " } } } } } "
		+ RateLimitFields
		+ " }";

	private const string TimelineFields = "__typename "
		+ "... on AssignedEvent { id createdAt actor { login } assignee { ... on User { login } } } "
		+ "... on ReviewRequestedEvent { id createdAt actor { login } requestedReviewer { ... on User { login } "
		+ "... on Team { slug } } }";

	private const string ProjectFields = "title url items(first: $n, after: $after) { totalCount "
		+ "pageInfo { hasNextPage endCursor } nodes { id type "
		+ "fieldValueByName(name: \"Status\") { ... on ProjectV2ItemFieldSingleSelectValue { name } } "
		+ "content { ... on Issue { title number url state repository { nameWithOwner } } "
		+ "... on PullRequest { title number url state repository { nameWithOwner } } "
		+ "... on DraftIssue { title } } } }";

	private const string ProjectQuery = "query($owner: String!, $number: Int!, $n: Int!, $after: String) "
		+ "{ repositoryOwner(login: $owner) { ... on User { projectV2(number: $number) { "
		+ ProjectFields
		+ " } } "
		+ "... on Organization { projectV2(number: $number) { "
		+ ProjectFields
		+ " } } } "
		+ RateLimitFields
		+ " }";

	public async Task<GitHubResponse<GitHubIssueSearch>> SearchIssuesAsync(
		string query,
		int limit,
		CancellationToken cancellationToken)
	{
		var (document, date) = await GraphQlAsync(SearchQuery,
			new JsonObject { ["q"] = query, ["n"] = Math.Clamp(limit, 1, 100) },
			cancellationToken);
		using (document)
		{
			var search = GitHubJson.Path(document.RootElement, "data", "search");
			var items = GitHubJson.Array(search, "nodes").Select(ParseSearchItem).OfType<GitHubIssueItem>();
			return new GitHubResponse<GitHubIssueSearch>(
				new GitHubIssueSearch(GitHubJson.Long(search, "issueCount") ?? 0, GitHubList.From(items)),
				date);
		}
	}

	public async Task<GitHubResponse<GitHubContributions>> GetContributionsAsync(
		string login,
		DateTimeOffset from,
		DateTimeOffset to,
		CancellationToken cancellationToken)
	{
		var (document, date) = await GraphQlAsync(ContributionsQuery,
			new JsonObject
			{
				["login"] = login,
				["from"] = from.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
				["to"] = to.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)
			},
			cancellationToken);
		using (document)
		{
			var calendar = GitHubJson.Path(document.RootElement,
				"data",
				"user",
				"contributionsCollection",
				"contributionCalendar");
			if (calendar.ValueKind != JsonValueKind.Object)
			{
				throw new GitHubException(GitHubFailureKind.NotFound, $"GitHub has no user {login}.");
			}

			var days = GitHubJson.Array(calendar, "weeks")
				.SelectMany(week => GitHubJson.Array(week, "contributionDays"))
				.Select(day => new GitHubContributionDay(GitHubJson.Day(day, "date") ?? default,
					(int)(GitHubJson.Long(day, "contributionCount") ?? 0),
					Level(GitHubJson.String(day, "contributionLevel")),
					GitHubJson.String(day, "color")));
			return new GitHubResponse<GitHubContributions>(
				new GitHubContributions(GitHubJson.Long(calendar, "totalContributions") ?? 0, GitHubList.From(days)),
				date);
		}
	}

	public async Task<GitHubResponse<GitHubList<GitHubTimelineEvent>>> GetTimelineEventsAsync(
		string repository,
		long number,
		CancellationToken cancellationToken)
	{
		var (owner, name) = Split(repository);
		var (document, date) = await GraphQlAsync(TimelineQuery,
			new JsonObject { ["owner"] = owner, ["name"] = name, ["number"] = number },
			cancellationToken);
		using (document)
		{
			var nodes = GitHubJson.Path(document.RootElement,
				"data",
				"repository",
				"issueOrPullRequest",
				"timelineItems",
				"nodes");
			var events = GitHubJson.Array(nodes)
				.Select(node =>
				{
					var type = GitHubJson.String(node, "__typename");
					var team = type != "AssignedEvent"
						&& GitHubJson.NestedString(node, "requestedReviewer", "login") is null
						&& GitHubJson.NestedString(node, "requestedReviewer", "slug") is not null;
					var subject = type == "AssignedEvent"
						? GitHubJson.NestedString(node, "assignee", "login")
						: GitHubJson.NestedString(node, "requestedReviewer", "login")
						?? GitHubJson.NestedString(node, "requestedReviewer", "slug");
					return GitHubJson.String(node, "id") is { } id && type is not null
						? new GitHubTimelineEvent
						{
							Id = id,
							Type = type,
							Actor = GitHubJson.NestedString(node, "actor", "login"),
							Subject = subject,
							SubjectIsTeam = team,
							CreatedAt = GitHubJson.Date(node, "createdAt")
						}
						: null;
				})
				.OfType<GitHubTimelineEvent>();
			return new GitHubResponse<GitHubList<GitHubTimelineEvent>>(GitHubList.From(events), date);
		}
	}

	public async Task<GitHubResponse<GitHubProject>> GetProjectItemsAsync(
		string owner,
		long number,
		int limit,
		CancellationToken cancellationToken)
	{
		var items = new List<GitHubProjectItem>();
		string? title = null;
		string? url = null;
		long total = 0;
		DateTimeOffset? date = null;
		string? after = null;
		for (var page = 0; page < MaximumPages && items.Count < limit; page++)
		{
			var (document, pageDate) = await GraphQlAsync(ProjectQuery,
				new JsonObject
				{
					["owner"] = owner,
					["number"] = number,
					["n"] = Math.Clamp(limit - items.Count, 1, 100),
					["after"] = after
				},
				cancellationToken);
			using (document)
			{
				var project = GitHubJson.Path(document.RootElement, "data", "repositoryOwner", "projectV2");
				if (project.ValueKind != JsonValueKind.Object)
				{
					throw new GitHubException(GitHubFailureKind.NotFound,
						$"GitHub has no project {number} for {owner}.");
				}

				date ??= pageDate;
				title ??= GitHubJson.String(project, "title");
				url ??= GitHubJson.String(project, "url");
				var connection = GitHubJson.Property(project, "items");
				total = GitHubJson.Long(connection, "totalCount") ?? total;
				items.AddRange(GitHubJson.Array(connection, "nodes").Select(ParseProjectItem));
				var info = GitHubJson.Property(connection, "pageInfo");
				after = GitHubJson.Bool(info, "hasNextPage") ? GitHubJson.String(info, "endCursor") : null;
				if (after is null)
				{
					break;
				}
			}
		}

		var result = new GitHubProject(title ?? string.Empty, url, total, GitHubList.From(items));
		return new GitHubResponse<GitHubProject>(result, date);
	}

	private static GitHubProjectItem ParseProjectItem(JsonElement node)
	{
		var content = GitHubJson.Property(node, "content");
		return new GitHubProjectItem
		{
			Id = GitHubJson.String(node, "id") ?? string.Empty,
			Title = GitHubJson.String(content, "title") ?? string.Empty,
			Type = GitHubJson.String(node, "type") ?? string.Empty,
			Status = GitHubJson.NestedString(node, "fieldValueByName", "name"),
			Number = GitHubJson.Long(content, "number"),
			Repository = GitHubJson.NestedString(content, "repository", "nameWithOwner"),
			Url = GitHubJson.String(content, "url"),
			State = GitHubJson.String(content, "state")
		};
	}

	private async Task<(long OpenIssues, long OpenPullRequests)> OpenCountsAsync(
		string repository,
		CancellationToken cancellationToken)
	{
		var (owner, name) = Split(repository);
		var (document, _) = await GraphQlAsync(CountsQuery,
			new JsonObject { ["owner"] = owner, ["name"] = name },
			cancellationToken);
		using (document)
		{
			var root = GitHubJson.Path(document.RootElement, "data", "repository");
			return (GitHubJson.Long(GitHubJson.Property(root, "issues"), "totalCount") ?? 0,
				GitHubJson.Long(GitHubJson.Property(root, "pullRequests"), "totalCount") ?? 0);
		}
	}

	private static GitHubIssueItem? ParseSearchItem(JsonElement node)
	{
		if (GitHubJson.String(node, "id") is not { } id || GitHubJson.Long(node, "number") is not { } number)
		{
			return null;
		}

		var commits = GitHubJson.Array(GitHubJson.Path(node, "commits", "nodes")).LastOrDefault();
		return new GitHubIssueItem
		{
			Id = id,
			Number = number,
			Title = GitHubJson.String(node, "title") ?? string.Empty,
			Url = GitHubJson.String(node, "url") ?? string.Empty,
			Repository = GitHubJson.NestedString(node, "repository", "nameWithOwner") ?? string.Empty,
			IsPullRequest = GitHubJson.String(node, "__typename") == "PullRequest",
			State = GitHubJson.String(node, "state") ?? "OPEN",
			IsDraft = GitHubJson.Bool(node, "isDraft"),
			Author = GitHubJson.NestedString(node, "author", "login"),
			Labels = GitHubJson.Labels(GitHubJson.Path(node, "labels", "nodes")),
			Assignees = GitHubJson.Logins(GitHubJson.Path(node, "assignees", "nodes")),
			Milestone = GitHubJson.NestedString(node, "milestone", "title"),
			Comments = GitHubJson.Long(GitHubJson.Property(node, "comments"), "totalCount") ?? 0,
			CreatedAt = GitHubJson.Date(node, "createdAt"),
			UpdatedAt = GitHubJson.Date(node, "updatedAt"),
			ClosedAt = GitHubJson.Date(node, "closedAt"),
			MergedAt = GitHubJson.Date(node, "mergedAt"),
			ReviewDecision = GitHubJson.String(node, "reviewDecision"),
			ChecksState = GitHubJson.String(GitHubJson.Path(commits, "commit", "statusCheckRollup"), "state"),
			Mergeable = GitHubJson.String(node, "mergeable")
		};
	}

	private static int Level(string? level)
	{
		return level switch
		{
			"FIRST_QUARTILE" => 1,
			"SECOND_QUARTILE" => 2,
			"THIRD_QUARTILE" => 3,
			"FOURTH_QUARTILE" => 4,
			_ => 0
		};
	}

	private static (string Owner, string Name) Split(string repository)
	{
		var slash = repository.IndexOf('/', StringComparison.Ordinal);
		if (slash <= 0 || slash == repository.Length - 1)
		{
			throw new GitHubException(GitHubFailureKind.Invalid, $"'{repository}' is not an owner/name repository.");
		}

		return (repository[..slash], repository[(slash + 1)..]);
	}
}
