using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal enum GitHubWidgetPhase
{
	NotConfigured,
	AccountMissing,
	Connecting,
	Disconnected,
	Ready
}

internal sealed record GitHubWidgetResult(GitHubDemand Demand, GitHubDemandResult? Result);

internal sealed record GitHubWidgetState
{
	public static readonly GitHubAccountSnapshot SampleAccount = new()
	{
		EntryId = "sample",
		Title = "GitHub",
		VariableKey = "sample",
		Endpoints = GitHubEndpoints.GitHubCom,
		Login = "octocat",
		Connection = GitHubConnection.Connected
	};

	public GitHubWidgetPhase Phase { get; init; }

	public GitHubAccountSnapshot? Account { get; init; }

	public GitHubList<GitHubWidgetResult> Results { get; init; } = GitHubList<GitHubWidgetResult>.Empty;

	public GitHubEndpoints Endpoints => Account?.Endpoints ?? GitHubEndpoints.GitHubCom;

	public bool Loading => Results.Any(result => result.Result is null);

	public bool Stale => Results.Any(result => result.Result is { Stale: true });

	public GitHubFailure? Failure
		=> Results.Select(result => result.Result)
			.FirstOrDefault(result => result is { Failure: not null, HasData: false })
			?.Failure;

	public GitHubWidgetResult? First => Results.Count > 0 ? Results[0] : null;

	public GitHubFailure? SharedFailure
		=> Results.Count > 0 && Results.All(result => result.Result is { Failure: not null, HasData: false })
			? Results[0].Result!.Failure
			: null;

	public static GitHubWidgetState Sample(params (GitHubDemand Demand, object Data)[] results)
	{
		return new GitHubWidgetState
		{
			Phase = GitHubWidgetPhase.Ready,
			Account = SampleAccount,
			Results = GitHubList.From(results.Select(result => new GitHubWidgetResult(result.Demand,
				new GitHubDemandResult { Data = result.Data })))
		};
	}

	public GitHubDemandResult? Result(GitHubDemand demand)
	{
		return Results.FirstOrDefault(result => result.Demand == demand)?.Result;
	}

	public T? Data<T>(int index = 0)
		where T : class
	{
		return index < Results.Count ? Results[index].Result?.Data as T : null;
	}

	public T? Data<T>(GitHubDemand demand)
		where T : class
	{
		return Result(demand)?.Data as T;
	}

	public static GitHubWidgetState Resolve(
		IGitHubWidgetDefinition definition,
		GitHubAccountSnapshot? account,
		IReadOnlyList<GitHubDemand> demands,
		GitHubHub hub,
		bool accountRequested)
	{
		ArgumentNullException.ThrowIfNull(definition);
		ArgumentNullException.ThrowIfNull(demands);
		ArgumentNullException.ThrowIfNull(hub);

		if (definition.UsesAccount)
		{
			if (account is null)
			{
				return new GitHubWidgetState
				{
					Phase = accountRequested ? GitHubWidgetPhase.AccountMissing : GitHubWidgetPhase.NotConfigured
				};
			}

			if (account.Connection == GitHubConnection.Connecting)
			{
				return new GitHubWidgetState { Phase = GitHubWidgetPhase.Connecting, Account = account };
			}

			if (account.Connection == GitHubConnection.Unauthorized)
			{
				return new GitHubWidgetState { Phase = GitHubWidgetPhase.Disconnected, Account = account };
			}
		}

		var entryId = definition.UsesAccount ? account!.EntryId : GitHubHub.GlobalEntryId;
		return new GitHubWidgetState
		{
			Phase = GitHubWidgetPhase.Ready,
			Account = account,
			Results = GitHubList.From(demands.Select(demand => new GitHubWidgetResult(demand,
				hub.Result(entryId, demand))))
		};
	}
}
