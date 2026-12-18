using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;

namespace MacroDeckHost.Widgets.AiAgents;

internal static class AiAgentDialogParts
{
	public static readonly UiSize Gap = UiSize.FromBasis(0.02);

	public const string NeutralColor = "#5f5f66";

	private static readonly UiSize _textSize = UiSize.FromBasis(0.04);
	private static readonly UiSize _smallSize = UiSize.FromBasis(0.033);
	private static readonly UiSize _buttonSize = UiSize.FromBasis(0.036);
	private static readonly UiSize _buttonPadding = UiSize.FromBasis(0.025);
	private static readonly UiSize _rowHeight = UiSize.FromBasis(0.1);

	public static UiStack Root(string key, params UiElement[] children)
	{
		return new UiStack
		{
			Key = key,
			Direction = UiComponentDirections.Vertical,
			Padding = 0.03,
			Gap = Gap,
			Children = children
		};
	}

	public static UiTextRun Text(string key, UiText text, bool strong = false)
	{
		return new UiTextRun
		{
			Key = key,
			Text = text,
			Size = _textSize,
			Weight = strong ? UiComponentTextWeights.SemiBold : UiComponentTextWeights.Regular,
			Role = UiComponentTextRoles.Primary,
			Wrap = true
		};
	}

	public static UiTextRun Note(string key, UiText text, string? color = null)
	{
		return new UiTextRun
		{
			Key = key,
			Text = text,
			Size = _smallSize,
			Role = UiComponentTextRoles.Secondary,
			Color = color is null ? UiValue.None<string>() : UiValue.Of(color),
			Wrap = true
		};
	}

	public static UiWhen NoteWhen(string key, Func<LocalizedText> text, string? color = null)
	{
		return new UiWhen
		{
			Key = key + "Gate",
			Condition = () => !text().IsEmpty,
			Content = () => Note(key, UiText.Optional(() => text()), color)
		};
	}

	public static UiStack ButtonRow(string key, params IReadOnlyList<UiElement> buttons)
	{
		return new UiStack
		{
			Key = key,
			Direction = UiComponentDirections.Horizontal,
			Gap = Gap,
			MainSize = _rowHeight,
			Children = buttons
		};
	}

	public static UiButton Button(
		string key,
		LocalizedText label,
		Func<CancellationToken, Task> press,
		bool isPrimary = false)
	{
		return Face(key, label, isPrimary) with { Events = [UiEventHandler.OnAsync(UiComponentEvents.Press, press)] };
	}

	public static UiButton Button(string key, LocalizedText label, Action press)
	{
		return Face(key, label, false) with { Events = [UiEventHandler.On(UiComponentEvents.Press, press)] };
	}

	// The client closes the dialog on a press, but only treats a button with a press event as pressable.
	public static UiButton CloseButton()
	{
		return Button("close",
				MacroDeckStrings.Common.Close(),
				() =>
				{
				}) with
			{
				Answer = "close"
			};
	}

	public static UiStack InputRow(
		string key,
		UiValue<string> text,
		LocalizedText placeholder,
		LocalizedText label,
		Action<string> edit,
		Func<CancellationToken, Task> send)
	{
		return ButtonRow(key,
			new UiTextField
			{
				Key = "text",
				Text = text,
				Placeholder = placeholder,
				Size = _textSize,
				Fill = true,
				Events =
				[
					UiEventHandler.On(UiComponentEvents.Adjust, data => Edit(data, edit)),
					UiEventHandler.On(UiComponentEvents.Change, data => Edit(data, edit))
				]
			},
			Button("send", label, send, true) with
			{
				Fill = false,
				MainSize = UiSize.FromBasis(0.28)
			});
	}

	public static UiButton Option(
		string key,
		LocalizedText label,
		LocalizedText description,
		UiValue<string> background,
		UiEventHandler press)
	{
		return new UiButton
		{
			Key = key,
			Direction = UiComponentDirections.Vertical,
			Padding = _buttonPadding,
			Gap = UiSize.FromBasis(0.008),
			Background = background,
			Events = [press],
			Children =
			[
				Label(label) with { Wrap = true },
				.. description.IsEmpty
					? Array.Empty<UiElement>()
					: [Note("description", description, AiAgentWidgetParts.OnAccentColor)]
			]
		};
	}

	private static UiEventOutcome Edit(UiEventData data, Action<string> edit)
	{
		if (!data.TryGetString(out var value))
		{
			return UiEventOutcome.Rejected("A text is expected.");
		}

		edit(value);
		return UiEventOutcome.Accepted;
	}

	private static UiButton Face(string key, LocalizedText label, bool isPrimary)
	{
		return new UiButton
		{
			Key = key,
			Fill = true,
			Justify = UiComponentJustify.Center,
			Align = UiComponentAlignments.Center,
			Background = isPrimary ? UiValue.None<string>() : UiValue.Of(NeutralColor),
			Children = [Label(label) with { Align = UiComponentAlignments.Center, MaxLines = 1 }]
		};
	}

	private static UiTextRun Label(LocalizedText label)
	{
		return new UiTextRun
		{
			Key = "label",
			Text = label,
			Size = _buttonSize,
			Weight = UiComponentTextWeights.Medium,
			Color = UiValue.Of(AiAgentWidgetParts.OnAccentColor)
		};
	}
}
