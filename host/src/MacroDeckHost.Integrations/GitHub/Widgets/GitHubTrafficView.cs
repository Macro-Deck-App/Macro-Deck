using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Traffic;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubTrafficView
{
	private const double ChartTop = 0.6;

	public static UiElement Tile(
		GitHubWidgetViewContext context,
		GitHubTrafficOptions options,
		Func<UiText> title,
		Func<Uri?> headerUrl)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(title);
		ArgumentNullException.ThrowIfNull(headerUrl);

		if (options.Repository is null)
		{
			return GitHubWidgetFrame.Build(context, title, headerUrl, Hint);
		}

		var view = new View(context, options);

		UiElement Frame(string key, Func<UiElement> body, Func<UiElement>? backdrop)
		{
			return GitHubWidgetFrame.Build(context, title, headerUrl, body, false, backdrop, key);
		}

		// The tier is chosen from the whole tile, so the full-tile chart and the body always agree.
		return new UiResponsive
		{
			Key = GitHubWidgetFrame.Root,
			Fill = true,
			Default = Frame("smallTile", () => view.Views("small"), null),
			Variants =
			[
				new UiResponsiveVariant
				{
					MinWidth = 1.5,
					MinHeight = 1.5,
					Content = Frame("largeTile",
						() => view.Charted("large", view.Both("stats")),
						() => view.Plot("chartLarge"))
				},
				new UiResponsiveVariant
				{
					MinHeight = 1.5,
					Content = Frame("tallTile",
						() => view.Charted("tall", view.Views("stats")),
						() => view.Plot("chartTall"))
				},
				new UiResponsiveVariant { MinWidth = 1.5, Content = Frame("wideTile", () => view.Both("wide"), null) }
			]
		};
	}

	public static LocalizedString ChartLabel(string chart)
	{
		return chart switch
		{
			GitHubTrafficOptions.UniqueViewsChart => Strings.UniqueViews(),
			GitHubTrafficOptions.ClonesChart => Strings.Clones(),
			GitHubTrafficOptions.UniqueClonesChart => Strings.UniqueClones(),
			_ => Strings.Views()
		};
	}

	private static UiTextRun Hint()
	{
		return new UiTextRun
		{
			Key = "hint",
			Text = Strings.ChooseRepository(),
			Size = GitHubWidgetStyle.Text,
			MinSize = GitHubWidgetStyle.SmallText,
			Role = UiComponentTextRoles.Muted,
			MaxLines = 3
		};
	}

	private sealed class View(GitHubWidgetViewContext context, GitHubTrafficOptions options)
	{
		private GitHubTraffic? ViewData => context.State.Value.Data<GitHubTraffic>(options.Views);

		private GitHubTraffic? CloneData => context.State.Value.Data<GitHubTraffic>(options.Clones);

		public UiStack Views(string key)
		{
			return Stat(key,
				() => ViewData,
				() => Strings.Views(),
				count => Strings.UniqueVisitors(count));
		}

		public UiStack Both(string key)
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
					Views("views"),
					Stat("clones",
						() => CloneData,
						() => Strings.Clones(),
						count => Strings.UniqueCloners(count))
				]
			};
		}

		public UiStack Charted(string key, UiStack stats)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = GitHubWidgetStyle.Spacing,
				Fill = true,
				Children =
				[
					stats,
					new UiStack
					{
						Key = "plot",
						Direction = UiComponentDirections.Vertical,
						Fill = true,
						Children =
						[
							new UiTextRun
							{
								Key = "chartLabel",
								Text = ChartLabel(options.Chart),
								Size = GitHubWidgetStyle.SmallText,
								Role = UiComponentTextRoles.Muted,
								MaxLines = 1
							}
						]
					}
				]
			};
		}

		public UiStack Plot(string key)
		{
			return new UiStack { Key = key, Direction = UiComponentDirections.Vertical, Children = [Chart("chart")] };
		}

		private UiChart Chart(string key)
		{
			return new UiChart
			{
				Key = key,
				Points = UiValue.From(() => options.Points(ViewData, CloneData)),
				Color = UiValue.From(() => options.Accent),
				Thickness = UiSize.Capped(2d / UiLength.Cell, 2.5),
				PlotTop = ChartTop,
				Fill = true,
				Fallback = new UiTextRun { Key = "chartFallback", Text = UiText.Of(string.Empty) }
			};
		}

		private UiStack Stat(
			string key,
			Func<GitHubTraffic?> traffic,
			Func<UiText> label,
			Func<int, UiText> unique)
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
						Key = "value",
						Text = UiText.From(() => GitHubWidgetStyle.Compact(traffic()?.Count ?? 0)),
						Size = GitHubWidgetStyle.CountText,
						MinSize = GitHubWidgetStyle.TitleText,
						Weight = UiComponentTextWeights.Bold,
						Color = UiValue.From(() => options.Accent),
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					},
					new UiTextRun
					{
						Key = "label",
						Text = UiText.Optional(label),
						Size = GitHubWidgetStyle.SmallText,
						Role = UiComponentTextRoles.Secondary,
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					},
					new UiTextRun
					{
						Key = "unique",
						Text = UiText.Optional(() => unique((int)Math.Min(traffic()?.Uniques ?? 0, int.MaxValue))),
						Size = GitHubWidgetStyle.SmallText,
						Role = UiComponentTextRoles.Muted,
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					}
				]
			};
		}

		private UiEventOutcome Open()
		{
			return context.Commands.Open(context.State.Value.Endpoints.Path(options.Repository + "/graphs/traffic"));
		}
	}
}
