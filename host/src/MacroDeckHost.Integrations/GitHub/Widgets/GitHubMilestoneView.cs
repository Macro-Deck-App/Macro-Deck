using System.Globalization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Milestone;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubMilestoneView
{
	public static UiElement Body(GitHubWidgetViewContext context, GitHubMilestoneOptions options, TimeProvider time)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(time);

		if (options.Demand is null)
		{
			return Message("hint", () => Strings.ChooseRepository());
		}

		var view = new View(context, options, time);
		return new UiStack
		{
			Key = "milestone",
			Direction = UiComponentDirections.Vertical,
			Fill = true,
			Children =
			[
				new UiWhen
				{
					Key = "missingGate",
					Condition = () => view.Selected is null,
					Content = () => Message("missing", () => Strings.NotFound())
				},
				new UiWhen
				{
					Key = "foundGate",
					Condition = () => view.Selected is not null,
					Content = () => GitHubWidgetParts.Tiered("tiers",
						() => view.Compact("small"),
						new GitHubTier("large", 1.5, 1.5, () => view.Detailed("large")),
						new GitHubTier("tall", null, 1.5, () => view.Detailed("tall")),
						new GitHubTier("wide", 1.5, null, () => view.Detailed("wide")))
				}
			]
		};
	}

	public static string Percent(GitHubMilestone? milestone)
	{
		return milestone is null
			? "-"
			: Math.Round(milestone.Progress * 100, MidpointRounding.ToZero).ToString("0", CultureInfo.InvariantCulture)
			+ "%";
	}

	public static UiText Due(GitHubMilestone? milestone, DateTimeOffset now)
	{
		if (milestone is null)
		{
			return UiText.None();
		}

		if (!GitHubMilestoneOptions.IsOpen(milestone))
		{
			return Strings.Closed();
		}

		if (GitHubMilestoneOptions.DaysLeft(milestone, now) is not { } days)
		{
			return Strings.NoDueDate();
		}

		return days switch
		{
			0 => Strings.DueToday(),
			> 0 => Strings.DueIn(days),
			_ => Strings.Overdue(-days)
		};
	}

	public static bool IsOverdue(GitHubMilestone? milestone, DateTimeOffset now)
	{
		return milestone is not null
			&& GitHubMilestoneOptions.IsOpen(milestone)
			&& GitHubMilestoneOptions.DaysLeft(milestone, now) < 0;
	}

	private static UiTextRun Message(string key, Func<UiText> text)
	{
		return new UiTextRun
		{
			Key = key,
			Text = UiText.Optional(text),
			Size = GitHubWidgetStyle.Text,
			MinSize = GitHubWidgetStyle.SmallText,
			Role = UiComponentTextRoles.Muted,
			MaxLines = 3
		};
	}

	private sealed class View(GitHubWidgetViewContext context, GitHubMilestoneOptions options, TimeProvider time)
	{
		public GitHubMilestone? Selected
			=> options.Select(context.State.Value.Data<GitHubList<GitHubMilestone>>(options.Demand!));

		public UiStack Compact(string key)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = GitHubWidgetStyle.Spacing,
				Fill = true,
				Children =
				[
					GitHubWidgetParts.Counter("progress",
						() => Percent(Selected),
						() => Strings.Remaining((int)Math.Min(Selected?.OpenIssues ?? 0, int.MaxValue)),
						() => options.Accent,
						Open),
					Bar("bar")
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
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => Open())],
				Children =
				[
					new UiWhen
					{
						Key = "nameGate",
						Condition = () => options.Title is not null,
						Content = () => new UiTextRun
						{
							Key = "name",
							Text = UiText.From(() => Selected?.Title),
							Size = GitHubWidgetStyle.Text,
							Weight = UiComponentTextWeights.SemiBold,
							Role = UiComponentTextRoles.Primary,
							MaxLines = 1
						}
					},
					GitHubWidgetParts.Counter("progress",
						() => Percent(Selected),
						() => Strings.Remaining((int)Math.Min(Selected?.OpenIssues ?? 0, int.MaxValue)),
						() => options.Accent),
					Bar("bar"),
					new UiTextRun
					{
						Key = "due",
						Text = UiText.Optional(() => Due(Selected, time.GetUtcNow())),
						Size = GitHubWidgetStyle.SmallText,
						Color = UiValue.From(() => IsOverdue(Selected, time.GetUtcNow())
							? GitHubWidgetStyle.Closed
							: string.Empty),
						Role = UiComponentTextRoles.Muted,
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					}
				]
			};
		}

		private UiRangeBar Bar(string key)
		{
			return GitHubWidgetParts.Bar(key, () => Selected?.Progress ?? 0, () => options.Accent);
		}

		private UiEventOutcome Open()
		{
			return context.Commands.OpenText(Selected?.Url);
		}
	}
}
