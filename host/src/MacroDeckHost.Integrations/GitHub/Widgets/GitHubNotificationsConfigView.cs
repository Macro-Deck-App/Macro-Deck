using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using IssueStrings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Issues.Config;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Notifications;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubNotificationsConfigView
{
	public static UiElement Build(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var options = GitHubNotificationsOptions.Parse(data);
		var repository = new UiState<string>(GitHubWidgetData.String(data, GitHubNotificationsOptions.RepositoryKey)
			?? string.Empty);
		var reasons = new UiState<IReadOnlyList<string>>(options.ReasonFilter);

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
						Key = GitHubNotificationsOptions.RepositoryKey,
						Label = IssueStrings.FieldRepository(),
						Description = Strings.Config.RepositoryDescription(),
						Placeholder = "octocat/hello-world",
						Binding = Bind.To(repository)
					},
					new UiMultiSelectInput
					{
						Key = GitHubNotificationsOptions.ReasonsKey,
						Label = Strings.Config.Reasons(),
						Description = Strings.Config.ReasonsDescription(),
						Binding = Bind.To(reasons),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							.. GitHubNotificationsOptions.Reasons.Select(reason
								=> UiOption.Of(reason, GitHubNotificationsView.Reason(reason)!.Value))
						])
					},
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Accent),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}
}
