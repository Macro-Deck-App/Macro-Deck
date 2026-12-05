using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Actions;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubActionsConfigView
{
	public static UiElement Build(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var workflows
			= new UiState<string>(string.Join('\n', GitHubWidgetData.List(data, GitHubActionsOptions.WorkflowsKey)));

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
						Key = GitHubActionsOptions.WorkflowsKey,
						Label = Strings.Config.Workflows(),
						Description = Strings.Config.WorkflowsDescription(),
						Placeholder = "octocat/hello-world:ci.yml@main",
						Multiline = true,
						Binding = Bind.To(workflows)
					},
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Accent),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}
}
