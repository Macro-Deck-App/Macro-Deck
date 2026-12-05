using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal enum GitHubCheckState
{
	None,
	Passing,
	Pending,
	Failing
}

internal sealed record GitHubBranchStatusOptions
{
	public const string RepositoryKey = "repository";

	public const string BranchKey = "branch";

	public const string BaseKey = "base";

	public const int CheckRunLimit = 50;

	public string? Repository { get; init; }

	public string? Branch { get; init; }

	public string? Base { get; init; }

	public string Accent { get; init; } = GitHubWidgetStyle.Open;

	public string? Title { get; init; }

	public bool IsComplete => Repository is not null && Branch is not null;

	public GitHubDemand Compare
		=> GitHubDemand.Of(GitHubDemandKind.Compare,
			new GitHubDemandParams { Repository = Repository, Base = Base, Head = Branch });

	public GitHubDemand Commits
		=> GitHubDemand.Of(GitHubDemandKind.Commits,
			new GitHubDemandParams { Repository = Repository, Ref = Branch, Limit = 1 });

	public GitHubDemand Statuses
		=> GitHubDemand.Of(GitHubDemandKind.CombinedStatus,
			new GitHubDemandParams { Repository = Repository, Ref = Branch });

	public GitHubDemand CheckRuns
		=> GitHubDemand.Of(GitHubDemandKind.CheckRuns,
			new GitHubDemandParams { Repository = Repository, Ref = Branch, Limit = CheckRunLimit });

	public static GitHubBranchStatusOptions Parse(JsonElement data)
	{
		return new GitHubBranchStatusOptions
		{
			Repository = GitHubUrls.NormalizeRepository(GitHubWidgetData.String(data, RepositoryKey)),
			Branch = GitHubWidgetData.String(data, BranchKey),
			Base = GitHubWidgetData.String(data, BaseKey),
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Open),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public IReadOnlyList<GitHubDemand> Demands()
	{
		return IsComplete ? [Compare, Commits, Statuses, CheckRuns] : [];
	}

	public Uri? CompareUrl(GitHubEndpoints endpoints)
	{
		ArgumentNullException.ThrowIfNull(endpoints);

		if (!IsComplete)
		{
			return null;
		}

		var range = Base is null ? Segments(Branch!) : Segments(Base) + "..." + Segments(Branch!);
		return endpoints.Path(Repository + "/compare/" + range);
	}

	public static GitHubCheckState Checks(GitHubCombinedStatus? statuses, GitHubCheckRuns? runs)
	{
		var states = new List<GitHubCheckState>();

		// GitHub reports a combined state of pending for a commit without any status, so only counted ones matter.
		if (statuses is { TotalCount: > 0 })
		{
			states.Add(statuses.State switch
			{
				"success" => GitHubCheckState.Passing,
				"failure" or "error" => GitHubCheckState.Failing,
				_ => GitHubCheckState.Pending
			});
		}

		if (runs is not null)
		{
			states.AddRange(runs.Items.Select(run => run.Status != "completed"
				? GitHubCheckState.Pending
				: run.Conclusion switch
				{
					"failure" or "timed_out" or "cancelled" or "action_required" or "startup_failure"
						=> GitHubCheckState.Failing,
					_ => GitHubCheckState.Passing
				}));
		}

		return states.Count == 0 ? GitHubCheckState.None : states.Max();
	}

	private static string Segments(string reference)
	{
		return string.Join('/', reference.Split('/').Select(Uri.EscapeDataString));
	}
}
