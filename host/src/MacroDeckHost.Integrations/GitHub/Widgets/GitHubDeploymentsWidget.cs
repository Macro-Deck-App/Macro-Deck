using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Deployments;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubDeploymentsWidget : IGitHubWidgetDefinition
{
	public const string Id = "github-deployments";

	private const string SampleRepository = "octocat/hello-world";

	private static readonly string[] _nullableString = ["string", "null"];

	public string LocalId => Id;

	public WidgetTypeDescriptor Descriptor()
	{
		return new WidgetTypeDescriptor(Id,
			Strings.Name(),
			Strings.Description(),
			DefaultData(),
			Schema(),
			true)
		{
			AppearanceProperties = [WidgetAppearanceProperty.BackgroundColor]
		};
	}

	public IReadOnlyList<GitHubDemand> Demands(JsonElement data, GitHubAccountSnapshot? account)
	{
		var options = GitHubDeploymentsOptions.Parse(data);
		return options.Repository is { } repository ? [options.Demand(repository)] : [];
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = GitHubDeploymentsOptions.Parse(context.Data);
		var state = context.State;
		return GitHubWidgetFrame.Build(context,
			() => options.Title is { } title ? (UiText)title : Strings.Name(),
			() => state.Value.First?.Demand.Params.Repository is { } repository
				? state.Value.Endpoints.Path(repository + "/deployments")
				: null,
			() => GitHubDeploymentsView.Body(context, options));
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		return GitHubDeploymentsConfigView.Build(data, accounts);
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = GitHubDeploymentsOptions.Parse(data);
		var now = GitHubWidgetTime.Now;
		GitHubDeployment[] deployments =
		[
			Deployment(3, "production", "success", "v2.4.0", "8f3c2a1d9e", now.AddHours(-5)),
			Deployment(2, "staging", "in_progress", "main", "4b7e91c03a", now.AddMinutes(-8)),
			Deployment(1, "preview", "failure", "feature/search", "c19a5f62b8", now.AddDays(-1))
		];
		return GitHubWidgetState.Sample((options.Demand(options.Repository ?? SampleRepository),
			GitHubList.From(deployments)));
	}

	private static GitHubDeployment Deployment(
		long id,
		string environment,
		string state,
		string reference,
		string sha,
		DateTimeOffset at)
	{
		return new GitHubDeployment
		{
			Id = id,
			Environment = environment,
			Ref = reference,
			Sha = sha,
			Creator = GitHubWidgetState.SampleAccount.Login,
			CreatedAt = at,
			LatestStatus = new GitHubDeploymentStatus { Id = id, State = state, CreatedAt = at }
		};
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[GitHubDeploymentsOptions.RepositoryKey] = string.Empty,
			[GitHubDeploymentsOptions.EnvironmentKey] = string.Empty
		});
	}

	private static string Schema()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			["type"] = "object",
			["properties"] = new Dictionary<string, object>
			{
				[GitHubWidgetKeys.AccountKey] = new { type = "string" },
				[GitHubWidgetKeys.TitleKey] = new { type = "string" },
				[GitHubDeploymentsOptions.RepositoryKey] = new { type = "string" },
				[GitHubDeploymentsOptions.EnvironmentKey] = new { type = "string" },
				[GitHubWidgetKeys.AccentColorKey] = new { type = _nullableString },
				[GitHubWidgetKeys.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
	}
}
