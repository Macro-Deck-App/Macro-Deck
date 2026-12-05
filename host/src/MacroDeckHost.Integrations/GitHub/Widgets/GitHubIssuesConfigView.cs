using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Issues;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubIssuesConfigView
{
	public const string ExampleRepositories = "octocat/hello-world, octocat/spoon-knife";

	public static UiElement Build(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var options = GitHubIssuesOptions.Parse(data);
		var mode = new UiState<string>(options.Mode);
		var sort = new UiState<string>(options.Sort);
		var fields = new UiState<IReadOnlyList<string>>(options.VisibleFields);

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
					new UiChoiceInput
					{
						Key = GitHubIssuesOptions.ModeKey,
						Label = Strings.Config.Mode(),
						Description = Strings.Config.ModeDescription(),
						Binding = Bind.To(mode),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							UiOption.Of(GitHubIssuesOptions.CombinedMode, Strings.Config.ModeCombined()),
							UiOption.Of(GitHubIssuesOptions.CounterMode, Strings.Config.ModeCounter()),
							UiOption.Of(GitHubIssuesOptions.ListMode, Strings.Config.ModeList())
						])
					},
					Text(data,
						GitHubIssuesOptions.RepositoriesKey,
						Strings.Config.Repositories(),
						Strings.Config.RepositoriesDescription(),
						ExampleRepositories),
					Text(data,
						GitHubIssuesOptions.OrganizationKey,
						Strings.Config.Organization(),
						Strings.Config.OrganizationDescription(),
						"octo-org"),
					Text(data,
						GitHubIssuesOptions.AssigneeKey,
						Strings.Config.Assignee(),
						Strings.Config.AssigneeDescription(),
						GitHubIssuesOptions.Me),
					Text(data,
						GitHubIssuesOptions.AuthorKey,
						Strings.Config.Author(),
						Strings.Config.AuthorDescription(),
						GitHubIssuesOptions.Me),
					Text(data,
						GitHubIssuesOptions.LabelsKey,
						Strings.Config.Labels(),
						Strings.Config.LabelsDescription(),
						"bug, help wanted"),
					Text(data,
						GitHubIssuesOptions.MilestoneKey,
						Strings.Config.Milestone(),
						Strings.Config.MilestoneDescription(),
						"v1.0"),
					new UiChoiceInput
					{
						Key = GitHubIssuesOptions.SortKey,
						Label = Strings.Config.Sort(),
						Binding = Bind.To(sort),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							UiOption.Of(GitHubIssuesOptions.NewestSort, Strings.Config.SortNewest()),
							UiOption.Of(GitHubIssuesOptions.OldestSort, Strings.Config.SortOldest()),
							UiOption.Of(GitHubIssuesOptions.UpdatedSort, Strings.Config.SortUpdated()),
							UiOption.Of(GitHubIssuesOptions.CommentsSort, Strings.Config.SortComments())
						])
					},
					new UiMultiSelectInput
					{
						Key = GitHubIssuesOptions.FieldsKey,
						Label = Strings.Config.Fields(),
						Description = Strings.Config.FieldsDescription(),
						Binding = Bind.To(fields),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							UiOption.Of(GitHubIssuesOptions.NumberField, Strings.Config.FieldNumber()),
							UiOption.Of(GitHubIssuesOptions.RepositoryField, Strings.Config.FieldRepository()),
							UiOption.Of(GitHubIssuesOptions.LabelsField, Strings.Config.FieldLabels()),
							UiOption.Of(GitHubIssuesOptions.AssigneeField, Strings.Config.FieldAssignee())
						]),
						VisibleWhen = GitHubWidgetConfig.When(GitHubIssuesOptions.ModeKey,
							mode,
							GitHubIssuesOptions.ListMode,
							GitHubIssuesOptions.CombinedMode)
					},
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Open),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}

	private static UiStringInput Text(
		JsonElement data,
		string key,
		UiText label,
		UiText description,
		string placeholder)
	{
		var value = new UiState<string>(GitHubWidgetData.String(data, key) ?? string.Empty);

		return new UiStringInput
		{
			Key = key,
			Label = label,
			Description = description,
			Placeholder = placeholder,
			Binding = Bind.To(value)
		};
	}
}
