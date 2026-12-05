using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using Common = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Common;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Commits;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubCommitsView
{
	public const int Levels = 6;

	private const int ShortSha = 7;

	public static UiElement Body(GitHubWidgetViewContext context, GitHubCommitsOptions options)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);

		var view = new View(context, options);
		return GitHubWidgetLines.Gate(() => context.State.Value.Results.Count == 0,
			() => Common.NoRepository(),
			() => GitHubWidgetParts.Tiered("commits",
				() => view.Counter("small"),
				new GitHubTier("large", 1.5, 2.5, () => view.Combined("large", 4)),
				new GitHubTier("tall", null, 1.5, () => view.Lines("tall", 4, false)),
				new GitHubTier("wide", 1.5, null, () => view.Chart("wide"))));
	}

	public static IReadOnlyList<int> Counts(
		GitHubCommitsOptions options,
		GitHubList<GitHubCommit>? commits,
		GitHubCommitActivity? activity,
		DateTimeOffset now)
	{
		ArgumentNullException.ThrowIfNull(options);

		var periods = options.Periods;
		if (options.Daily)
		{
			var today = DateOnly.FromDateTime(now.ToLocalTime().DateTime);
			var days = (commits ?? GitHubList<GitHubCommit>.Empty)
				.Where(commit => commit.Date is not null)
				.Select(commit => DateOnly.FromDateTime(commit.Date!.Value.ToLocalTime().DateTime))
				.ToList();
			return
			[
				.. Enumerable.Range(0, periods)
					.Select(offset => today.AddDays(offset - periods + 1))
					.Select(day => days.Count(date => date == day))
			];
		}

		var weeks = activity?.Weeks.Select(week => week.Total).TakeLast(periods).ToList() ?? [];
		return [.. Enumerable.Repeat(0, periods - weeks.Count), .. weeks];
	}

	public static IReadOnlyList<GitHubLine> Lines(GitHubList<GitHubCommit>? commits, string accent)
	{
		return commits is null
			? []
			:
			[
				.. commits.Select(commit => new GitHubLine(commit.Sha,
					commit.Message,
					LocalizedText.FromLiteral(Detail(commit)),
					commit.Date,
					accent,
					Uri.TryCreate(commit.Url, UriKind.Absolute, out var url) ? url : null))
			];
	}

	private static string Detail(GitHubCommit commit)
	{
		var sha = commit.Sha.Length > ShortSha ? commit.Sha[..ShortSha] : commit.Sha;
		return commit.Author is { Length: > 0 } author ? author + " · " + sha : sha;
	}

	private sealed class View(GitHubWidgetViewContext context, GitHubCommitsOptions options)
	{
		private GitHubCommitActivity? _activity;

		private GitHubWidgetState State => context.State.Value;

		private GitHubList<GitHubCommit>? Commits => Data<GitHubList<GitHubCommit>>(GitHubDemandKind.Commits);

		private GitHubCommitActivity? Activity
		{
			get
			{
				if (Data<GitHubCommitActivity>(GitHubDemandKind.CommitActivity) is { Pending: false } current)
				{
					_activity = current;
				}

				return _activity;
			}
		}

		private bool Computing => !options.Daily && Activity is null;

		private IReadOnlyList<int> Counts => GitHubCommitsView.Counts(options, Commits, Activity, GitHubWidgetTime.Now);

		public UiStack Counter(string key)
		{
			return GitHubWidgetParts.Counter(key,
				() => GitHubWidgetStyle.Compact(Counts.Sum()),
				() => Strings.CounterLabel(),
				() => options.Accent,
				OpenPage);
		}

		public UiStack Lines(string key, int maximum, bool times)
		{
			return GitHubWidgetLines.List(key,
				() => GitHubCommitsView.Lines(Commits, options.Accent),
				maximum,
				() => Strings.Empty(),
				context.Commands.Open,
				times);
		}

		public UiStack Combined(string key, int maximum)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = GitHubWidgetStyle.Spacing,
				Fill = true,
				Children = [Chart("chart"), Lines("lines", maximum, true)]
			};
		}

		public UiStack Chart(string key)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = GitHubWidgetStyle.Spacing,
				Fill = true,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => OpenPage())],
				Children =
				[
					new UiTextRun
					{
						Key = "summary",
						Text = UiText.Optional(() => Computing
							? Strings.Computing()
							: Strings.Summary(Counts.Sum())),
						Size = GitHubWidgetStyle.Text,
						Weight = UiComponentTextWeights.SemiBold,
						Color = UiValue.From(() => options.Accent),
						MaxLines = 1
					},
					new UiGrid
					{
						Key = "bars",
						Columns = options.Periods,
						Rows = Levels,
						Gap = GitHubWidgetStyle.CellGap,
						Fill = true,
						Children = [.. Cells()]
					}
				]
			};
		}

		private IEnumerable<UiElement> Cells()
		{
			for (var row = 0; row < Levels; row++)
			{
				for (var column = 0; column < options.Periods; column++)
				{
					var level = Levels - row;
					var index = column;
					yield return new UiStack
					{
						Key = string.Create(CultureInfo.InvariantCulture, $"r{row}c{column}"),
						Direction = UiComponentDirections.Vertical,
						Children =
						[
							new UiWhen
							{
								Key = "gate",
								Condition = () => Height(index) >= level,
								Content = () => new UiShape
								{
									Key = "cell",
									Shape = UiComponentShapes.RoundedRectangle,
									CornerRadius = GitHubWidgetStyle.CellGap,
									Color = UiValue.From(() => options.Accent),
									Fill = true
								}
							}
						]
					};
				}
			}
		}

		private int Height(int index)
		{
			var counts = Counts;
			var maximum = counts.Count == 0 ? 0 : counts.Max();
			if (maximum == 0 || index >= counts.Count || counts[index] == 0)
			{
				return 0;
			}

			return Math.Max(1, (int)Math.Ceiling(counts[index] * (double)Levels / maximum));
		}

		private T? Data<T>(GitHubDemandKind kind)
			where T : class
		{
			return State.Results.FirstOrDefault(result => result.Demand.Kind == kind)?.Result?.Data as T;
		}

		private UiEventOutcome OpenPage()
		{
			return State.First?.Demand.Params.Repository is { } repository
				? context.Commands.Open(options.Page(State.Endpoints, repository))
				: UiEventOutcome.Accepted;
		}
	}
}
