using System.Globalization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Project;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubProjectView
{
	public static UiElement Body(GitHubWidgetViewContext context, GitHubProjectOptions options)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);

		if (options.Demand is null)
		{
			return new UiTextRun
			{
				Key = "hint",
				Text = Strings.ChooseProject(),
				Size = GitHubWidgetStyle.Text,
				MinSize = GitHubWidgetStyle.SmallText,
				Role = UiComponentTextRoles.Muted,
				MaxLines = 3
			};
		}

		var view = new View(context, options);
		return GitHubWidgetParts.Tiered("project",
			() => view.Progress("small"),
			new GitHubTier("large", 1.5, 2, () => view.Detailed("large", 5)),
			new GitHubTier("tall", null, 1.5, () => view.Groups("tall", true)),
			new GitHubTier("wide", 1.5, null, () => view.Beside("wide")));
	}

	public static IReadOnlyList<GitHubRow> Rows(IReadOnlyList<GitHubProjectItem> items, string color)
	{
		ArgumentNullException.ThrowIfNull(items);

		return
		[
			.. items.Select(item => new GitHubRow(item.Id,
				item.Number is { } number ? "#" + number.ToString(CultureInfo.InvariantCulture) : null,
				item.Title,
				item.Repository,
				color,
				Uri.TryCreate(item.Url, UriKind.Absolute, out var url) ? url : null))
		];
	}

	private sealed class View(GitHubWidgetViewContext context, GitHubProjectOptions options)
	{
		private GitHubProject? Project => context.State.Value.Data<GitHubProject>(options.Demand!);

		public UiStack Progress(string key)
		{
			return GitHubWidgetParts.Counter(key,
				() => Math.Round(options.Progress(Project) * 100, MidpointRounding.ToZero)
						.ToString("0", CultureInfo.InvariantCulture)
					+ "%",
				() => Strings.Done(),
				() => options.Accent,
				OpenProject);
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
				Children = [Progress("progress"), Groups("groups", true)]
			};
		}

		public UiStack Detailed(string key, int maximum)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = GitHubWidgetStyle.Spacing,
				Fill = true,
				Children =
				[
					GitHubWidgetParts.Bar("bar", () => options.Progress(Project), () => options.Accent),
					Groups("groups", false),
					new UiTextRun
					{
						Key = "listed",
						Text = UiText.Optional(() => options.ListedStatus(Project) is { } status
							? (UiText)status
							: Strings.NoStatus()),
						Size = GitHubWidgetStyle.SmallText,
						Weight = UiComponentTextWeights.SemiBold,
						Role = UiComponentTextRoles.Secondary,
						MaxLines = 1
					},
					GitHubWidgetParts.Rows("items",
						() => Rows(options.Listed(Project), options.Accent),
						maximum,
						() => Strings.Empty(),
						context.Commands.Open)
				]
			};
		}

		public UiStack Groups(string key, bool fill)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = GitHubWidgetStyle.RowGap,
				Fill = fill,
				Children =
				[
					new UiRepeat<GitHubProjectGroup>
					{
						Key = "statuses",
						Items = UiValue.From(() => GitHubProjectOptions.Groups(Project)),
						KeySelector = group => GitHubWidgetParts.NodeKey(group.Key),
						Template = (group, _) => Group(GitHubWidgetParts.NodeKey(group.Key))
					}
				]
			};
		}

		private UiStack Group(string key)
		{
			GitHubProjectGroup? Find()
			{
				return GitHubProjectOptions.Groups(Project)
					.FirstOrDefault(group => string.Equals(GitHubWidgetParts.NodeKey(group.Key),
						key,
						StringComparison.Ordinal));
			}

			string Count()
			{
				return GitHubWidgetStyle.AtLeast(Find()?.Count ?? 0, GitHubProjectOptions.Partial(Project));
			}

			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				Gap = GitHubWidgetStyle.Gap,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => OpenProject())],
				Children =
				[
					GitHubWidgetFrame.Dot("dot",
						() => options.IsDone(Find()?.Status) ? GitHubWidgetStyle.Merged : options.Accent),
					new UiTextRun
					{
						Key = "name",
						Text = UiText.Optional(()
							=> Find()?.Status is { } status ? (UiText)status : Strings.NoStatus()),
						Size = GitHubWidgetStyle.SmallText,
						Role = UiComponentTextRoles.Primary,
						Fill = true,
						MaxLines = 1
					},
					new UiTextRun
					{
						Key = "count",
						Text = UiText.From(() => Count()),
						Size = GitHubWidgetStyle.SmallText,
						Weight = UiComponentTextWeights.SemiBold,
						Role = UiComponentTextRoles.Secondary,
						Align = UiComponentAlignments.End,
						MaxLines = 1,
						Digits = UiValue.From(() => GitHubWidgetStyle.Reserve(Count()))
					}
				]
			};
		}

		private UiEventOutcome OpenProject()
		{
			return context.Commands.OpenText(Project?.Url);
		}
	}
}
