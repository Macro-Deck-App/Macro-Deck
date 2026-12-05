using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using IssueStrings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Issues;
using PullRequestStrings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.PullRequests;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Repository;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubRepositoryView
{
	private const string NoValue = "—";

	public static UiElement Body(GitHubWidgetViewContext context, GitHubRepositoryOptions options)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);

		var repository = options.Repository
			?? context.State.Value.Results.Select(result => result.Demand)
				.FirstOrDefault(demand => demand.Kind == GitHubDemandKind.Repository)
				?.Params.Repository;
		if (repository is null)
		{
			return new UiTextRun
			{
				Key = "noRepository",
				Text = Strings.NoRepository(),
				Size = GitHubWidgetStyle.Text,
				Role = UiComponentTextRoles.Muted,
				Fill = true,
				MaxLines = 3
			};
		}

		var view = new View(context, options, repository);
		return GitHubWidgetParts.Tiered("repository",
			() => view.Tile("small", options.VisibleMetrics[0], true),
			new GitHubTier("large", 1.5, 1.5, () => view.Grid("large", options.VisibleMetrics.Count)),
			new GitHubTier("wide", 1.5, null, () => view.Grid("wide", Math.Min(options.VisibleMetrics.Count, 4))),
			new GitHubTier("tall", null, 1.5, () => view.Grid("tall", Math.Min(options.VisibleMetrics.Count, 4))));
	}

	public static Uri? Page(GitHubWidgetState state, GitHubRepositoryOptions options)
	{
		ArgumentNullException.ThrowIfNull(state);
		ArgumentNullException.ThrowIfNull(options);

		return options.Repository is { } repository ? GitHubUrls.Repository(state.Endpoints, repository) : null;
	}

	private static UiText Label(string metric)
	{
		return metric switch
		{
			GitHubRepositoryOptions.StarsMetric => Strings.Stars(),
			GitHubRepositoryOptions.ForksMetric => Strings.Forks(),
			GitHubRepositoryOptions.WatchersMetric => Strings.Watchers(),
			GitHubRepositoryOptions.IssuesMetric => IssueStrings.CounterLabel(),
			GitHubRepositoryOptions.PullRequestsMetric => PullRequestStrings.CounterLabel(),
			GitHubRepositoryOptions.ReleaseMetric => Strings.LatestRelease(),
			_ => Strings.Downloads()
		};
	}

	private sealed class View(GitHubWidgetViewContext context, GitHubRepositoryOptions options, string repository)
	{
		private GitHubRepository? Details
			=> context.State.Value.Data<GitHubRepository>(GitHubDemand.ForRepository(GitHubDemandKind.Repository,
				repository));

		private GitHubRelease? Release
			=> context.State.Value.Data<GitHubLatestRelease>(
					GitHubDemand.ForRepository(GitHubDemandKind.LatestRelease, repository))
				?.Release;

		public UiGrid Grid(string key, int count)
		{
			return new UiGrid
			{
				Key = key,
				Columns = Math.Min(count, count > 4 ? 3 : 2),
				Gap = GitHubWidgetStyle.Spacing,
				Fill = true,
				Children = [.. options.VisibleMetrics.Take(count).Select(metric => Tile(metric, metric, false))]
			};
		}

		public UiStack Tile(string key, string metric, bool large)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Justify = UiComponentJustify.Center,
				Align = UiComponentAlignments.Center,
				Fill = true,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => Open(metric))],
				Children =
				[
					new UiTextRun
					{
						Key = "value",
						Text = UiText.From(() => Value(metric)),
						Size = large ? GitHubWidgetStyle.CountText : GitHubWidgetStyle.StatText,
						MinSize = large ? GitHubWidgetStyle.TitleText : GitHubWidgetStyle.Text,
						Weight = UiComponentTextWeights.Bold,
						Color = UiValue.From(() => options.Accent),
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					},
					new UiTextRun
					{
						Key = "label",
						Text = Label(metric),
						Size = GitHubWidgetStyle.SmallText,
						Role = UiComponentTextRoles.Muted,
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					}
				]
			};
		}

		private string Value(string metric)
		{
			return metric switch
			{
				GitHubRepositoryOptions.ReleaseMetric => Release?.TagName is { Length: > 0 } tag ? tag : NoValue,
				GitHubRepositoryOptions.DownloadsMetric => Release is { } release
					? GitHubWidgetStyle.Compact(release.Downloads)
					: NoValue,
				_ => Details is { } details ? GitHubWidgetStyle.Compact(Count(details, metric)) : NoValue
			};
		}

		private static long Count(GitHubRepository details, string metric)
		{
			return metric switch
			{
				GitHubRepositoryOptions.StarsMetric => details.Stars,
				GitHubRepositoryOptions.ForksMetric => details.Forks,
				GitHubRepositoryOptions.WatchersMetric => details.Watchers,
				GitHubRepositoryOptions.IssuesMetric => details.OpenIssues,
				_ => details.OpenPullRequests
			};
		}

		private UiEventOutcome Open(string metric)
		{
			if (metric is GitHubRepositoryOptions.ReleaseMetric or GitHubRepositoryOptions.DownloadsMetric
				&& Release?.Url is { } url)
			{
				return context.Commands.OpenText(url);
			}

			return context.Commands.Open(GitHubUrls.Repository(context.State.Value.Endpoints, repository));
		}
	}
}
