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

internal static class JiraWidgetView
{
	public const string Root = "jira";

	private const string ProgressColor = "#579dff";
	private const string ProgressDoneColor = "#4bce97";

	private static readonly UiLength _titleText = UiLength.Capped(0.12, 14);
	private static readonly UiLength _text = UiLength.Capped(0.095, 11.5);
	private static readonly UiLength _smallText = UiLength.Capped(0.08, 9.5);
	private static readonly UiLength _countText = UiLength.Capped(0.3, 36);
	private static readonly UiLength _logo = UiLength.Capped(0.16, 19);
	private static readonly UiLength _icon = UiLength.Capped(0.12, 14);
	private static readonly UiLength _dot = UiLength.Capped(0.06, 7);
	private static readonly UiLength _gap = UiLength.Capped(0.035, 4);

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

		var builder = new Builder(state, options, icons, commands);

		return new UiStack
		{
			Key = Root,
			Direction = UiComponentDirections.Vertical,
			Padding = UiWidgetSafeArea.For(cornerRadius),
			Background = backgroundColor is { } background ? UiValue.Of(background) : UiValue.None<string>(),
			Gap = _gap,
			Children =
			[
				builder.Header(),
				new UiWhen
				{
					Key = "unavailableGate",
					Condition = () => !state.Value.Available,
					Content = builder.Unavailable
				},
				new UiWhen
				{
					Key = "availableGate",
					Condition = () => state.Value.Available,
					Content = builder.Body
				}
			]
		};
	}

	private sealed class Builder(
		UiState<JiraViewState> state,
		JiraWidgetOptions options,
		UiState<JiraIconResources> icons,
		JiraWidgetCommands commands)
	{
		public UiStack Header()
		{
			return new UiStack
			{
				Key = "header",
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				Gap = _gap,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => commands.Open(state.Value.HeaderUrl))],
				Children =
				[
					new UiWhen
					{
						Key = "logoGate",
						Condition = () => icons.Value.Logo is not null,
						Content = () => new UiImage
						{
							Key = "logo",
							Source = UiValue.Optional(() => Image(icons.Value.Logo)),
							Size = _logo,
							MainSize = _logo
						}
					},
					new UiTextRun
					{
						Key = "title",
						Text = UiText.Optional(() => state.Value.Title),
						Size = _titleText,
						MinSize = _text,
						Weight = UiComponentTextWeights.SemiBold,
						Role = UiComponentTextRoles.Primary,
						Fill = true,
						MaxLines = 1
					}
				]
			};
		}

		public UiStack Unavailable()
		{
			return new UiStack
			{
				Key = "unavailable",
				Direction = UiComponentDirections.Vertical,
				Justify = UiComponentJustify.Center,
				Align = UiComponentAlignments.Center,
				Fill = true,
				Gap = _gap,
				Children =
				[
					new UiIcon
					{
						Key = "icon",
						Icon = UiValue.From(() => state.Value.Connecting ? UiIcons.Refresh : UiIcons.AlertTriangle),
						Size = _icon,
						MainSize = _icon,
						Role = UiComponentTextRoles.Muted
					},
					new UiTextRun
					{
						Key = "message",
						Text = UiText.Optional(() => state.Value.Message),
						Size = _text,
						MinSize = _smallText,
						Role = UiComponentTextRoles.Secondary,
						Align = UiComponentAlignments.Center,
						MaxLines = 3
					}
				]
			};
		}

		public UiElement Body()
		{
			return options.View switch
			{
				JiraWidgetType.IssueView => Issue(),
				JiraWidgetType.SprintView => Sprint(),
				_ => List()
			};
		}

		private UiResponsive List()
		{
			return new UiResponsive
			{
				Key = "list",
				Fill = true,
				Default = Count("small"),
				Variants =
				[
					new UiResponsiveVariant { MinWidth = 1.5, MinHeight = 2.5, Content = Rows("large", 8) },
					new UiResponsiveVariant { MinHeight = 1.5, Content = Rows("tall", 4) },
					new UiResponsiveVariant { MinWidth = 1.5, Content = Rows("wide", 2) }
				]
			};
		}

		private UiStack Count(string key)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Justify = UiComponentJustify.Center,
				Align = UiComponentAlignments.Center,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => commands.Open(state.Value.HeaderUrl))],
				Children =
				[
					new UiTextRun
					{
						Key = "count",
						Text = UiText.From(() => state.Value.Count),
						Size = _countText,
						MinSize = _titleText,
						Weight = UiComponentTextWeights.Bold,
						Role = UiComponentTextRoles.Primary,
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					}
				]
			};
		}

		private UiStack Rows(string key, int maximum)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = _gap,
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
							Size = _text,
							Role = UiComponentTextRoles.Muted,
							MaxLines = 2
						}
					},
					new UiRepeat<JiraRow>
					{
						Key = "items",
						Items = UiValue.From<IReadOnlyList<JiraRow>>(() => [.. state.Value.Rows.Take(maximum)]),
						KeySelector = row => row.Key,
						Template = (row, _) => Row(row.Key)
					}
				]
			};
		}

		private UiStack Row(string issueKey)
		{
			return new UiStack
			{
				Key = issueKey,
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				Gap = _gap,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => commands.Open(IssueUrl(issueKey)))],
				Children =
				[
					Dot(() => Find(issueKey)?.Color),
					new UiTextRun
					{
						Key = "key",
						Text = issueKey,
						Size = _smallText,
						Weight = UiComponentTextWeights.Medium,
						Role = UiComponentTextRoles.Muted,
						MaxLines = 1
					},
					new UiTextRun
					{
						Key = "summary",
						Text = UiText.Optional(() => Find(issueKey)?.Summary ?? default),
						Size = _text,
						MinSize = _smallText,
						Role = UiComponentTextRoles.Primary,
						Fill = true,
						MaxLines = 1
					}
				]
			};
		}

		private UiResponsive Issue()
		{
			return new UiResponsive
			{
				Key = "issue",
				Fill = true,
				Default = IssueBody("small", 2, false),
				Variants =
				[
					new UiResponsiveVariant { MinHeight = 1.5, Content = IssueBody("tall", 5, true) },
					new UiResponsiveVariant { MinWidth = 1.5, Content = IssueBody("wide", 2, true) }
				]
			};
		}

		private UiStack IssueBody(string key, int summaryLines, bool showAssignee)
		{
			var children = new List<UiElement>
			{
				new UiStack
				{
					Key = "status",
					Direction = UiComponentDirections.Horizontal,
					Align = UiComponentAlignments.Center,
					Gap = _gap,
					Children =
					[
						Dot(() => state.Value.Issue?.Color),
						new UiTextRun
						{
							Key = "statusText",
							Text = UiText.Optional(() => state.Value.Issue?.Status ?? default),
							Size = _text,
							MinSize = _smallText,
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
					Size = _text,
					MinSize = _smallText,
					Role = UiComponentTextRoles.Primary,
					MaxLines = summaryLines,
					Wrap = true
				}
			};

			if (showAssignee)
			{
				children.Add(new UiTextRun
				{
					Key = "assignee",
					Text = UiText.Optional(() => state.Value.Issue?.Assignee ?? default),
					Size = _smallText,
					Role = UiComponentTextRoles.Muted,
					MaxLines = 1
				});
			}

			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = _gap,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => commands.Open(state.Value.HeaderUrl))],
				Children = children
			};
		}

		private UiStack Sprint()
		{
			return new UiStack
			{
				Key = "sprint",
				Direction = UiComponentDirections.Vertical,
				Justify = UiComponentJustify.Center,
				Gap = _gap,
				Fill = true,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => commands.Open(state.Value.HeaderUrl))],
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
							Size = _text,
							Role = UiComponentTextRoles.Muted,
							MaxLines = 2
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
							Gap = _gap,
							Children =
							[
								new UiTextRun
								{
									Key = "done",
									Text = UiText.Optional(() => state.Value.ProgressText),
									Size = _text,
									MinSize = _smallText,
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
									Size = _smallText,
									Role = UiComponentTextRoles.Muted,
									MaxLines = 1
								}
							]
						}
					}
				]
			};
		}

		private static UiModifier Dot(Func<string?> color)
		{
			return new UiModifier
			{
				Key = "dot",
				Frame = new UiFrame { Width = _dot, Height = _dot },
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

		private Uri? IssueUrl(string issueKey)
		{
			return state.Value.Site is { } site ? JiraUrls.Issue(site, issueKey) : null;
		}
	}

	private static UiValue<UiResource> Image(UiResource? resource)
	{
		return resource is null ? UiValue.None<UiResource>() : resource;
	}
}
