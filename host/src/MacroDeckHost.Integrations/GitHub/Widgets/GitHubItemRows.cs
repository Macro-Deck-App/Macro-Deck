using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubBadge<T>(string Key, Func<T, UiText?> Text, Func<T, string?>? Color = null);

internal sealed record GitHubItemRowSpec<T>(
	Func<T, string> Id,
	Func<T, string?> Leading,
	Func<T, string> Title,
	Func<T, string?> Color,
	IReadOnlyList<GitHubBadge<T>> Badges,
	Func<T, UiEventOutcome> Press)
	where T : class;

internal static class GitHubItemRows
{
	public static UiStack Build<T>(
		string key,
		Func<IReadOnlyList<T>> items,
		int maximum,
		Func<UiText> empty,
		GitHubItemRowSpec<T> spec)
		where T : class
	{
		ArgumentNullException.ThrowIfNull(items);
		ArgumentNullException.ThrowIfNull(spec);

		return new UiStack
		{
			Key = key,
			Direction = UiComponentDirections.Vertical,
			Gap = GitHubWidgetStyle.RowGap,
			Fill = true,
			Children =
			[
				new UiWhen
				{
					Key = "emptyGate",
					Condition = () => items().Count == 0,
					Content = () => new UiTextRun
					{
						Key = "empty",
						Text = UiText.Optional(empty),
						Size = GitHubWidgetStyle.Text,
						Role = UiComponentTextRoles.Muted,
						MaxLines = 2
					}
				},
				new UiRepeat<T>
				{
					Key = "items",
					Items = UiValue.From<IReadOnlyList<T>>(() => [.. items().Take(maximum)]),
					KeySelector = item => GitHubWidgetParts.NodeKey(spec.Id(item)),
					Template = (item, _) => Row(GitHubWidgetParts.NodeKey(spec.Id(item)), items, spec)
				}
			]
		};
	}

	private static UiStack Row<T>(string key, Func<IReadOnlyList<T>> items, GitHubItemRowSpec<T> spec)
		where T : class
	{
		T? Find()
		{
			return items()
				.FirstOrDefault(item => string.Equals(GitHubWidgetParts.NodeKey(spec.Id(item)),
					key,
					StringComparison.Ordinal));
		}

		return new UiStack
		{
			Key = key,
			Direction = UiComponentDirections.Horizontal,
			Align = UiComponentAlignments.Center,
			Gap = GitHubWidgetStyle.Gap,
			Events =
			[
				UiEventHandler.On(UiComponentEvents.Press,
					_ => Find() is { } item ? spec.Press(item) : UiEventOutcome.Accepted)
			],
			Children =
			[
				GitHubWidgetFrame.Dot("dot", () => Find() is { } item ? spec.Color(item) : null),
				new UiWhen
				{
					Key = "leadingGate",
					Condition = () => Find() is { } item && spec.Leading(item) is { Length: > 0 },
					Content = () => new UiTextRun
					{
						Key = "leading",
						Text = UiText.From(() => Find() is { } item ? spec.Leading(item) : null),
						Size = GitHubWidgetStyle.SmallText,
						Weight = UiComponentTextWeights.Medium,
						Role = UiComponentTextRoles.Muted,
						MaxLines = 1,
						Digits = UiValue.From(()
							=> GitHubWidgetStyle.Reserve(Find() is { } item ? spec.Leading(item) : null))
					}
				},
				new UiStack
				{
					Key = "content",
					Direction = UiComponentDirections.Vertical,
					Fill = true,
					Children =
					[
						new UiTextRun
						{
							Key = "title",
							Text = UiText.From(() => Find() is { } item ? spec.Title(item) : null),
							Size = GitHubWidgetStyle.Text,
							MinSize = GitHubWidgetStyle.SmallText,
							Role = UiComponentTextRoles.Primary,
							MaxLines = 1
						},
						new UiStack
						{
							Key = "badges",
							Direction = UiComponentDirections.Horizontal,
							Gap = GitHubWidgetStyle.Gap,
							Children = [.. spec.Badges.Select(badge => Badge(badge, Find))]
						}
					]
				}
			]
		};
	}

	private static UiWhen Badge<T>(GitHubBadge<T> badge, Func<T?> find)
		where T : class
	{
		return new UiWhen
		{
			Key = badge.Key + "Gate",
			Condition = () => find() is { } item && badge.Text(item) is not null,
			Content = () => new UiTextRun
			{
				Key = badge.Key,
				Text = UiText.Optional(() => find() is { } item && badge.Text(item) is { } text ? text : UiText.None()),
				Size = GitHubWidgetStyle.SmallText,
				Role = UiComponentTextRoles.Muted,
				Color = UiValue.From(() => (find() is { } item ? badge.Color?.Invoke(item) : null) ?? string.Empty),
				MaxLines = 1
			}
		};
	}
}
