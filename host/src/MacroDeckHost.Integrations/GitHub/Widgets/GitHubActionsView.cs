using System.Globalization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Actions;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal enum GitHubRunState
{
	Queued,
	Running,
	Success,
	Failure,
	Cancelled,
	Completed
}

internal static class GitHubActionsView
{
	private const string Transparent = "#00000000";

	private static readonly UiLength _bigDot = UiLength.Capped(0.22, 26);

	private static readonly UiLength _historyDot = UiLength.Capped(0.05, 6);

	public static UiElement Body(GitHubWidgetViewContext context, GitHubActionsOptions options)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);

		if (options.Targets.Count == 0)
		{
			options = options with { Targets = Targets(context.State.Value) };
		}

		if (options.Targets.Count == 0)
		{
			return new UiTextRun
			{
				Key = "noTargets",
				Text = Strings.NoWorkflows(),
				Size = GitHubWidgetStyle.Text,
				Role = UiComponentTextRoles.Muted,
				Fill = true,
				MaxLines = 3
			};
		}

		var view = new View(context, options);
		return GitHubWidgetParts.Tiered("actions",
			() => view.Small("small"),
			new GitHubTier("list", null, 1.5, () => view.List("list", GitHubActionsOptions.MaximumTargets)),
			new GitHubTier("wide", 1.5, null, () => view.List("wide", 2)));
	}

	public static GitHubRunState State(GitHubWorkflowRun run)
	{
		ArgumentNullException.ThrowIfNull(run);

		if (!run.IsCompleted)
		{
			return string.Equals(run.Status, "in_progress", StringComparison.Ordinal)
				? GitHubRunState.Running
				: GitHubRunState.Queued;
		}

		if (run.IsFailed)
		{
			return GitHubRunState.Failure;
		}

		return run.Conclusion switch
		{
			"success" => GitHubRunState.Success,
			"cancelled" => GitHubRunState.Cancelled,
			_ => GitHubRunState.Completed
		};
	}

	public static string Color(GitHubRunState state)
	{
		return state switch
		{
			GitHubRunState.Running => GitHubWidgetStyle.Pending,
			GitHubRunState.Success => GitHubWidgetStyle.Open,
			GitHubRunState.Failure => GitHubWidgetStyle.Closed,
			GitHubRunState.Cancelled => GitHubWidgetStyle.Draft,
			_ => GitHubWidgetStyle.Neutral
		};
	}

	public static string? Duration(GitHubWorkflowRun run)
	{
		ArgumentNullException.ThrowIfNull(run);

		if (!run.IsCompleted || run.UpdatedAt is not { } end || (run.RunStartedAt ?? run.CreatedAt) is not { } start)
		{
			return null;
		}

		var span = end - start;
		if (span < TimeSpan.Zero)
		{
			return null;
		}

		return span.TotalHours >= 1
			? string.Create(CultureInfo.InvariantCulture, $"{(int)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}")
			: string.Create(CultureInfo.InvariantCulture, $"{(int)span.TotalMinutes}:{span.Seconds:00}");
	}

	private static IReadOnlyList<GitHubActionsTarget> Targets(GitHubWidgetState state)
	{
		return
		[
			.. state.Results.Select(result => result.Demand)
				.Where(demand => demand.Kind == GitHubDemandKind.WorkflowRuns && demand.Params.Repository is not null)
				.Select(demand => new GitHubActionsTarget(demand.Params.Repository!,
					demand.Params.Workflow,
					demand.Params.Ref))
		];
	}

	private static UiText Label(GitHubRunState state)
	{
		return state switch
		{
			GitHubRunState.Queued => Strings.Queued(),
			GitHubRunState.Running => Strings.Running(),
			GitHubRunState.Success => Strings.Succeeded(),
			GitHubRunState.Failure => Strings.Failed(),
			GitHubRunState.Cancelled => Strings.Cancelled(),
			_ => Strings.Completed()
		};
	}

	private static UiModifier Circle(string key, UiLength size, Func<string> color)
	{
		return new UiModifier
		{
			Key = key,
			Frame = new UiFrame { Width = size, Height = size },
			Child = new UiShape
			{
				Key = "shape",
				Shape = UiComponentShapes.Circle,
				Color = UiValue.From(color)
			}
		};
	}

	private sealed class View(GitHubWidgetViewContext context, GitHubActionsOptions options)
	{
		public UiStack Small(string key)
		{
			var target = options.Targets[0];

			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Justify = UiComponentJustify.Center,
				Align = UiComponentAlignments.Center,
				Gap = GitHubWidgetStyle.Gap,
				Fill = true,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => Open(target))],
				Children =
				[
					Circle("status", _bigDot, () => Latest(target) is { } run ? Color(State(run)) : Transparent),
					new UiTextRun
					{
						Key = "state",
						Text = UiText.Optional(() => Latest(target) is { } run ? Label(State(run)) : Strings.NoRuns()),
						Size = GitHubWidgetStyle.Text,
						Weight = UiComponentTextWeights.SemiBold,
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					},
					new UiTextRun
					{
						Key = "name",
						Text = UiText.From(() => Name(target)),
						Size = GitHubWidgetStyle.SmallText,
						Color = UiValue.From(() => options.Accent),
						Align = UiComponentAlignments.Center,
						MaxLines = 1
					}
				]
			};
		}

		public UiStack List(string key, int maximum)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = GitHubWidgetStyle.RowGap,
				Fill = true,
				Children =
				[
					.. options.Targets.Take(maximum)
						.Select((target, index) => Row("t" + index.ToString(CultureInfo.InvariantCulture), target))
				]
			};
		}

		private UiStack Row(string key, GitHubActionsTarget target)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				Gap = GitHubWidgetStyle.Gap,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => Open(target))],
				Children =
				[
					GitHubWidgetFrame.Dot("dot", () => Latest(target) is { } run ? Color(State(run)) : null),
					new UiStack
					{
						Key = "content",
						Direction = UiComponentDirections.Vertical,
						Fill = true,
						Children =
						[
							new UiTextRun
							{
								Key = "name",
								Text = UiText.From(() => Name(target)),
								Size = GitHubWidgetStyle.Text,
								MinSize = GitHubWidgetStyle.SmallText,
								Role = UiComponentTextRoles.Primary,
								MaxLines = 1
							},
							new UiStack
							{
								Key = "detail",
								Direction = UiComponentDirections.Horizontal,
								Gap = GitHubWidgetStyle.Gap,
								Children =
								[
									new UiTextRun
									{
										Key = "state",
										Text = UiText.Optional(() => Latest(target) is { } run
											? Label(State(run))
											: Strings.NoRuns()),
										Size = GitHubWidgetStyle.SmallText,
										Weight = UiComponentTextWeights.Medium,
										Color = UiValue.From(() => Latest(target) is { } run
											? Color(State(run))
											: GitHubWidgetStyle.Neutral),
										MaxLines = 1
									},
									new UiTextRun
									{
										Key = "duration",
										Text = UiText.From(() => Latest(target) is { } run ? Duration(run) : null),
										Size = GitHubWidgetStyle.SmallText,
										Role = UiComponentTextRoles.Muted,
										MaxLines = 1
									},
									new UiTextRun
									{
										Key = "branch",
										Text = UiText.From(() => Latest(target)?.Branch ?? target.Branch),
										Size = GitHubWidgetStyle.SmallText,
										Role = UiComponentTextRoles.Muted,
										MaxLines = 1
									}
								]
							}
						]
					},
					History("history", target)
				]
			};
		}

		private UiStack History(string key, GitHubActionsTarget target)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				Gap = GitHubWidgetStyle.CellGap,
				Children =
				[
					.. Enumerable.Range(0, GitHubActionsOptions.History)
						.Select(slot => Circle("h" + slot.ToString(CultureInfo.InvariantCulture),
							_historyDot,
							() => HistoryColor(target, slot)))
				]
			};
		}

		private string HistoryColor(GitHubActionsTarget target, int slot)
		{
			var runs = Runs(target);
			var shown = Math.Min(runs.Count, GitHubActionsOptions.History);
			var offset = GitHubActionsOptions.History - shown;
			return slot < offset ? Transparent : Color(State(runs[shown - 1 - (slot - offset)]));
		}

		private GitHubList<GitHubWorkflowRun> Runs(GitHubActionsTarget target)
		{
			return context.State.Value.Data<GitHubWorkflowRuns>(target.Demand())?.Items
				?? GitHubList<GitHubWorkflowRun>.Empty;
		}

		private GitHubWorkflowRun? Latest(GitHubActionsTarget target)
		{
			var runs = Runs(target);
			return runs.Count > 0 ? runs[0] : null;
		}

		private string Name(GitHubActionsTarget target)
		{
			return Latest(target)?.Name is { Length: > 0 } name
				? name
				: target.Workflow ?? target.Repository;
		}

		private UiEventOutcome Open(GitHubActionsTarget target)
		{
			return Latest(target)?.Url is { } url
				? context.Commands.OpenText(url)
				: context.Commands.Open(GitHubActionsWidget.Page(context.State.Value, target));
		}
	}
}
