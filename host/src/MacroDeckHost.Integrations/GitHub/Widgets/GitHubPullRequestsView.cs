using System.Globalization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.PullRequests;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubPullRequestsView
{
	public static UiElement Body(GitHubWidgetViewContext context, GitHubPullRequestsOptions options)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);

		var view = new View(context, options);
		return options.Mode switch
		{
			GitHubPullRequestsOptions.CounterMode => GitHubWidgetParts.Tiered("counter",
				() => view.Counter("small")),
			GitHubPullRequestsOptions.ListMode => GitHubWidgetParts.Tiered("list",
				() => view.Counter("small"),
				new GitHubTier("large", 1.5, 2.5, () => view.Rows("large", 7)),
				new GitHubTier("tall", null, 1.5, () => view.Rows("tall", 3)),
				new GitHubTier("wide", 1.5, null, () => view.Rows("wide", 2))),
			_ => GitHubWidgetParts.Tiered("combined",
				() => view.Counter("small"),
				new GitHubTier("large", 1.5, 2.5, () => view.Summarized("large", 6)),
				new GitHubTier("tall", null, 1.5, () => view.Summarized("tall", 2)),
				new GitHubTier("wide", 1.5, null, () => view.Beside("wide", 2)))
		};
	}

	public static string? StateColor(GitHubIssueItem item, string accent)
	{
		ArgumentNullException.ThrowIfNull(item);

		if (item.IsDraft)
		{
			return GitHubWidgetStyle.Draft;
		}

		return item.ChecksState switch
		{
			"SUCCESS" => GitHubWidgetStyle.Open,
			"FAILURE" or "ERROR" => GitHubWidgetStyle.Closed,
			"PENDING" or "EXPECTED" => GitHubWidgetStyle.Pending,
			_ => accent
		};
	}

	private static UiText? Review(GitHubIssueItem item)
	{
		return item.ReviewDecision switch
		{
			"APPROVED" => Strings.ReviewApproved(),
			"CHANGES_REQUESTED" => Strings.ReviewChangesRequested(),
			"REVIEW_REQUIRED" => Strings.ReviewRequired(),
			_ => null
		};
	}

	private static string? ReviewColor(GitHubIssueItem item)
	{
		return item.ReviewDecision switch
		{
			"APPROVED" => GitHubWidgetStyle.Open,
			"CHANGES_REQUESTED" => GitHubWidgetStyle.Closed,
			_ => null
		};
	}

	private static UiText? Checks(GitHubIssueItem item)
	{
		return item.ChecksState switch
		{
			"SUCCESS" => Strings.ChecksPassing(),
			"FAILURE" or "ERROR" => Strings.ChecksFailing(),
			"PENDING" or "EXPECTED" => Strings.ChecksPending(),
			_ => null
		};
	}

	private sealed class View(GitHubWidgetViewContext context, GitHubPullRequestsOptions options)
	{
		private GitHubIssueSearch? Search => context.State.Value.Data<GitHubIssueSearch>();

		private long Total => Search?.Total ?? 0;

		public UiStack Counter(string key)
		{
			return GitHubWidgetParts.Counter(key,
				() => GitHubWidgetStyle.Compact(Total),
				() => options.ReviewRequested ? Strings.ReviewQueueLabel() : Strings.CounterLabel(),
				() => options.Accent,
				OpenSearch);
		}

		public UiStack Rows(string key, int maximum)
		{
			return GitHubItemRows.Build(key,
				() => Search?.Items ?? GitHubList<GitHubIssueItem>.Empty,
				maximum,
				() => options.ReviewRequested ? Strings.ReviewQueueEmpty() : Strings.Empty(),
				new GitHubItemRowSpec<GitHubIssueItem>(item => item.Id,
					item => "#" + item.Number.ToString(CultureInfo.InvariantCulture),
					item => item.Title,
					item => StateColor(item, options.Accent),
					[
						new GitHubBadge<GitHubIssueItem>("repository", item => item.Repository),
						new GitHubBadge<GitHubIssueItem>("draft",
							item => item.IsDraft ? Strings.Draft() : null),
						new GitHubBadge<GitHubIssueItem>("review", Review, ReviewColor),
						new GitHubBadge<GitHubIssueItem>("checks",
							Checks,
							item => item.IsDraft ? null : StateColor(item, options.Accent)),
						new GitHubBadge<GitHubIssueItem>("conflict",
							item => item.Mergeable == "CONFLICTING" ? Strings.Conflict() : null,
							_ => GitHubWidgetStyle.Closed)
					],
					item => context.Commands.OpenText(item.Url)));
		}

		public UiStack Summarized(string key, int maximum)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = GitHubWidgetStyle.Spacing,
				Fill = true,
				Children =
				[
					new UiTextRun
					{
						Key = "summary",
						Text = UiText.Optional(() => options.ReviewRequested
							? Strings.ReviewQueueSummary((int)Math.Min(Total, int.MaxValue))
							: Strings.Summary((int)Math.Min(Total, int.MaxValue))),
						Size = GitHubWidgetStyle.Text,
						Weight = UiComponentTextWeights.SemiBold,
						Color = UiValue.From(() => options.Accent),
						MaxLines = 1
					},
					Rows("rows", maximum)
				]
			};
		}

		public UiStack Beside(string key, int maximum)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				Gap = GitHubWidgetStyle.Gap,
				Fill = true,
				Children = [Counter("count"), Rows("rows", maximum)]
			};
		}

		private UiEventOutcome OpenSearch()
		{
			return context.State.Value.Account is { } account
				? context.Commands.Open(GitHubUrls.Search(account.Endpoints, options.Query(account.Login)))
				: UiEventOutcome.Accepted;
		}
	}
}
