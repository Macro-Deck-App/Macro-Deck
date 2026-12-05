using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubLine(
	string Key,
	LocalizedText Title,
	LocalizedText? Detail,
	DateTimeOffset? Time,
	string? Color,
	Uri? Url);

internal static class GitHubWidgetLines
{
	public static UiStack List(
		string key,
		Func<IReadOnlyList<GitHubLine>> lines,
		int maximum,
		Func<UiText> empty,
		Func<Uri?, UiEventOutcome> open,
		bool times)
	{
		ArgumentNullException.ThrowIfNull(lines);
		ArgumentNullException.ThrowIfNull(open);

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
					Condition = () => lines().Count == 0,
					Content = () => new UiTextRun
					{
						Key = "empty",
						Text = UiText.Optional(empty),
						Size = GitHubWidgetStyle.Text,
						Role = UiComponentTextRoles.Muted,
						MaxLines = 2
					}
				},
				new UiRepeat<GitHubLine>
				{
					Key = "items",
					Items = UiValue.From<IReadOnlyList<GitHubLine>>(() => [.. lines().Take(maximum)]),
					KeySelector = line => GitHubWidgetParts.NodeKey(line.Key),
					Template = (line, _) => Line(GitHubWidgetParts.NodeKey(line.Key), lines, open, times)
				}
			]
		};
	}

	public static UiStack Gate(Func<bool> missing, Func<UiText> message, Func<UiElement> content)
	{
		ArgumentNullException.ThrowIfNull(missing);

		return new UiStack
		{
			Key = "content",
			Direction = UiComponentDirections.Vertical,
			Fill = true,
			Children =
			[
				new UiWhen
				{
					Key = "missingGate",
					Condition = missing,
					Content = () => Message("missing", message)
				},
				new UiWhen { Key = "contentGate", Condition = () => !missing(), Content = content }
			]
		};
	}

	public static UiStack Message(string key, Func<UiText> text)
	{
		return new UiStack
		{
			Key = key,
			Direction = UiComponentDirections.Vertical,
			Justify = UiComponentJustify.Center,
			Align = UiComponentAlignments.Center,
			Fill = true,
			Children =
			[
				new UiTextRun
				{
					Key = "message",
					Text = UiText.Optional(text),
					Size = GitHubWidgetStyle.Text,
					MinSize = GitHubWidgetStyle.SmallText,
					Role = UiComponentTextRoles.Secondary,
					Align = UiComponentAlignments.Center,
					MaxLines = 3
				}
			]
		};
	}

	private static UiStack Line(
		string key,
		Func<IReadOnlyList<GitHubLine>> lines,
		Func<Uri?, UiEventOutcome> open,
		bool times)
	{
		GitHubLine? Find()
		{
			return lines()
				.FirstOrDefault(line
					=> string.Equals(GitHubWidgetParts.NodeKey(line.Key), key, StringComparison.Ordinal));
		}

		return new UiStack
		{
			Key = key,
			Direction = UiComponentDirections.Horizontal,
			Align = UiComponentAlignments.Center,
			Gap = GitHubWidgetStyle.Gap,
			Events = [UiEventHandler.On(UiComponentEvents.Press, _ => open(Find()?.Url))],
			Children =
			[
				GitHubWidgetFrame.Dot("dot", () => Find()?.Color),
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
							Text = UiText.Optional(() => Find() is { } line ? line.Title : UiText.None()),
							Size = GitHubWidgetStyle.Text,
							MinSize = GitHubWidgetStyle.SmallText,
							Role = UiComponentTextRoles.Primary,
							MaxLines = 1
						},
						new UiWhen
						{
							Key = "detailGate",
							Condition = () => Find()?.Detail is not null,
							Content = () => new UiTextRun
							{
								Key = "detail",
								Text = UiText.Optional(() => Find()?.Detail is { } detail ? detail : UiText.None()),
								Size = GitHubWidgetStyle.SmallText,
								Role = UiComponentTextRoles.Muted,
								MaxLines = 1
							}
						}
					]
				},
				new UiWhen
				{
					Key = "timeGate",
					Condition = () => times && Find()?.Time is not null,
					Content = () => new UiTextRun
					{
						Key = "time",
						Text = UiText.Optional(() => GitHubWidgetTime.Ago(Find()?.Time) is { } ago
							? ago
							: UiText.None()),
						Size = GitHubWidgetStyle.SmallText,
						Role = UiComponentTextRoles.Muted,
						Align = UiComponentAlignments.End,
						MainSize = GitHubWidgetStyle.TimeColumn,
						MaxLines = 1
					}
				}
			]
		};
	}
}
