using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubDeploymentsOptions
{
	public const string RepositoryKey = "repository";

	public const string EnvironmentKey = "environment";

	public const int Limit = GitHubPageSizes.Deployments;

	public string? Repository { get; init; }

	public string? Environment { get; init; }

	public string Accent { get; init; } = GitHubWidgetStyle.Open;

	public string? Title { get; init; }

	public static GitHubDeploymentsOptions Parse(JsonElement data)
	{
		return new GitHubDeploymentsOptions
		{
			Repository = GitHubUrls.NormalizeRepository(GitHubWidgetData.String(data, RepositoryKey)),
			Environment = GitHubWidgetData.String(data, EnvironmentKey),
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Open),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public GitHubDemand Demand(string repository)
	{
		return new GitHubDemand(GitHubDemandKind.Deployments,
			new GitHubDemandParams { Repository = repository, Environment = Environment, Limit = Limit });
	}
}
