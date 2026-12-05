using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Localization;
using Common = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Common;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.ActivityFeed;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubActivityFeedConfigView
{
	public static UiElement Build(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var options = GitHubActivityFeedOptions.Parse(data);
		var repositories = new UiState<string>(GitHubWidgetData.String(data, GitHubActivityFeedOptions.RepositoriesKey)
			?? string.Empty);
		var types = new UiState<IReadOnlyList<string>>(options.VisibleTypes);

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
						Key = GitHubActivityFeedOptions.RepositoriesKey,
						Label = AppStrings.Widgets.GitHub.Issues.Config.Repositories(),
						Description = Common.RepositoriesDescription(),
						Placeholder = "octocat/hello-world, octocat/spoon-knife",
						Binding = Bind.To(repositories)
					},
					new UiMultiSelectInput
					{
						Key = GitHubActivityFeedOptions.TypesKey,
						Label = Strings.Config.Types(),
						Description = Strings.Config.TypesDescription(),
						Binding = Bind.To(types),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							UiOption.Of(GitHubActivityFeedOptions.IssuesType, Strings.Config.TypeIssues()),
							UiOption.Of(GitHubActivityFeedOptions.PullRequestsType, Strings.Config.TypePullRequests()),
							UiOption.Of(GitHubActivityFeedOptions.CommentsType, Strings.Config.TypeComments()),
							UiOption.Of(GitHubActivityFeedOptions.PushesType, Strings.Config.TypePushes()),
							UiOption.Of(GitHubActivityFeedOptions.ReleasesType, Strings.Config.TypeReleases()),
							UiOption.Of(GitHubActivityFeedOptions.OtherType, Strings.Config.TypeOther())
						])
					},
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Accent),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}
}
