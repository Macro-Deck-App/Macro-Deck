using MacroDeck.Localization;
using MacroDeck.Sdk.AiAgents;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Resources;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Application.AiAgents;
using static MacroDeckHost.Widgets.AiAgents.AiAgentDialogParts;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.AiAgents;

namespace MacroDeckHost.Widgets.AiAgents;

internal sealed record AiAgentRequestDialogState(
	AiAgentRequestEntry? Entry,
	LocalizedText Source,
	LocalizedText Expires,
	IReadOnlyList<string> Selected,
	string Text,
	bool CanAnswer,
	bool IsFinished,
	LocalizedText Message,
	UiResource? Icon = null,
	string Accent = AiAgentText.AccentColor);

internal sealed class AiAgentRequestDialog
{
	private const string UnselectedColor = "#ffffff33";

	private readonly IAiAgentCoordinator _coordinator;
	private readonly AiAgentIcons? _icons;
	private readonly Action<string> _openSession;
	private readonly AiAgentDialogTarget _target;

	private bool _allowed;
	private bool _isBusy;
	private bool _isFinished;
	private bool _mayHaveArrived;
	private LocalizedText _result;
	private IReadOnlyList<string> _selected = [];
	private string _text = string.Empty;

	public AiAgentRequestDialog(
		AiAgentDialogTarget target,
		bool allowed,
		IAiAgentCoordinator coordinator,
		Action<string> openSession,
		AiAgentIcons? icons = null)
	{
		_target = target;
		_allowed = allowed;
		_coordinator = coordinator;
		_openSession = openSession;
		_icons = icons;
	}

	public AiAgentRequestDialogState Compute(AiAgentSnapshot snapshot, DateTimeOffset now, AiAgentFormat format)
	{
		var entry = _isFinished ? null : snapshot.FindRequest(_target.Ref);
		var session = snapshot.FindSession(entry?.SessionRef);

		return new AiAgentRequestDialogState(entry,
			session is { Session.Title.Length: > 0 } ? session.Session.Title : entry?.ProviderName ?? default,
			AiAgentText.ExpiresIn(entry?.Request.ExpiresAt, now),
			_selected,
			_text,
			entry is { IsAnswerable: true } && _allowed && !_isBusy,
			entry is null && !_isBusy,
			Message(entry, snapshot),
			entry is null ? null : _icons?.For(entry.IntegrationId, session?.Session.Icon),
			entry is null
				? AiAgentText.AccentColor
				: AiAgentText.Accent(snapshot, entry.IntegrationId, session?.Session.AccentColor, null));
	}

	public UiElement Build(UiState<AiAgentRequestDialogState> state, Action<Action> change)
	{
		return Root("aiAgentRequest",
			new UiRepeat<AiAgentRequestEntry>
			{
				Key = "request",
				Items = UiValue.From<IReadOnlyList<AiAgentRequestEntry>>(()
					=> state.Value.Entry is { } entry ? [entry] : []),
				KeySelector = entry => AiAgentWidgetStates.KeyOf(entry.Ref),
				Template = (entry, _) => Request(entry, state, change)
			},
			NoteWhen("expires", () => state.Value.Expires),
			NoteWhen("message", () => state.Value.Message),
			new UiWhen
			{
				Key = "closeGate",
				Condition = () => state.Value.IsFinished,
				Content = () => ButtonRow("closeRow", CloseButton())
			});
	}

	private UiStack Request(
		AiAgentRequestEntry entry,
		UiState<AiAgentRequestDialogState> state,
		Action<Action> change)
	{
		var request = entry.Request;

		return new UiStack
		{
			Key = AiAgentWidgetStates.KeyOf(entry.Ref),
			Direction = UiComponentDirections.Vertical,
			Fill = true,
			Gap = Gap,
			Children =
			[
				new UiList
				{
					Key = "content",
					Fill = true,
					Gap = Gap,
					Children =
					[
						new UiWhen
						{
							Key = "sourceGate",
							Condition = () => !state.Value.Source.IsEmpty,
							Content = () => SourceRow(state)
						},
						Text("title", request.Title, true),
						.. request.Message is { IsEmpty: false } message
							? [Text("message", message)]
							: Array.Empty<UiElement>(),
						.. request.IsTruncated
							? [Note("truncated", Strings.Dialog.Truncated(), AiAgentText.AttentionColor)]
							: Array.Empty<UiElement>(),
						.. request.Options.Count > 0
							?
							[
								new UiWhen
								{
									Key = "optionsGate",
									Condition = () => state.Value.CanAnswer,
									Content = () => Options(entry, state, change)
								}
							]
							: Array.Empty<UiElement>()
					]
				},
				new UiWhen
				{
					Key = "answerGate",
					Condition = () => state.Value.CanAnswer,
					Content = () => Answers(entry, state, change)
				},
				.. entry.SessionRef is { } sessionRef
					?
					[
						ButtonRow("sessionRow",
							Button("details", Strings.Dialog.SessionDetails(), () => _openSession(sessionRef)))
					]
					: Array.Empty<UiElement>()
			]
		};
	}

