using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Activity;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubActivityConfigView
{
	public static UiElement Build(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var options = GitHubActivityOptions.Parse(data);
		var user = new UiState<string>(GitHubWidgetData.String(data, GitHubActivityOptions.UserKey) ?? string.Empty);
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
						Key = GitHubActivityOptions.UserKey,
						Label = Strings.Config.User(),
						Description = Strings.Config.UserDescription(),
						Placeholder = "octocat",
						Binding = Bind.To(user)
					},
					new UiChoiceInput
					{
						Key = GitHubActivityOptions.RangeKey,
						Label = Strings.Config.Range(),
						Binding = Bind.To(range),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							UiOption.Of(GitHubActivityOptions.MonthRange, Strings.Config.RangeMonth()),
							UiOption.Of(GitHubActivityOptions.QuarterRange, Strings.Config.RangeQuarter()),
							UiOption.Of(GitHubActivityOptions.HalfYearRange, Strings.Config.RangeHalfYear()),
							UiOption.Of(GitHubActivityOptions.YearRange, Strings.Config.RangeYear())
						])
					},
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Open),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}
}
