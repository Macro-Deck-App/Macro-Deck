using System.Globalization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using CalendarStrings = MacroDeckHost.Localization.AppStrings.Widgets.Calendar;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Activity;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubActivityView
{
	public static UiElement Body(GitHubWidgetViewContext context, GitHubActivityOptions options, TimeProvider time)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(time);

		var view = new View(context, options, time);
		return GitHubWidgetParts.Tiered("activity",
			() => view.Small("small"),
			new GitHubTier("large", 2.5, 1.5, () => view.Large("large")),
			new GitHubTier("medium", 1.5, null, () => view.Medium("medium")));
	}

	public static Uri? Profile(GitHubWidgetState state, GitHubActivityOptions options)
	{
		ArgumentNullException.ThrowIfNull(state);
		ArgumentNullException.ThrowIfNull(options);

		return options.Login(state.Account) is { } login ? state.Endpoints.Path(login) : null;
	}

	private sealed class View(GitHubWidgetViewContext context, GitHubActivityOptions options, TimeProvider time)
	{
		private readonly Lock _sync = new();
		private GitHubActivityCalendar? _calendar;
		private GitHubContributions? _source;

		private GitHubActivityStats Stats => Calendar().Stats;

		public UiStack Small(string key)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Justify = UiComponentJustify.Center,
				Align = UiComponentAlignments.Center,
				Fill = true,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => Open())],
				Children =
				[
					new UiTextRun
					{
						Key = "today",
						Text = UiText.From(() => Stats.Today.ToString(CultureInfo.InvariantCulture)),
						Size = GitHubWidgetStyle.CountText,
						MinSize = GitHubWidgetStyle.TitleText,
						Weight = UiComponentTextWeights.Bold,
						Color = UiValue.From(() => options.Accent),
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					},
					new UiTextRun
					{
						Key = "todayLabel",
						Text = CalendarStrings.Today(),
						Size = GitHubWidgetStyle.SmallText,
						Role = UiComponentTextRoles.Muted,
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					},
					new UiTextRun
					{
						Key = "streak",
						Text = UiText.Optional(() => Strings.Streak(Stats.CurrentStreak)),
						Size = GitHubWidgetStyle.SmallText,
						Weight = UiComponentTextWeights.Medium,
						Role = UiComponentTextRoles.Secondary,
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					}
				]
			};
		}

		public UiStack Medium(string key)
		{
			var weeks = Math.Min(options.Weeks, GitHubActivityOptions.RecentWeeks);

			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Justify = UiComponentJustify.Center,
				Gap = GitHubWidgetStyle.Spacing,
				Fill = true,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => Open())],
				Children =
				[
					Heatmap("heat", weeks),
					new UiTextRun
					{
						Key = "streak",
						Text = UiText.Optional(() => Strings.Streak(Stats.CurrentStreak)),
						Size = GitHubWidgetStyle.SmallText,
						Role = UiComponentTextRoles.Secondary,
						MaxLines = 1
					}
				]
			};
		}

		public UiStack Large(string key)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Justify = UiComponentJustify.Center,
				Gap = GitHubWidgetStyle.Spacing,
				Fill = true,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => Open())],
				Children =
				[
					Heatmap("heat", options.Weeks),
					new UiStack
					{
						Key = "stats",
						Direction = UiComponentDirections.Horizontal,
						Gap = GitHubWidgetStyle.Gap,
						Children =
						[
							Stat("total", () => GitHubWidgetStyle.Compact(Stats.Total), Strings.Contributions()),
							Stat("todayStat",
								() => Stats.Today.ToString(CultureInfo.InvariantCulture),
								CalendarStrings.Today()),
							Stat("current",
								() => Stats.CurrentStreak.ToString(CultureInfo.InvariantCulture),
								Strings.CurrentStreak()),
							Stat("longest",
								() => Stats.LongestStreak.ToString(CultureInfo.InvariantCulture),
								Strings.LongestStreak())
						]
					}
				]
			};
		}

		private UiModifier Heatmap(string key, int weeks)
		{
			return new UiModifier
			{
				Key = key + "Frame",
				Frame = new UiFrame { AspectRatio = weeks / 7d },
				Fill = true,
				Child = new UiGrid
				{
					Key = key,
					Columns = weeks,
					Rows = 7,
					Gap = GitHubWidgetStyle.CellGap,
					Children =
					[
						.. Enumerable.Range(0, GitHubActivityCalendar.CellCount(weeks))
							.Select(index => new UiShape
							{
								Key = "c" + index.ToString(CultureInfo.InvariantCulture),
								Shape = UiComponentShapes.RoundedRectangle,
								CornerRadius = GitHubWidgetStyle.CellGap,
								Color = UiValue.From(() => Calendar().Cell(index, weeks, options.Accent))
							})
					]
				}
			};
		}

		private UiStack Stat(string key, Func<string> value, UiText label)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Align = UiComponentAlignments.Center,
				Fill = true,
				Children =
				[
					new UiTextRun
					{
						Key = "value",
						Text = UiText.From(value),
						Size = GitHubWidgetStyle.Text,
						Weight = UiComponentTextWeights.SemiBold,
						Color = UiValue.From(() => options.Accent),
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					},
					new UiTextRun
					{
						Key = "label",
						Text = label,
						Size = GitHubWidgetStyle.SmallText,
						Role = UiComponentTextRoles.Muted,
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					}
				]
			};
		}

		private GitHubActivityCalendar Calendar()
		{
			var contributions = context.State.Value.Data<GitHubContributions>();
			var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
			lock (_sync)
			{
				if (_calendar is null || !ReferenceEquals(_source, contributions) || _calendar.Today != today)
				{
					_calendar = GitHubActivityCalendar.From(contributions, today);
					_source = contributions;
				}

				return _calendar;
			}
		}

		private UiEventOutcome Open()
		{
			return context.Commands.Open(Profile(context.State.Value, options));
		}
	}
}
