using System.Globalization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;
using MacroDeckHost.Integrations.Jira.Protocol;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.Jira;

namespace MacroDeckHost.Integrations.Jira.Widgets;

internal sealed record JiraWidgetCommands(Func<Uri?, UiEventOutcome> Open)
{
	public static readonly JiraWidgetCommands None = new(_ => UiEventOutcome.Accepted);
}

internal sealed record JiraWidgetLayout(
	string Key,
	double Header,
	double Title,
	double Row,
	double Text,
	double KeyText,
	int Rows,
	bool Stacked,
	int SummaryLines,
	bool ShowAssignee,
	int MessageLines);

internal static class JiraWidgetView
{
	public const string Root = "jira";

	private const string ProgressColor = "#579dff";
	private const string ProgressDoneColor = "#4bce97";
	private const double SectionGap = 0.02;
	private const double RowGap = 0.015;
	private const double KeyCharWidth = 0.62;
	private const double HeaderCountSize = 1.15;
	private const double HeaderDigitWidth = 0.7;
	private const double PageButtonWidth = 3.2;
	private const double RowTextOfCross = 0.6;

	public static readonly JiraWidgetLayout Compact = new("compact", 0.22, 0.13, 0, 0.13, 0.09, 0, false, 3, false, 1);

	public static readonly JiraWidgetLayout Wide = new("wide", 0.22, 0.13, 0.25, 0.13, 0.1, 2, false, 2, true, 1);

	public static readonly JiraWidgetLayout Tall = new("tall", 0.22, 0.13, 0.32, 0.12, 0.09, 4, true, 12, true, 3);

	public static readonly JiraWidgetLayout Large = new("large", 0.13, 0.075, 0.17, 0.085, 0.07, 4, false, 7, true, 3);

	private static readonly (double MaxAspect, int Rows, int SummaryLines)[] _largeHeights =
	[
		(0.405, 12, 23),
		(0.52, 9, 17),
		(0.62, 7, 13),
		(0.7, 6, 11),
		(0.85, 5, 9)
	];

	private static readonly (double MinHeight, int Rows, int SummaryLines)[] _tallHeights =
	[
		(4.5, 13, 33),
		(3.5, 10, 26),
		(2.5, 7, 19),
		(1.5, 4, 12)
	];

	public static UiElement Build(
		UiState<JiraViewState> state,
		JiraWidgetOptions options,
		UiState<JiraIconResources> icons,
		JiraWidgetCommands commands,
		int cornerRadius = UiWidgetSafeArea.DefaultCornerRadius,
		string? backgroundColor = null)
	{
		ArgumentNullException.ThrowIfNull(state);
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(icons);
		ArgumentNullException.ThrowIfNull(commands);

		var builder = new Builder(state,
			options,
			icons,
			commands,
			UiWidgetSafeArea.For(cornerRadius),
			backgroundColor is { } background ? UiValue.Of(background) : UiValue.None<string>());

		return new UiResponsive
		{
			Key = Root,
			Default = builder.Layout(Compact),
			Variants =
			[
				.. _largeHeights.Select(height => new UiResponsiveVariant
				{
					MinWidth = 1.5,
					MinHeight = 1.5,
					MaxAspect = height.MaxAspect,
					Content = builder.Layout(Large with
					{
						Key = Taller(Large, height.Rows), Rows = height.Rows, SummaryLines = height.SummaryLines
					})
				}),
				new UiResponsiveVariant { MinWidth = 1.5, MinHeight = 1.5, Content = builder.Layout(Large) },
				.. _tallHeights.Select(height => new UiResponsiveVariant
				{
					MinHeight = height.MinHeight,
					Content = builder.Layout(Tall with
					{
						Key = Taller(Tall, height.Rows), Rows = height.Rows, SummaryLines = height.SummaryLines
					})
				}),
				new UiResponsiveVariant { MinWidth = 1.5, Content = builder.Layout(Wide) }
			]
		};
	}

