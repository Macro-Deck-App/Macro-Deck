using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using ShellStrings = MacroDeckHost.Localization.AppStrings.Shell.Notifications;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Notifications;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubNotificationsView
{
	public static UiElement Body(GitHubWidgetViewContext context, GitHubNotificationsOptions options)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);

		var view = new View(context, options);
		return GitHubWidgetParts.Tiered("notifications",
			() => view.Counter("small"),
			new GitHubTier("large", 1.5, 2.5, () => view.Summarized("large", 6)),
			new GitHubTier("tall", null, 1.5, () => view.Summarized("tall", 2)),
			new GitHubTier("wide", 1.5, null, () => view.Beside("wide", 2)));
	}

	public static Uri Page(GitHubWidgetState state, GitHubNotificationsOptions options)
	{
		ArgumentNullException.ThrowIfNull(state);
		ArgumentNullException.ThrowIfNull(options);

		return options.Repository is { } repository
			? state.Endpoints.Path("notifications?query=" + Uri.EscapeDataString("repo:" + repository))
			: GitHubUrls.Notifications(state.Endpoints);
	}

	public static LocalizedText? Reason(string? reason)
	{
		return reason switch
		{
			"assign" => Strings.Reason.Assign(),
			"author" => Strings.Reason.Author(),
			"comment" => Strings.Reason.Comment(),
			"ci_activity" => Strings.Reason.CiActivity(),
			"mention" => Strings.Reason.Mention(),
			"review_requested" => Strings.Reason.ReviewRequested(),
			"security_alert" => Strings.Reason.SecurityAlert(),
			"state_change" => Strings.Reason.StateChange(),
			"subscribed" => Strings.Reason.Subscribed(),
			"team_mention" => Strings.Reason.TeamMention(),
			_ => null
		};
	}

	private sealed class View(GitHubWidgetViewContext context, GitHubNotificationsOptions options)
	{
		private IReadOnlyList<GitHubNotification> Shown
			=> options.Shown(context.State.Value.Data<GitHubNotifications>(options.Demand()));

		public UiStack Counter(string key)
		{
			return GitHubWidgetParts.Counter(key,
				() => GitHubWidgetStyle.AtLeast(Shown.Count,
					context.State.Value.Data<GitHubNotifications>(options.Demand())?.Items.Count
					>= GitHubNotificationsOptions.Limit),
				() => Strings.CounterLabel(),
				() => options.Accent,
				() => context.Commands.Open(Page(context.State.Value, options)));
		}

		public UiStack Summarized(string key, int maximum)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Vertical,
				Gap = GitHubWidgetStyle.Spacing,
				Fill = true,
				Children =
				[
					Top("top"),
					Rows("rows", maximum)
				]
			};
		}

		public UiStack Beside(string key, int maximum)
		{
			return new UiStack
			{
				Key = key,
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				Gap = GitHubWidgetStyle.Gap,
				Fill = true,
				Children = [Counter("count"), Rows("rows", maximum)]
			};
		}

		private UiFirstFit Top(string key)
		{
			return new UiFirstFit
			{
				Key = key,
				MainSize = GitHubWidgetStyle.TwoLineHeader,
				Children =
				[
					new UiStack
					{
						Key = "beside",
						Direction = UiComponentDirections.Horizontal,
						Align = UiComponentAlignments.Center,
						Justify = UiComponentJustify.SpaceBetween,
						Gap = GitHubWidgetStyle.Gap,
						Children = [Summary(false), MarkAll(true)]
					},
					new UiStack
					{
						Key = "below",
						Direction = UiComponentDirections.Vertical,
						Justify = UiComponentJustify.Center,
						Gap = GitHubWidgetStyle.Gap,
						Children =
						[
							Summary(false),
							new UiStack
							{
								Key = "markAllRow",
								Direction = UiComponentDirections.Horizontal,
								Children = [MarkAll(true)]
							}
						]
					},
					new UiStack
					{
						Key = "compact",
						Direction = UiComponentDirections.Horizontal,
						Align = UiComponentAlignments.Center,
						Gap = GitHubWidgetStyle.Gap,
						Children = [Summary(true), MarkAll(false)]
					}
				]
			};
		}

		private UiTextRun Summary(bool fill)
		{
			return new UiTextRun
			{
				Key = "summary",
				Text = UiText.Optional(() => Strings.Summary(Shown.Count)),
				Size = GitHubWidgetStyle.Text,
				Weight = UiComponentTextWeights.SemiBold,
				Color = UiValue.From(() => options.Accent),
				Fill = fill,
				MaxLines = 1
			};
		}

		private UiWhen MarkAll(bool labelled)
		{
			return new UiWhen
			{
				Key = "markAllGate",
				Condition = () => Shown.Count > 0,
				Content = () => labelled ? LabelledMarkAll() : CompactMarkAll()
			};
		}

		private UiStack LabelledMarkAll()
		{
			return new UiStack
			{
				Key = "markAll",
				Direction = UiComponentDirections.Horizontal,
				Align = UiComponentAlignments.Center,
				Gap = GitHubWidgetStyle.CellGap,
				Events = [UiEventHandler.On(UiComponentEvents.Press, _ => MarkAllRead())],
				Children =
				[
					CheckIcon(),
					new UiTextRun
					{
						Key = "label",
						Text = ShellStrings.MarkAllRead(),
						Size = GitHubWidgetStyle.SmallText,
						Role = UiComponentTextRoles.Secondary,
						MaxLines = 1
					}
				]
			};
		}

		private UiModifier CompactMarkAll()
		{
			return new UiModifier
			{
				Key = "markAllName",
				AccessibilityLabel = ShellStrings.MarkAllRead(),
				Child = new UiStack
				{
					Key = "markAll",
					Direction = UiComponentDirections.Horizontal,
					Align = UiComponentAlignments.Center,
					Events = [UiEventHandler.On(UiComponentEvents.Press, _ => MarkAllRead())],
					Children = [CheckIcon()]
				}
			};
		}

		private static UiIcon CheckIcon()
		{
			return new UiIcon
			{
				Key = "icon",
				Icon = UiIcons.Check,
				Size = GitHubWidgetStyle.Icon,
				MainSize = GitHubWidgetStyle.Icon,
				Role = UiComponentTextRoles.Secondary
			};
		}

		private UiStack Rows(string key, int maximum)
		{
			return GitHubItemRows.Build(key,
				() => Shown,
				maximum,
				() => Strings.Empty(),
				new GitHubItemRowSpec<GitHubNotification>(item => item.Id,
					_ => null,
					item => item.Title,
					_ => options.Accent,
					[
						new GitHubBadge<GitHubNotification>("repository",
							item => item.Repository.Length > 0 ? item.Repository : null),
						new GitHubBadge<GitHubNotification>("reason",
							item => Reason(item.Reason) is { } reason ? (UiText)reason : null)
					],
					Press));
		}

		private UiEventOutcome Press(GitHubNotification notification)
		{
			var target = notification.Url is { } url && Uri.TryCreate(url, UriKind.Absolute, out var parsed)
				? parsed
				: GitHubUrls.NotificationTarget(context.State.Value.Endpoints,
					notification.Repository,
					notification.SubjectType,
					notification.SubjectApiUrl);
			var outcome = context.Commands.Open(target);
			context.Commands.Run((client, cancellationToken)
					=> client.MarkThreadReadAsync(notification.Id, cancellationToken),
				options.Demand());
			return outcome;
		}

		private UiEventOutcome MarkAllRead()
		{
			var ids = Shown.Select(item => item.Id).ToList();
			return context.Commands.Run(async (client, cancellationToken) =>
				{
					foreach (var id in ids)
					{
						await client.MarkThreadReadAsync(id, cancellationToken).ConfigureAwait(false);
					}
				},
				options.Demand());
		}
	}
}
