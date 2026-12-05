using System.Globalization;
using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.Ui;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.PullRequests;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubPullRequestsWidget : IGitHubWidgetDefinition
{
	public const string Id = "github-pull-requests";

	private static readonly string[] _nullableString = ["string", "null"];

	public string LocalId => Id;

	public WidgetTypeDescriptor Descriptor()
	{
		return new WidgetTypeDescriptor(Id,
			Strings.Name(),
			Strings.Description(),
			DefaultData(),
			Schema(),
			true)
		{
			AppearanceProperties = [WidgetAppearanceProperty.BackgroundColor]
		};
	}

	public IReadOnlyList<GitHubDemand> Demands(JsonElement data, GitHubAccountSnapshot? account)
	{
		return [GitHubPullRequestsOptions.Parse(data).Demand(account?.Login)];
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = GitHubPullRequestsOptions.Parse(context.Data);
		var state = context.State;
		return GitHubWidgetFrame.Build(context,
			() => options.Title is { } title ? (UiText)title : Strings.Name(),
			() => state.Value.Account is { } account
				? GitHubUrls.Search(account.Endpoints, options.Query(account.Login))
				: null,
			() => GitHubPullRequestsView.Body(context, options));
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		return GitHubPullRequestsConfigView.Build(data, accounts);
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = GitHubPullRequestsOptions.Parse(data);
		GitHubIssueItem[] items =
		[
			Item(2048,
					WidgetText.Resolve(Strings.Sample.FirstTitle(), culture),
					"octocat/hello-world") with
				{
					ReviewDecision = "APPROVED",
					ChecksState = "SUCCESS",
					Mergeable = "MERGEABLE"
				},
			Item(2041,
					WidgetText.Resolve(Strings.Sample.SecondTitle(), culture),
					"octocat/hello-world") with
				{
					ReviewDecision = "REVIEW_REQUIRED",
					ChecksState = "FAILURE",
					Mergeable = "CONFLICTING"
				},
			Item(733,
					WidgetText.Resolve(Strings.Sample.ThirdTitle(), culture),
					"octocat/spoon-knife") with
				{
					IsDraft = true,
					ChecksState = "PENDING"
				}
		];
		return GitHubWidgetState.Sample((options.Demand(GitHubWidgetState.SampleAccount.Login),
			new GitHubIssueSearch(5, GitHubList.From(items))));
	}

	private static GitHubIssueItem Item(long number, string title, string repository)
	{
		var text = number.ToString(CultureInfo.InvariantCulture);
		return new GitHubIssueItem
		{
			Id = repository + "#" + text,
			Number = number,
			Title = title,
			Url = "https://github.com/" + repository + "/pull/" + text,
			Repository = repository,
			IsPullRequest = true,
			Author = GitHubWidgetState.SampleAccount.Login
		};
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[GitHubPullRequestsOptions.ModeKey] = GitHubPullRequestsOptions.CombinedMode,
			[GitHubPullRequestsOptions.RepositoriesKey] = string.Empty,
			[GitHubPullRequestsOptions.AuthorKey] = string.Empty,
			[GitHubPullRequestsOptions.ReviewerKey] = string.Empty,
			[GitHubPullRequestsOptions.ReviewRequestedKey] = false,
			[GitHubPullRequestsOptions.LabelsKey] = string.Empty,
			[GitHubPullRequestsOptions.DraftKey] = GitHubPullRequestsOptions.Any,
			[GitHubPullRequestsOptions.ChecksKey] = GitHubPullRequestsOptions.Any,
			[GitHubPullRequestsOptions.SortKey] = GitHubPullRequestsOptions.NewestSort
		});
	}

	private static string Schema()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			["type"] = "object",
			["properties"] = new Dictionary<string, object>
			{
				[GitHubWidgetKeys.AccountKey] = new { type = "string" },
				[GitHubWidgetKeys.TitleKey] = new { type = "string" },
				[GitHubPullRequestsOptions.ModeKey] = new
				{
					type = "string", @enum = GitHubPullRequestsOptions.Modes
				},
				[GitHubPullRequestsOptions.RepositoriesKey] = new { type = "string" },
				[GitHubPullRequestsOptions.AuthorKey] = new { type = "string" },
				[GitHubPullRequestsOptions.ReviewerKey] = new { type = "string" },
				[GitHubPullRequestsOptions.ReviewRequestedKey] = new { type = "boolean" },
				[GitHubPullRequestsOptions.LabelsKey] = new { type = "string" },
				[GitHubPullRequestsOptions.DraftKey] = new
				{
					type = "string", @enum = GitHubPullRequestsOptions.Drafts
				},
				[GitHubPullRequestsOptions.ChecksKey] = new
				{
					type = "string", @enum = GitHubPullRequestsOptions.Checks
				},
				[GitHubPullRequestsOptions.SortKey] = new
				{
					type = "string", @enum = GitHubPullRequestsOptions.Sorts
				},
				[GitHubWidgetKeys.AccentColorKey] = new { type = _nullableString },
				[GitHubWidgetKeys.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
	}
}