	private static string Taller(JiraWidgetLayout layout, int rows)
	{
		return rows == layout.Rows ? layout.Key : layout.Key + rows.ToString(CultureInfo.InvariantCulture);
	}

	private sealed class Builder(
		UiState<JiraViewState> state,
		JiraWidgetOptions options,
		UiState<JiraIconResources> icons,
		JiraWidgetCommands commands,
		UiSize padding,
		UiValue<string> background)
	{
		private readonly UiState<int> _page = new(0);

		public UiStack Layout(JiraWidgetLayout layout)
		{
			return new UiStack
			{
				Key = layout.Key,
				Direction = UiComponentDirections.Vertical,
				Padding = padding,
				Background = background,
				Gap = UiSize.FromBasis(SectionGap),
				Children =
				[
					Header(layout),
					new UiWhen
					{
						Key = "unavailableGate",
						Condition = () => !state.Value.Available,
						Content = () => Unavailable(layout)
					},
					new UiWhen
					{
						Key = "availableGate",
						Condition = () => state.Value.Available,
						Content = () => Body(layout)
					}
				]
			};
		}

		private UiStack Header(JiraWidgetLayout layout)
		{
			return new UiStack
			{
				Key = "header",
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				MainSize = UiSize.FromBasis(layout.Header),
				Gap = UiSize.FromBasis(layout.Title * 0.35),
				Children =
				[
					new UiWhen
					{
						Key = "logoGate",
						Condition = () => icons.Value.Logo is not null && !(layout.Stacked && ShowsHeaderCount(layout)),
						Content = () => new UiImage
						{
							Key = "logo",
							Source = UiValue.Optional(() => Image(icons.Value.Logo)),
							Size = UiSize.FromBasis(layout.Title * 1.2),
							MainSize = UiSize.FromBasis(layout.Title * 1.2)
						}
					},
					new UiRepeat<int>
					{
						Key = "count",
						Items = UiValue.From<IReadOnlyList<int>>(()
							=> ShowsHeaderCount(layout) ? [HeaderCount().Length] : []),
						KeySelector = length => length.ToString(CultureInfo.InvariantCulture),
						Template = (length, _) => new UiTextRun
						{
							Key = "count",
							Text = UiText.From(() => HeaderCount()),
							Digits = UiValue.Of((double)length),
							Size = UiSize.FromBasis(layout.Title * HeaderCountSize),
							MainSize = UiSize.FromBasis(layout.Title * HeaderCountSize * HeaderDigitWidth * length),
							Weight = UiComponentTextWeights.Bold,
							Role = UiComponentTextRoles.Primary,
							MaxLines = 1
						}
					},
					new UiWhen
					{
						Key = "titleGate",
						Condition = () => !(layout.Stacked && ShowsPages(layout)),
						Content = () => Title(layout)
					},
					new UiWhen
					{
						Key = "spacerGate",
						Condition = () => layout.Stacked && ShowsPages(layout),
						Content = () => new UiStack { Key = "spacer", Fill = true }
					},
					new UiWhen
					{
						Key = "pageGate",
						Condition = () => ShowsPages(layout),
						Content = () => PageButton(layout)
					},
					new UiWhen
					{
						Key = "pageHoldGate",
						Condition = () => IsList(layout) && state.Value.Available && !ShowsPages(layout),
						Content = () => new UiButton
						{
							Key = "pageHold",
							MainSize = UiSize.FromBasis(0),
							Background = "transparent",
							Events = [UiEventHandler.On(UiComponentEvents.Press, () => _page.Set(NextPage(layout)))]
						}
					}
				]
			};
		}

		private UiTextRun Title(JiraWidgetLayout layout)
		{
			return new UiTextRun
			{
				Key = "title",
				Text = UiText.Optional(() => state.Value.Title),
				Size = UiSize.FromBasis(layout.Title),
				MinSize = UiSize.FromBasis(layout.Title * 0.8),
				Weight = UiComponentTextWeights.SemiBold,
				Role = UiComponentTextRoles.Primary,
				Fill = true,
				MaxLines = 1
			};
		}

		private UiButton PageButton(JiraWidgetLayout layout)
		{
			return new UiButton
			{
				Key = "page",
				MainSize = UiSize.FromBasis(layout.KeyText * PageButtonWidth),
				Background = "transparent",
				Direction = UiComponentDirections.Horizontal,
				Justify = UiComponentJustify.End,
				Align = UiComponentAlignments.Center,
				Events = [UiEventHandler.On(UiComponentEvents.Press, () => _page.Set(NextPage(layout)))],
				Children =
				[
					new UiTextRun
					{
						Key = "pageLabel",
						Text = UiText.From(() => string.Create(CultureInfo.InvariantCulture,
							$"{CurrentPage(layout) + 1}/{PageCount(layout)}")),
						Digits = UiValue.Of(3d),
						Size = UiSize.FromBasis(layout.KeyText),
						Role = UiComponentTextRoles.Muted,
						MaxLines = 1
					},
					new UiIcon
					{
						Key = "pageIcon",
						Icon = UiIcons.ChevronRight,
						Size = UiSize.FromBasis(layout.KeyText),
						MainSize = UiSize.FromBasis(layout.KeyText),
						Role = UiComponentTextRoles.Muted
					}
				]
			};
		}

		private Uri? IssueUrl(string issueKey)
		{
			return state.Value.Site is { } site ? JiraUrls.Issue(site, issueKey) : null;
		}

		private bool IsList(JiraWidgetLayout layout)
		{
			return layout.Rows > 0 && options.View is not (JiraWidgetType.IssueView or JiraWidgetType.SprintView);
		}

		private bool ShowsPages(JiraWidgetLayout layout)
		{
			return IsList(layout) && state.Value.Available && PageCount(layout) > 1;
		}

		private int PageCount(JiraWidgetLayout layout)
		{
			return Math.Max(1, (state.Value.Rows.Count + layout.Rows - 1) / layout.Rows);
		}

		private int CurrentPage(JiraWidgetLayout layout)
		{
			return Math.Min(_page.Value, PageCount(layout) - 1);
		}

		private int NextPage(JiraWidgetLayout layout)
		{
			return (CurrentPage(layout) + 1) % PageCount(layout);
		}

		private bool ShowsHeaderCount(JiraWidgetLayout layout)
		{
			return IsList(layout) && state.Value is { Available: true, Count: not null };
		}

		private string HeaderCount()
		{
			return state.Value.Count ?? string.Empty;
		}

		private UiStack Unavailable(JiraWidgetLayout layout)
		{
			return new UiStack
			{
				Key = "unavailable",
				Direction = UiComponentDirections.Vertical,
				Justify = UiComponentJustify.Center,
				Align = UiComponentAlignments.Center,
				Fill = true,
				Gap = UiSize.FromBasis(RowGap),
				Children =
				[
					new UiIcon
					{
						Key = "icon",
						Icon = UiValue.From(() => state.Value.Connecting ? UiIcons.Refresh : UiIcons.AlertTriangle),
						Size = UiSize.FromBasis(layout.Text),
						MainSize = UiSize.FromBasis(layout.Text),
						Role = UiComponentTextRoles.Muted
					},
					new UiTextRun
					{
						Key = "message",
						Text = UiText.Optional(() => state.Value.Message),
						Size = UiSize.FromBasis(layout.Text),
						MinSize = UiSize.FromBasis(layout.KeyText),
						Role = UiComponentTextRoles.Secondary,
						Align = UiComponentAlignments.Center,
						MaxLines = layout.MessageLines,
						Wrap = layout.MessageLines > 1
					}
				]
			};
		}

		private UiStack Body(JiraWidgetLayout layout)
		{
			return options.View switch
			{
				JiraWidgetType.IssueView => Issue(layout),
				JiraWidgetType.SprintView => Sprint(layout),
				_ => layout.Rows == 0 ? Count() : Rows(layout)
			};
		}

		private UiStack Count()
		{
			return new UiStack
			{
				Key = "count",
				Direction = UiComponentDirections.Vertical,
				Justify = UiComponentJustify.Center,
				Align = UiComponentAlignments.Center,
				Fill = true,
				Children =
				[
					new UiTextRun
					{
						Key = "count",
						Text = UiText.From(() => state.Value.Count),
						Size = UiSize.FromBasis(0.3),
						MinSize = UiSize.FromBasis(0.13),
						Weight = UiComponentTextWeights.Bold,
						Role = UiComponentTextRoles.Primary,
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					}
				]
			};
		}

		private UiStack Rows(JiraWidgetLayout layout)
		{
			return new UiStack
			{
				Key = "rows",
				Direction = UiComponentDirections.Vertical,
				Fill = true,
				Gap = UiSize.FromBasis(RowGap),
				Children =
				[
					new UiWhen
					{
						Key = "emptyGate",
						Condition = () => state.Value.Rows.Count == 0,
						Content = () => new UiTextRun
						{
							Key = "empty",
							Text = Strings.NoIssues(),
							Size = UiSize.FromBasis(layout.Text),
							Role = UiComponentTextRoles.Muted,
							MaxLines = 2,
							Wrap = true
						}
					},
					new UiRepeat<JiraRow>
					{
						Key = "items",
						Items = UiValue.From<IReadOnlyList<JiraRow>>(()
							=> [.. state.Value.Rows.Skip(CurrentPage(layout) * layout.Rows).Take(layout.Rows)]),
						KeySelector = row => row.Key,
						Template = (row, _) => Row(layout, row.Key)
					}
				]
			};
		}

		private UiStack Row(JiraWidgetLayout layout, string issueKey)
		{
			var key = new UiTextRun
			{
				Key = "key",
				Text = issueKey,
				Size = UiSize.FromBasis(layout.KeyText, RowTextOfCross),
				Weight = UiComponentTextWeights.Medium,
				Role = UiComponentTextRoles.Muted,
				MaxLines = 1
			};
			if (!layout.Stacked)
			{
				key = key with { MainSize = UiSize.FromBasis(layout.KeyText * KeyCharWidth * issueKey.Length) };
			}

			var summary = new UiTextRun
			{
				Key = "summary",
				Text = UiText.Optional(() => Find(issueKey)?.Summary ?? default),
				Size = UiSize.FromBasis(layout.Text, RowTextOfCross),
				MinSize = UiSize.FromBasis(layout.Text * 0.8),
				Role = UiComponentTextRoles.Primary,
				MaxLines = 1
			};
			var text = new UiStack
			{
				Key = "text",
				Direction = UiComponentDirections.Vertical,
				Justify = UiComponentJustify.Center,
				Fill = true,
				Children = layout.Stacked ? [key, summary] : [summary]
			};

			return new UiStack
			{
				Key = issueKey,
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				MainSize = UiSize.FromBasis(layout.Row),
				Gap = UiSize.FromBasis(layout.Text * 0.45),
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => commands.Open(IssueUrl(issueKey)))],
				Children = layout.Stacked
					? [Dot(layout, () => Find(issueKey)?.Color), text]
					: [Dot(layout, () => Find(issueKey)?.Color), key, text]
			};
		}

		private UiStack Issue(JiraWidgetLayout layout)
		{
			var children = new List<UiElement>
			{
				new UiStack
				{
					Key = "status",
					Direction = UiComponentDirections.Horizontal,
					Align = UiComponentAlignments.Center,
					Gap = UiSize.FromBasis(layout.Text * 0.45),
					Children =
					[
						Dot(layout, () => state.Value.Issue?.Color),
						new UiTextRun
						{
							Key = "statusText",
							Text = UiText.Optional(() => state.Value.Issue?.Status ?? default),
							Size = UiSize.FromBasis(layout.Text),
							MinSize = UiSize.FromBasis(layout.KeyText),
							Weight = UiComponentTextWeights.Medium,
							Color = UiValue.From(()
								=> state.Value.Issue?.Color ?? JiraViewStateResolver.CategoryColor(null)),
							MaxLines = 1
						}
					]
				},
				new UiTextRun
				{
					Key = "summary",
					Text = UiText.Optional(() => state.Value.Issue?.Summary ?? default),
					Size = UiSize.FromBasis(layout.Text),
					MinSize = UiSize.FromBasis(layout.Text * 0.8),
					Role = UiComponentTextRoles.Primary,
					MaxLines = layout.SummaryLines,
					Wrap = layout.SummaryLines > 1
				}
			};

			if (layout.ShowAssignee)
			{
				children.Add(new UiTextRun
				{
					Key = "assignee",
					Text = UiText.Optional(() => state.Value.Issue?.Assignee ?? default),
					Size = UiSize.FromBasis(layout.KeyText),
					Role = UiComponentTextRoles.Muted,
					MaxLines = 1
				});
			}

			return new UiStack
			{
				Key = "issue",
				Direction = UiComponentDirections.Vertical,
				Fill = true,
				Gap = UiSize.FromBasis(RowGap),
				Children = children
			};
		}

		private UiStack Sprint(JiraWidgetLayout layout)
		{
			return new UiStack
			{
				Key = "sprint",
				Direction = UiComponentDirections.Vertical,
				Justify = UiComponentJustify.Center,
				Gap = UiSize.FromBasis(RowGap),
				Fill = true,
				Children =
				[
					new UiWhen
					{
						Key = "noSprintGate",
						Condition = () => !state.Value.Message.IsEmpty,
						Content = () => new UiTextRun
						{
							Key = "noSprint",
							Text = UiText.Optional(() => state.Value.Message),
							Size = UiSize.FromBasis(layout.Text),
							Role = UiComponentTextRoles.Muted,
							MaxLines = 2,
							Wrap = true
						}
					},
					new UiWhen
					{
						Key = "progressGate",
						Condition = () => state.Value.Message.IsEmpty,
						Content = () => new UiStack
						{
							Key = "progress",
							Direction = UiComponentDirections.Vertical,
							Gap = UiSize.FromBasis(RowGap),
							Children =
							[
								new UiTextRun
								{
									Key = "done",
									Text = UiText.Optional(() => state.Value.ProgressText),
									Size = UiSize.FromBasis(layout.Text),
									MinSize = UiSize.FromBasis(layout.KeyText),
									Weight = UiComponentTextWeights.Medium,
									Role = UiComponentTextRoles.Primary,
									MaxLines = 1
								},
								new UiRangeBar
								{
									Key = "bar",
									Thickness = UiSize.FromBasis(0.03, 0.35),
									Start = 0d,
									End = UiValue.From(() => state.Value.Progress),
									StartColor = ProgressColor,
									EndColor = UiValue.From(() => state.Value.Progress >= 1
										? ProgressDoneColor
										: ProgressColor)
								},
								new UiTextRun
								{
									Key = "remaining",
									Text = UiText.Optional(() => state.Value.Remaining),
									Size = UiSize.FromBasis(layout.KeyText),
									Role = UiComponentTextRoles.Muted,
									MaxLines = 1
								}
							]
						}
					}
				]
			};
		}

		private static UiModifier Dot(JiraWidgetLayout layout, Func<string?> color)
		{
			var size = UiLength.OfBasis(layout.Text * 0.5);
			return new UiModifier
			{
				Key = "dot",
				MainSize = size,
				Frame = new UiFrame { Width = size, Height = size },
				Child = new UiShape
				{
					Key = "shape",
					Shape = UiComponentShapes.Circle,
					Color = UiValue.From(() => color() ?? JiraViewStateResolver.CategoryColor(null))
				}
			};
		}

		private JiraRow? Find(string issueKey)
		{
			return state.Value.Rows.FirstOrDefault(row => string.Equals(row.Key, issueKey, StringComparison.Ordinal));
		}
	}

	private static UiValue<UiResource> Image(UiResource? resource)
	{
		return resource is null ? UiValue.None<UiResource>() : resource;
	}
}
