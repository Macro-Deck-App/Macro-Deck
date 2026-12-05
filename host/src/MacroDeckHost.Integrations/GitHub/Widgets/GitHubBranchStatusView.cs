using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using RelativeTime = MacroDeckHost.Localization.AppStrings.Settings.RelativeTime;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.BranchStatus;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubBranchStatusView
{
	public static UiElement Body(
		GitHubWidgetViewContext context,
		GitHubBranchStatusOptions options,
		TimeProvider time)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(time);

		if (!options.IsComplete)
		{
			return Hint(Strings.ChooseBranch());
		}

		var view = new View(context, options, time);
		return GitHubWidgetParts.Tiered("branch",
			() => view.Counts("small"),
			new GitHubTier("large", 1.5, 1.5, () => view.Detailed("large")),
			new GitHubTier("tall", null, 1.5, () => view.Detailed("tall")),
			new GitHubTier("wide", 1.5, null, () => view.Beside("wide")));
	}

	public static UiText Ago(DateTimeOffset? at, DateTimeOffset now)
	{
		if (at is not { } moment)
		{
			return UiText.None();
		}

		var elapsed = now - moment;
		return elapsed.TotalMinutes switch
		{
			< 1 => RelativeTime.JustNow(),
			< 60 => RelativeTime.MinutesAgo((int)elapsed.TotalMinutes),
			< 60 * 24 => RelativeTime.HoursAgo((int)elapsed.TotalHours),
			_ => RelativeTime.DaysAgo((int)Math.Min(elapsed.TotalDays, int.MaxValue))
		};
	}

	public static string CheckColor(GitHubCheckState state)
	{
		return state switch
		{
			GitHubCheckState.Passing => GitHubWidgetStyle.Open,
			GitHubCheckState.Failing => GitHubWidgetStyle.Closed,
			GitHubCheckState.Pending => GitHubWidgetStyle.Pending,
			_ => GitHubWidgetStyle.Neutral
		};
	}

	public static UiText CheckLabel(GitHubCheckState state)
	{
		return state switch
		{
			GitHubCheckState.Passing => Strings.Checks.Passing(),
			GitHubCheckState.Failing => Strings.Checks.Failing(),
			GitHubCheckState.Pending => Strings.Checks.Pending(),
			_ => Strings.Checks.None()
		};
	}

	private static UiTextRun Hint(UiText text)
	{
		return new UiTextRun
		{
			Key = "hint",
			Text = text,
			Size = GitHubWidgetStyle.Text,
			MinSize = GitHubWidgetStyle.SmallText,
			Role = UiComponentTextRoles.Muted,
			MaxLines = 3
		};
	}

	private sealed class View(GitHubWidgetViewContext context, GitHubBranchStatusOptions options, TimeProvider time)
	{
		private GitHubWidgetState State => context.State.Value;

		private GitHubComparison? Comparison => State.Data<GitHubComparison>(options.Compare);

		private GitHubCommit? Commit
			=> State.Data<GitHubList<GitHubCommit>>(options.Commits) is { Count: > 0 } commits ? commits[0] : null;

		private GitHubCheckState Checks
			=> GitHubBranchStatusOptions.Checks(State.Data<GitHubCombinedStatus>(options.Statuses),
				State.Data<GitHubCheckRuns>(options.CheckRuns));

		public UiStack Counts(string key)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				Gap = GitHubWidgetStyle.Gap,
				Fill = true,
				Children =
				[
					GitHubWidgetParts.Counter("ahead",
						() => Count(Comparison?.AheadBy),
						() => Strings.Ahead(),
						() => options.Accent,
						OpenCompare),
					GitHubWidgetParts.Counter("behind",
						() => Count(Comparison?.BehindBy),
						() => Strings.Behind(),
						() => Comparison is { BehindBy: > 0 } ? GitHubWidgetStyle.Pending : GitHubWidgetStyle.Neutral,
						OpenCompare)
				]
			};
		}

		public UiStack Beside(string key)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				Gap = GitHubWidgetStyle.Gap,
				Fill = true,
				Children =
				[
					Counts("counts"),
					new UiStack
					{
						Key = "side",
						Direction = UiComponentDirections.Vertical,
						Justify = UiComponentJustify.Center,
						Gap = GitHubWidgetStyle.Gap,
						Fill = true,
						Children = [CommitView("commit"), CheckView("checks")]
					}
				]
			};
		}

		public UiStack Detailed(string key)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = GitHubWidgetStyle.Spacing,
				Fill = true,
				Children = [Counts("counts"), CommitView("commit"), CheckView("checks")]
			};
		}

		private UiStack CommitView(string key)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => context.Commands.OpenText(Commit?.Url))],
				Children =
				[
					new UiTextRun
					{
						Key = "message",
						Text = UiText.From(() => Commit?.Message),
						Size = GitHubWidgetStyle.Text,
						MinSize = GitHubWidgetStyle.SmallText,
						Role = UiComponentTextRoles.Primary,
						MaxLines = 1
					},
					new UiStack
					{
						Key = "meta",
						Direction = UiComponentDirections.Horizontal,
						Gap = GitHubWidgetStyle.Gap,
						Children =
						[
							new UiTextRun
							{
								Key = "author",
								Text = UiText.From(() => Commit?.Author),
								Size = GitHubWidgetStyle.SmallText,
								Weight = UiComponentTextWeights.Medium,
								Role = UiComponentTextRoles.Secondary,
								MaxLines = 1
							},
							new UiTextRun
							{
								Key = "time",
								Text = UiText.Optional(() => Ago(Commit?.Date, time.GetUtcNow())),
								Size = GitHubWidgetStyle.SmallText,
								Role = UiComponentTextRoles.Muted,
								MaxLines = 1
							}
						]
					}
				]
			};
		}

		private UiStack CheckView(string key)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				Gap = GitHubWidgetStyle.Gap,
				Children =
				[
					GitHubWidgetFrame.Dot("dot", () => CheckColor(Checks)),
					new UiTextRun
					{
						Key = "label",
						Text = UiText.Optional(() => CheckLabel(Checks)),
						Size = GitHubWidgetStyle.SmallText,
						Role = UiComponentTextRoles.Secondary,
						MaxLines = 1
					}
				]
			};
		}

		private static string Count(int? value)
		{
			return value is { } count ? GitHubWidgetStyle.Compact(count) : "-";
		}

		private UiEventOutcome OpenCompare()
		{
			var url = Comparison?.Url is { } text && Uri.TryCreate(text, UriKind.Absolute, out var parsed)
				? parsed
				: options.CompareUrl(State.Endpoints);
			return context.Commands.Open(url);
		}
	}
}
