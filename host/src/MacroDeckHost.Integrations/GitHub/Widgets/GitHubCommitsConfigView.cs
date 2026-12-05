using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using Common = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Common;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Commits;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubCommitsConfigView
{
	public static UiElement Build(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var options = GitHubCommitsOptions.Parse(data);
		var repository
			= new UiState<string>(GitHubWidgetData.String(data, GitHubCommitsOptions.RepositoryKey) ?? string.Empty);
		var branch = new UiState<string>(options.Branch ?? string.Empty);
		var range = new UiState<string>(options.Range);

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
						Key = GitHubCommitsOptions.RepositoryKey,
						Label = Common.Repository(),
						Description = Common.RepositoryDescription(),
						Placeholder = "octocat/hello-world",
						Binding = Bind.To(repository)
					},
					new UiStringInput
					{
						Key = GitHubCommitsOptions.BranchKey,
						Label = Strings.Config.Branch(),
						Description = Strings.Config.BranchDescription(),
						Placeholder = "main",
						Binding = Bind.To(branch)
					},
					new UiChoiceInput
					{
						Key = GitHubCommitsOptions.RangeKey,
						Label = Strings.Config.Range(),
						Description = Strings.Config.RangeDescription(),
						Binding = Bind.To(range),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							UiOption.Of(GitHubCommitsOptions.WeekRange, Strings.Config.RangeWeek()),
							UiOption.Of(GitHubCommitsOptions.TwoWeeksRange, Strings.Config.RangeTwoWeeks()),
							UiOption.Of(GitHubCommitsOptions.EightWeeksRange, Strings.Config.RangeEightWeeks()),
							UiOption.Of(GitHubCommitsOptions.QuarterRange, Strings.Config.RangeQuarter()),
							UiOption.Of(GitHubCommitsOptions.HalfYearRange, Strings.Config.RangeHalfYear())
						])
					},
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Accent),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}
}
