using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubActionsTarget(string Repository, string? Workflow, string? Branch)
{
	public string Key => Repository + ":" + Workflow + "@" + Branch;

	public GitHubDemand Demand()
	{
		return GitHubDemand.Of(GitHubDemandKind.WorkflowRuns,
			new GitHubDemandParams
			{
				Repository = Repository,
				Workflow = Workflow,
				Ref = Branch,
				Limit = GitHubPageSizes.WorkflowRuns
			});
	}

	public static GitHubActionsTarget? Parse(string? text)
	{
		var value = text?.Trim();
		if (string.IsNullOrEmpty(value))
		{
			return null;
		}

		string? branch = null;
		var at = value.LastIndexOf('@');
		if (at > 0)
		{
			branch = value[(at + 1)..].Trim() is { Length: > 0 } named ? named : null;
			value = value[..at];
		}

		string? workflow = null;
		var colon = value.IndexOf(':', StringComparison.Ordinal);
		if (colon > 0 && !value.Contains("://", StringComparison.Ordinal))
		{
			workflow = value[(colon + 1)..].Trim() is { Length: > 0 } named ? named : null;
			value = value[..colon];
		}

		return GitHubUrls.NormalizeRepository(value) is { } repository
			? new GitHubActionsTarget(repository, workflow, branch)
			: null;
	}
}

internal sealed record GitHubActionsOptions
{
	public const string WorkflowsKey = "workflows";

	public const int History = 10;

	public const int MaximumTargets = 4;

	public IReadOnlyList<GitHubActionsTarget> Targets { get; init; } = [];

	public string Accent { get; init; } = GitHubWidgetStyle.Accent;

	public string? Title { get; init; }

	public static GitHubActionsOptions Parse(JsonElement data)
	{
		return new GitHubActionsOptions
		{
			Targets =
			[
				.. GitHubWidgetData.List(data, WorkflowsKey)
					.Select(GitHubActionsTarget.Parse)
					.OfType<GitHubActionsTarget>()
					.DistinctBy(target => target.Key, StringComparer.OrdinalIgnoreCase)
					.Take(MaximumTargets)
			],
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Accent),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}
}
