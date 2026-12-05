using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;
using MacroDeckHost.Integrations.GitHub.Configuration;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Common;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubWidgetNotice(string Icon, LocalizedText Text);

internal static class GitHubWidgetFrame
{
	public const string Root = "github";

	public static UiElement Build(
		GitHubWidgetViewContext context,
		Func<UiText> title,
		Func<Uri?> headerUrl,
		Func<UiElement> body)
	{
		return Build(context, title, headerUrl, body, false);
	}

	public static UiElement Build(
		GitHubWidgetViewContext context,
		Func<UiText> title,
		Func<Uri?> headerUrl,
		Func<UiElement> body,
		bool partialFailures)
	{
		return Build(context, title, headerUrl, body, partialFailures, null, Root);
	}

	public static UiElement Build(
		GitHubWidgetViewContext context,
		Func<UiText> title,
		Func<Uri?> headerUrl,
		Func<UiElement> body,
		bool partialFailures,
		Func<UiElement>? backdrop,
		string key)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(title);
		ArgumentNullException.ThrowIfNull(headerUrl);
		ArgumentNullException.ThrowIfNull(body);
		ArgumentNullException.ThrowIfNull(key);

		var state = context.State;
		var background = context.Background is { } color ? UiValue.Of(color) : UiValue.None<string>();
		var content = new UiStack
		{
			Key = backdrop is null ? key : "content",
			Direction = UiComponentDirections.Vertical,
			Padding = UiWidgetSafeArea.For(context.CornerRadius),
			Background = backdrop is null ? background : UiValue.None<string>(),
			Gap = GitHubWidgetStyle.Spacing,
			Children =
			[
				Header(context, title, headerUrl),
				new UiWhen
				{
					Key = "noticeGate",
					Condition = () => Notice(state.Value, partialFailures) is not null,
					Content = () => NoticeView(state, partialFailures)
				},
				new UiWhen
				{
					Key = "bodyGate",
					Condition = () => Notice(state.Value, partialFailures) is null,
					Content = body
				}
			]
		};

		if (backdrop is null)
		{
			return content;
		}

		// The backdrop spans the whole tile, outside the safe area the content keeps. See ADR 0064.
		return new UiStack
		{
			Key = key,
			Direction = UiComponentDirections.Vertical,
			Background = background,
			Children =
			[
				new UiLayer
				{
					Key = "layers",
					Fill = true,
					Children =
					[
						new UiWhen
						{
							Key = "backdropGate",
							Condition = () => Notice(state.Value, partialFailures) is null,
							Content = backdrop
						},
						content
					],
					Fallback = content
				}
			]
		};
	}

	public static GitHubWidgetNotice? Notice(GitHubWidgetState state)
	{
		return Notice(state, false);
	}

	public static GitHubWidgetNotice? Notice(GitHubWidgetState state, bool partialFailures)
	{
		ArgumentNullException.ThrowIfNull(state);

		return state.Phase switch
		{
			GitHubWidgetPhase.NotConfigured => new GitHubWidgetNotice(UiIcons.Info, Strings.NotConfigured()),
			GitHubWidgetPhase.AccountMissing => new GitHubWidgetNotice(UiIcons.User, Strings.AccountMissing()),
			GitHubWidgetPhase.Connecting => new GitHubWidgetNotice(UiIcons.Refresh, Strings.Connecting()),
			GitHubWidgetPhase.Disconnected => new GitHubWidgetNotice(UiIcons.Lock, Strings.SignInAgain()),
			_ when (partialFailures ? state.SharedFailure : state.Failure) is { } failure => new GitHubWidgetNotice(
				failure.IsPermission ? UiIcons.Lock : UiIcons.AlertTriangle,
				GitHubText.Failure(failure.Kind)),
			_ when state.Loading => new GitHubWidgetNotice(UiIcons.Refresh, Strings.Loading()),
			_ => null
		};
	}

	public static UiModifier Dot(string key, Func<string?> color)
	{
		return new UiModifier
		{
			Key = key,
			Frame = new UiFrame { Width = GitHubWidgetStyle.Dot, Height = GitHubWidgetStyle.Dot },
			Child = new UiShape
			{
				Key = "shape",
				Shape = UiComponentShapes.Circle,
				Color = UiValue.From(() => color() ?? GitHubWidgetStyle.Neutral)
			}
		};
	}

	private static UiStack Header(GitHubWidgetViewContext context, Func<UiText> title, Func<Uri?> headerUrl)
	{
		var icons = context.Icons;
		var state = context.State;

		return new UiStack
		{
			Key = "header",
			Direction = UiComponentDirections.Horizontal,
			Align = UiComponentAlignments.Center,
			Gap = GitHubWidgetStyle.Gap,
			Events = [UiEventHandler.On(UiComponentEvents.Press, _ => context.Commands.Open(headerUrl()))],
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
						Size = GitHubWidgetStyle.Logo,
						MainSize = GitHubWidgetStyle.Logo
					}
				},
				new UiTextRun
				{
					Key = "title",
					Text = UiText.Optional(title),
					Size = GitHubWidgetStyle.TitleText,
					MinSize = GitHubWidgetStyle.Text,
					Weight = UiComponentTextWeights.SemiBold,
					Role = UiComponentTextRoles.Primary,
					Fill = true,
					MaxLines = 1
				},
				new UiWhen
				{
					Key = "staleGate",
					Condition = () => state.Value.Phase == GitHubWidgetPhase.Ready && state.Value.Stale,
					Content = () => new UiIcon
					{
						Key = "stale",
						Icon = UiIcons.AlertTriangle,
						Size = GitHubWidgetStyle.Dot,
						MainSize = GitHubWidgetStyle.Icon,
						Role = UiComponentTextRoles.Muted
					}
				}
			]
		};
	}

	private static UiStack NoticeView(UiState<GitHubWidgetState> state, bool partialFailures)
	{
		return new UiStack
		{
			Key = "notice",
			Direction = UiComponentDirections.Vertical,
			Justify = UiComponentJustify.Center,
			Align = UiComponentAlignments.Center,
			Fill = true,
			Gap = GitHubWidgetStyle.Gap,
			Children =
			[
				new UiIcon
				{
					Key = "icon",
					Icon = UiValue.From(() => Notice(state.Value, partialFailures)?.Icon ?? UiIcons.Info),
					Size = GitHubWidgetStyle.Icon,
					MainSize = GitHubWidgetStyle.Icon,
					Role = UiComponentTextRoles.Muted
				},
				new UiTextRun
				{
					Key = "message",
					Text = UiText.Optional(() => Notice(state.Value, partialFailures) is { } notice
						? notice.Text
						: UiText.None()),
					Size = GitHubWidgetStyle.Text,
					MinSize = GitHubWidgetStyle.SmallText,
					Role = UiComponentTextRoles.Secondary,
					Align = UiComponentAlignments.Center,
					MaxLines = 3
				}
			]
		};
	}

	private static UiValue<UiResource> Image(UiResource? resource)
	{
		return resource is null ? UiValue.None<UiResource>() : resource;
	}
}
