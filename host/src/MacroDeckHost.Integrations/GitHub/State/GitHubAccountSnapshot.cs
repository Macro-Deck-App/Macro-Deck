using MacroDeckHost.Integrations.GitHub.Auth;
using MacroDeckHost.Integrations.GitHub.Configuration;

namespace MacroDeckHost.Integrations.GitHub.State;

internal enum GitHubConnection
{
	Connecting,
	Connected,
	Unauthorized,
	RateLimited,
	Unreachable
}

internal sealed record GitHubAccountSnapshot
{
	public required string EntryId { get; init; }

	public required string Title { get; init; }

	public required string VariableKey { get; init; }

	public required GitHubEndpoints Endpoints { get; init; }

	public string? Login { get; init; }

	public string? Name { get; init; }

	public GitHubTokenKind TokenKind { get; init; } = GitHubTokenKind.Classic;

	public GitHubGrantedScopes Scopes { get; init; } = GitHubGrantedScopes.Unknown;

	public GitHubList<string> Repositories { get; init; } = GitHubList<string>.Empty;

	public GitHubList<GitHubWatchedWorkflow> Workflows { get; init; } = GitHubList<GitHubWatchedWorkflow>.Empty;

	public GitHubConnection Connection { get; init; } = GitHubConnection.Connecting;

	public GitHubFailure? Failure { get; init; }

	public bool IsConnected => Connection is GitHubConnection.Connected or GitHubConnection.RateLimited;
}
