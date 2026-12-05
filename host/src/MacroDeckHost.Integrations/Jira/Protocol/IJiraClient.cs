using System.Text.Json.Nodes;
using MacroDeckHost.Integrations.Jira.State;

namespace MacroDeckHost.Integrations.Jira.Protocol;

internal interface IJiraClient
{
	Task<JiraMyself> GetMyselfAsync(CancellationToken cancellationToken);

	Task<IReadOnlyList<JiraIssue>> SearchAsync(string jql, int maxResults, CancellationToken cancellationToken);

	Task<long> CountAsync(string jql, CancellationToken cancellationToken);

	Task<JiraIssue> GetIssueAsync(string key, CancellationToken cancellationToken);

	Task<IReadOnlyList<JiraTransition>> GetTransitionsAsync(string key, CancellationToken cancellationToken);

	Task TransitionAsync(string key, string transitionId, CancellationToken cancellationToken);

	Task AssignAsync(string key, string accountId, CancellationToken cancellationToken);

	Task<string> CreateIssueAsync(JiraNewIssue issue, CancellationToken cancellationToken);

	Task<IReadOnlyList<JiraProject>> GetProjectsAsync(CancellationToken cancellationToken);

	Task<IReadOnlyList<JiraNamedItem>> GetIssueTypesAsync(string project, CancellationToken cancellationToken);

	Task<IReadOnlyList<JiraNamedItem>> GetPrioritiesAsync(CancellationToken cancellationToken);

	Task<IReadOnlyList<JiraBoard>> GetBoardsAsync(string? type, CancellationToken cancellationToken);

	Task<IReadOnlyList<JiraSprint>> GetActiveSprintsAsync(long boardId, CancellationToken cancellationToken);
}

internal sealed record JiraConnectionSettings(Uri Site, string Email, string ApiToken);

internal sealed record JiraMyself(string AccountId, string? DisplayName);

internal sealed record JiraTransition(string Id, string Name, string? ToStatus);

internal sealed record JiraProject(string Id, string Key, string Name);

internal sealed record JiraNamedItem(string Id, string Name);

internal sealed record JiraBoard(long Id, string Name, string? Type);

internal sealed record JiraNewIssue(
	string Project,
	string IssueTypeId,
	string Summary,
	string? Description,
	string? PriorityId,
	IReadOnlyList<string> Labels,
	string? AssigneeAccountId,
	JsonObject? AdditionalFields);
