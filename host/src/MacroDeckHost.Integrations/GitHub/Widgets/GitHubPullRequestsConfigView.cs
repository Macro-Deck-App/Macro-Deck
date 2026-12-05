using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using IssueStrings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Issues.Config;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.PullRequests;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubPullRequestsConfigView
{
	public static UiElement Build(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var options = GitHubPullRequestsOptions.Parse(data);
		var mode = new UiState<string>(options.Mode);
		var reviewRequested = new UiState<bool>(options.ReviewRequested);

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
						Key = GitHubPullRequestsOptions.ModeKey,
						Label = IssueStrings.Mode(),
						Description = IssueStrings.ModeDescription(),
						Binding = Bind.To(mode),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							UiOption.Of(GitHubPullRequestsOptions.CombinedMode, IssueStrings.ModeCombined()),
							UiOption.Of(GitHubPullRequestsOptions.CounterMode, IssueStrings.ModeCounter()),
							UiOption.Of(GitHubPullRequestsOptions.ListMode, IssueStrings.ModeList())
						])
					},
					new UiBooleanInput
					{
						Key = GitHubPullRequestsOptions.ReviewRequestedKey,
						Label = Strings.Config.ReviewRequested(),
						Description = Strings.Config.ReviewRequestedDescription(),
						Binding = Bind.To(reviewRequested)
					},
					Text(data,
						GitHubPullRequestsOptions.RepositoriesKey,
						IssueStrings.Repositories(),
						IssueStrings.RepositoriesDescription(),
						"octocat/hello-world, octocat/spoon-knife"),
					Text(data,
						GitHubPullRequestsOptions.AuthorKey,
						IssueStrings.Author(),
						Strings.Config.AuthorDescription(),
						GitHubPullRequestsOptions.Me),
					Text(data,
						GitHubPullRequestsOptions.ReviewerKey,
						Strings.Config.Reviewer(),
						Strings.Config.ReviewerDescription(),
						GitHubPullRequestsOptions.Me),
					Text(data,
						GitHubPullRequestsOptions.LabelsKey,
						IssueStrings.Labels(),
						Strings.Config.LabelsDescription(),
						"bug, dependencies"),
					Choice(GitHubPullRequestsOptions.DraftKey,
						options.Draft,
						Strings.Config.Draft(),
						[
							UiOption.Of(GitHubPullRequestsOptions.Any, Strings.Config.DraftAny()),
							UiOption.Of(GitHubPullRequestsOptions.OnlyDraft, Strings.Config.DraftOnly()),
							UiOption.Of(GitHubPullRequestsOptions.ExcludeDraft, Strings.Config.DraftExclude())
						]),
					Choice(GitHubPullRequestsOptions.ChecksKey,
						options.ChecksState,
						Strings.Config.Checks(),
						[
							UiOption.Of(GitHubPullRequestsOptions.Any, Strings.Config.ChecksAny()),
							UiOption.Of(GitHubPullRequestsOptions.SuccessChecks, Strings.ChecksPassing()),
							UiOption.Of(GitHubPullRequestsOptions.FailureChecks, Strings.ChecksFailing()),
							UiOption.Of(GitHubPullRequestsOptions.PendingChecks, Strings.ChecksPending())
						]),
					Choice(GitHubPullRequestsOptions.SortKey,
						options.Sort,
						IssueStrings.Sort(),
						[
							UiOption.Of(GitHubPullRequestsOptions.NewestSort, IssueStrings.SortNewest()),
							UiOption.Of(GitHubPullRequestsOptions.OldestSort, IssueStrings.SortOldest()),
							UiOption.Of(GitHubPullRequestsOptions.UpdatedSort, IssueStrings.SortUpdated()),
							UiOption.Of(GitHubPullRequestsOptions.CommentsSort, IssueStrings.SortComments())
						]),
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Merged),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}

	private static UiChoiceInput Choice(
		string key,
		string current,
		UiText label,
		IReadOnlyList<UiOption> choices)
	{
		var value = new UiState<string>(current);

		return new UiChoiceInput
		{
			Key = key,
			Label = label,
			Binding = Bind.To(value),
			Options = UiValue.Of(choices)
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
