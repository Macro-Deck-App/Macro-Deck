using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using IssueStrings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Issues;
using PullRequestStrings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.PullRequests;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Repository;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubRepositoryConfigView
{
	public static UiElement Build(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var options = GitHubRepositoryOptions.Parse(data);
		var repository = new UiState<string>(
			GitHubWidgetData.String(data, GitHubRepositoryOptions.RepositoryKey) ?? string.Empty);
		var metrics = new UiState<IReadOnlyList<string>>(options.VisibleMetrics);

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
						Key = GitHubRepositoryOptions.RepositoryKey,
						Label = IssueStrings.Config.FieldRepository(),
						Description = Strings.Config.RepositoryDescription(),
						Placeholder = "octocat/hello-world",
						Binding = Bind.To(repository)
					},
					new UiMultiSelectInput
					{
						Key = GitHubRepositoryOptions.MetricsKey,
						Label = Strings.Config.Metrics(),
						Description = Strings.Config.MetricsDescription(),
						Binding = Bind.To(metrics),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							UiOption.Of(GitHubRepositoryOptions.StarsMetric, Strings.Stars()),
							UiOption.Of(GitHubRepositoryOptions.ForksMetric, Strings.Forks()),
							UiOption.Of(GitHubRepositoryOptions.WatchersMetric, Strings.Watchers()),
							UiOption.Of(GitHubRepositoryOptions.IssuesMetric, IssueStrings.CounterLabel()),
							UiOption.Of(GitHubRepositoryOptions.PullRequestsMetric, PullRequestStrings.CounterLabel()),
							UiOption.Of(GitHubRepositoryOptions.ReleaseMetric, Strings.LatestRelease()),
							UiOption.Of(GitHubRepositoryOptions.DownloadsMetric, Strings.Downloads())
						])
					},
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Pending),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}
}
