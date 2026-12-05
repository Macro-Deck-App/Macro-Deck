using System.Globalization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Issues;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubIssuesView
{
	private const string Separator = " · ";

	public static UiElement Body(GitHubWidgetViewContext context, GitHubIssuesOptions options)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);

		var view = new View(context, options);
		return options.Mode switch
		{
			GitHubIssuesOptions.CounterMode => GitHubWidgetParts.Tiered("counter", () => view.Counter("small")),
			GitHubIssuesOptions.ListMode => GitHubWidgetParts.Tiered("list",
				() => view.Counter("small"),
				new GitHubTier("large", 1.5, 2.5, () => view.Rows("large", 8)),
				new GitHubTier("tall", null, 1.5, () => view.Rows("tall", 4)),
				new GitHubTier("wide", 1.5, null, () => view.Rows("wide", 2))),
			_ => GitHubWidgetParts.Tiered("combined",
				() => view.Counter("small"),
				new GitHubTier("large", 1.5, 2.5, () => view.Summarized("large", 7)),
				new GitHubTier("tall", null, 1.5, () => view.Summarized("tall", 3)),
				new GitHubTier("wide", 1.5, null, () => view.Beside("wide", 2)))
		};
	}

	public static IReadOnlyList<GitHubRow> Rows(GitHubIssueSearch? search, GitHubIssuesOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		return search is null
			? []
			:
			[
				.. search.Items.Select(item => new GitHubRow(item.Id,
					options.Shows(GitHubIssuesOptions.NumberField)
						? "#" + item.Number.ToString(CultureInfo.InvariantCulture)
						: null,
					item.Title,
					Detail(item, options),
					options.Shows(GitHubIssuesOptions.LabelsField) && item.Labels.Count > 0
						? GitHubWidgetStyle.LabelColor(item.Labels[0].Color)
						: options.Accent,
					Uri.TryCreate(item.Url, UriKind.Absolute, out var url) ? url : null))
			];
	}

	private static string? Detail(GitHubIssueItem item, GitHubIssuesOptions options)
	{
		var parts = new List<string>(3);
		if (options.Shows(GitHubIssuesOptions.RepositoryField))
		{
			parts.Add(item.Repository);
		}

		if (options.Shows(GitHubIssuesOptions.LabelsField) && item.Labels.Count > 0)
		{
			parts.Add(string.Join(", ", item.Labels.Select(label => label.Name)));
		}

		if (options.Shows(GitHubIssuesOptions.AssigneeField) && item.Assignees.Count > 0)
		{
			parts.Add(string.Join(", ", item.Assignees.Select(login => "@" + login)));
		}

		return parts.Count == 0 ? null : string.Join(Separator, parts);
	}

	private sealed class View(GitHubWidgetViewContext context, GitHubIssuesOptions options)
	{
		private GitHubIssueSearch? Search => context.State.Value.Data<GitHubIssueSearch>();

		private long Total => Search?.Total ?? 0;

		public UiStack Counter(string key)
		{
			return GitHubWidgetParts.Counter(key,
				() => GitHubWidgetStyle.Compact(Total),
				() => Strings.CounterLabel(),
				() => options.Accent,
				OpenSearch);
		}

		public UiStack Rows(string key, int maximum)
		{
			return GitHubWidgetParts.Rows(key,
				() => GitHubIssuesView.Rows(Search, options),
				maximum,
				() => Strings.Empty(),
				context.Commands.Open);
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
						Text = UiText.Optional(() => Strings.Summary((int)Math.Min(Total, int.MaxValue))),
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