	private UiStack Options(
		AiAgentRequestEntry entry,
		UiState<AiAgentRequestDialogState> state,
		Action<Action> change)
	{
		var isMultiple = entry.Request.Kind == AiAgentRequestKind.MultipleChoice;

		return new UiStack
		{
			Key = "options",
			Direction = UiComponentDirections.Vertical,
			Gap = Gap,
			Children =
			[
				.. entry.Request.Options.Select((option, index) => isMultiple
					? Toggle(entry.Ref, option, index, state, change)
					: Choice(entry.Ref, option, index, change))
			]
		};
	}

	private static UiStack SourceRow(UiState<AiAgentRequestDialogState> state)
	{
		return new UiStack
		{
			Key = "sourceRow",
			Direction = UiComponentDirections.Horizontal,
			Align = UiComponentAlignments.Center,
			Gap = Gap,
			Children =
			[
				new UiWhen
				{
					Key = "iconGate",
					Condition = () => state.Value.Icon is not null,
					Content = () => new UiImage
					{
						Key = "icon",
						Source = UiValue.From(() => state.Value.Icon!),
						Size = UiSize.FromBasis(0.04),
						MainSize = UiSize.FromBasis(0.04)
					}
				},
				Note("source", UiText.Optional(() => state.Value.Source))
			]
		};
	}

	private UiButton Choice(string requestRef, AiAgentRequestOption option, int index, Action<Action> change)
	{
		return Option("option" + index,
			option.Label,
			option.Description ?? default,
			option.Style switch
			{
				AiAgentOptionStyle.Primary => UiValue.None<string>(),
				AiAgentOptionStyle.Danger => UiValue.Of(WidgetThresholds.Red),
				_ => UiValue.Of(NeutralColor)
			},
			UiEventHandler.OnAsync(UiComponentEvents.Press,
				_ => AnswerAsync(requestRef, new AiAgentAnswer(AiAgentResponseKind.Answer, [option.Id]), change)));
	}

	private UiButton Toggle(
		string requestRef,
		AiAgentRequestOption option,
		int index,
		UiState<AiAgentRequestDialogState> state,
		Action<Action> change)
	{
		bool IsSelected()
		{
			return state.Value.Selected.Contains(option.Id, StringComparer.Ordinal);
		}

		var face = Option("option" + index,
			option.Label,
			option.Description ?? default,
			default,
			UiEventHandler.On(UiComponentEvents.Press,
				() => change(() => _selected = IsSelected()
					? [.. _selected.Where(id => id != option.Id)]
					: [.. _selected, option.Id])));

		return new UiButton
		{
			Key = face.Key,
			Direction = UiComponentDirections.Horizontal,
			Align = UiComponentAlignments.Center,
			Gap = Gap,
			Padding = face.Padding,
			Background = UiValue.From(() => IsSelected() ? state.Value.Accent : NeutralColor),
			Events = face.Events,
			Children =
			[
				new UiIcon
				{
					Key = "check",
					Icon = UiIcons.Check,
					Size = UiSize.FromBasis(0.04),
					MainSize = UiSize.FromBasis(0.05),
					Color = UiValue.From(() => IsSelected() ? AiAgentWidgetParts.OnAccentColor : UnselectedColor)
				},
				new UiStack
				{
					Key = "text",
					Direction = UiComponentDirections.Vertical,
					Fill = true,
					Children = face.Children
				}
			]
		};
	}

