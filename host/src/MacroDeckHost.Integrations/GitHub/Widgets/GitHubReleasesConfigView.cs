using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Localization;
using Common = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Common;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Releases;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubReleasesConfigView
{
	public static UiElement Build(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var options = GitHubReleasesOptions.Parse(data);
		var repositories = new UiState<string>(
			GitHubWidgetData.String(data, GitHubReleasesOptions.RepositoriesKey) ?? string.Empty);
		var prereleases = new UiState<bool>(options.IncludePrereleases);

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
						Key = GitHubReleasesOptions.RepositoriesKey,
						Label = AppStrings.Widgets.GitHub.Issues.Config.Repositories(),
						Description = Common.RepositoriesDescription(),
						Placeholder = "octocat/hello-world, octocat/spoon-knife",
						Binding = Bind.To(repositories)
					},
					new UiBooleanInput
					{
						Key = GitHubReleasesOptions.PrereleasesKey,
						Label = Strings.Config.Prereleases(),
						Description = Strings.Config.PrereleasesDescription(),
						Binding = Bind.To(prereleases)
					},
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Accent),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}
}
