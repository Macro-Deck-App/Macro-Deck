using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using Common = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Common;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Deployments;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubDeploymentsConfigView
{
	public static UiElement Build(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var repository = new UiState<string>(
			GitHubWidgetData.String(data, GitHubDeploymentsOptions.RepositoryKey) ?? string.Empty);
		var environment = new UiState<string>(GitHubWidgetData.String(data, GitHubDeploymentsOptions.EnvironmentKey)
			?? string.Empty);

		return new UiWidgetConfiguration
		{
			Key = "root",
			Properties = new UiWidgetProperties
			{
				Key = "properties",
				Children =
				[
					new UiHeading { Key = "heading", Text = Strings.Name() },
					GitHubWidgetConfig.Account(data, accounts),
					GitHubWidgetConfig.Title(data),
					new UiStringInput
					{
						Key = GitHubDeploymentsOptions.RepositoryKey,
						Label = Common.Repository(),
						Description = Common.RepositoryDescription(),
						Placeholder = "octocat/hello-world",
						Binding = Bind.To(repository)
					},
					new UiStringInput
					{
						Key = GitHubDeploymentsOptions.EnvironmentKey,
						Label = Strings.Config.Environment(),
						Description = Strings.Config.EnvironmentDescription(),
						Placeholder = "production",
						Binding = Bind.To(environment)
					},
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Open),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}
}