	private UiStack Answers(
		AiAgentRequestEntry entry,
		UiState<AiAgentRequestDialogState> state,
		Action<Action> change)
	{
		var request = entry.Request;
		var children = new List<UiElement>();

		switch (request.Kind)
		{
			case AiAgentRequestKind.Approval or AiAgentRequestKind.Confirmation when request.Options.Count == 0:
				children.Add(ButtonRow("decide",
					Button("deny",
						Strings.Dialog.Deny(),
						_ => AnswerAsync(entry.Ref, new AiAgentAnswer(AiAgentResponseKind.Deny), change)),
					Button("approve",
						Strings.Dialog.Approve(),
						_ => AnswerAsync(entry.Ref, new AiAgentAnswer(AiAgentResponseKind.Approve), change),
						true)));
				break;
			case AiAgentRequestKind.MultipleChoice:
				children.Add(Note("range",
					Strings.Dialog.SelectBetween(request.MinSelections,
						request.MaxSelections ?? request.Options.Count)));
				children.Add(ButtonRow("submitRow",
					Button("submit",
						Strings.Dialog.Submit(),
						_ => AnswerAsync(entry.Ref,
							new AiAgentAnswer(AiAgentResponseKind.Answer, state.Value.Selected),
							change),
						true)));
				break;
			case AiAgentRequestKind.Text:
				children.Add(InputRow("input",
					UiValue.From(() => state.Value.Text),
					request.Placeholder is { IsEmpty: false } placeholder
						? placeholder
						: Strings.Dialog.AnswerPlaceholder(),
					Strings.Dialog.Submit(),
					text => change(() => _text = text),
					_ => AnswerAsync(entry.Ref,
						new AiAgentAnswer(AiAgentResponseKind.Answer, null, state.Value.Text),
						change)));
				break;
		}

		if (request.IsDismissible)
		{
			children.Add(ButtonRow("dismissRow",
				Button("dismiss",
					Strings.Dialog.Dismiss(),
					_ => AnswerAsync(entry.Ref, new AiAgentAnswer(AiAgentResponseKind.Dismiss), change))));
		}

		return new UiStack
		{
			Key = "answers",
			Direction = UiComponentDirections.Vertical,
			Gap = Gap,
			Children = children
		};
	}

	private async Task AnswerAsync(string requestRef, AiAgentAnswer answer, Action<Action> change)
	{
		if (_isBusy)
		{
			return;
		}

		change(() =>
		{
			_isBusy = true;
			_mayHaveArrived = false;
			_result = default;
		});

		// The dispatch lock is held here, and settling an answer refreshes every other open widget.
		var report = await Task.Run(() => _coordinator.RespondAsync(_target.WidgetId, requestRef, answer))
			.ConfigureAwait(false);

		change(() =>
		{
			_isBusy = false;
			_allowed &= report.Outcome != AiAgentCommandOutcome.TurnedOff;
			_isFinished = report.Outcome is AiAgentCommandOutcome.Accepted or AiAgentCommandOutcome.NoLongerPending;
			_mayHaveArrived = report.Outcome == AiAgentCommandOutcome.Unconfirmed;
			_result = AiAgentText.Outcome(report, Strings.Result.Answered());
		});
	}

	private LocalizedText Message(AiAgentRequestEntry? entry, AiAgentSnapshot snapshot)
	{
		if (_isBusy)
		{
			return Strings.Dialog.Sending();
		}

		// An answer that may have reached the agent stays said once its request is gone.
		if (!_result.IsEmpty && (_isFinished || _mayHaveArrived || entry is not null))
		{
			return _result;
		}

		return entry switch
		{
			null when snapshot.ProviderOf(_target.Ref)?.Requests == AiAgentSectionState.Failed
				=> Strings.Disconnected(),
			null => Strings.Dialog.RequestGone(),
			{ State: AiAgentRequestState.Sending } => Strings.Dialog.Sending(),
			{ State: AiAgentRequestState.Unconfirmed } => Strings.Result.Unconfirmed(),
			{ Request.Kind: AiAgentRequestKind.Unknown } => Strings.Dialog.UnknownKind(),
			_ => _allowed ? default(LocalizedText) : Strings.Dialog.ViewOnly()
		};
	}
}
