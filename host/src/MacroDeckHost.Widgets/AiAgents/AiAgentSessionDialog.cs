using MacroDeck.Localization;
using MacroDeck.Sdk.AiAgents;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Application.AiAgents;
using static MacroDeckHost.Widgets.AiAgents.AiAgentDialogParts;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.AiAgents;

namespace MacroDeckHost.Widgets.AiAgents;

internal sealed record AiAgentDetailRow(string Key, LocalizedText Label, LocalizedText Value);

internal sealed record AiAgentSessionDialogState(
	LocalizedText Title,
	LocalizedText Description,
	IReadOnlyList<AiAgentDetailRow> Details,
	IReadOnlyList<AiAgentRequestEntry> Requests,
	bool AcceptsPrompts,
	IReadOnlyList<AiAgentSessionControl> Controls,
	string Prompt,
	bool IsGone,
	LocalizedText Message);

internal sealed class AiAgentSessionDialog
{
	private readonly IAiAgentCoordinator _coordinator;
	private readonly Action<string> _openRequest;
	private readonly AiAgentDialogTarget _target;

	private bool _allowed;
	private bool _isBusy;
	private string _prompt = string.Empty;
	private LocalizedText _result;

	public AiAgentSessionDialog(
		AiAgentDialogTarget target,
		bool allowed,
		IAiAgentCoordinator coordinator,
		Action<string> openRequest)
	{
		_target = target;
		_allowed = allowed;
		_coordinator = coordinator;
		_openRequest = openRequest;
	}

	public AiAgentSessionDialogState Compute(AiAgentSnapshot snapshot, DateTimeOffset now, AiAgentFormat format)
	{
		if (snapshot.FindSession(_target.Ref) is not { } entry)
		{
			return new AiAgentSessionDialogState(default,
				default,
				[],
				[],
				false,
				[],
				string.Empty,
				true,
				Strings.Dialog.SessionGone());
		}

		var offered = _allowed && !_isBusy;
		var canControl = entry.AcceptsPrompts || entry.Controls.Count > 0;
		var session = entry.Session;

		return new AiAgentSessionDialogState(session.Title.Length > 0 ? session.Title : entry.ProviderName,
			session.Description ?? default(LocalizedText),
			Details(snapshot, entry, now, format),
			[.. snapshot.Requests.Where(request => request.SessionRef == entry.Ref)],
			offered && entry.AcceptsPrompts,
			offered ? entry.Controls : [],
			_prompt,
			false,
			_isBusy ? Strings.Dialog.Sending()
			: !_result.IsEmpty ? _result
			: !snapshot.IsCurrent(entry) ? Strings.Disconnected()
			: !_allowed && canControl ? Strings.Dialog.ViewOnly()
			: default(LocalizedText));
	}

	public UiElement Build(UiState<AiAgentSessionDialogState> state, Action<Action> change)
	{
		return Root("aiAgentSession",
			new UiWhen
			{
				Key = "contentGate",
				Condition = () => !state.Value.IsGone,
				Content = () => Content(state)
			},
			new UiWhen
			{
				Key = "promptGate",
				Condition = () => state.Value.AcceptsPrompts,
				Content = () => InputRow("prompt",
					UiValue.From(() => state.Value.Prompt),
					Strings.Dialog.PromptPlaceholder(),
					Strings.Dialog.SendPrompt(),
					text => change(() => _prompt = text),
					_ => PromptAsync(state.Value.Prompt, change))
			},
			new UiWhen
			{
				Key = "controlsGate",
				Condition = () => state.Value.Controls.Count > 0,
				Content = () => ButtonRow("controls",
					new UiRepeat<AiAgentSessionControl>
					{
						Key = "items",
						Items = UiValue.From(() => state.Value.Controls),
						KeySelector = control => control.ToString(),
						Template = (control, _) => Control(control, change)
					})
			},
			NoteWhen("message", () => state.Value.Message),
			new UiWhen
			{
				Key = "closeGate",
				Condition = () => state.Value.IsGone,
				Content = () => ButtonRow("closeRow", CloseButton())
			});
	}

	private UiList Content(UiState<AiAgentSessionDialogState> state)
	{
		return new UiList
		{
			Key = "content",
			Fill = true,
			Gap = Gap,
			Children =
			[
				Text("title", UiText.Optional(() => state.Value.Title), true),
				NoteWhen("description", () => state.Value.Description),
				new UiRepeat<AiAgentRequestEntry>
				{
					Key = "requests",
					Items = UiValue.From(() => state.Value.Requests),
					KeySelector = entry => AiAgentWidgetStates.KeyOf(entry.Ref),
					Template = (entry, _) => Option(AiAgentWidgetStates.KeyOf(entry.Ref),
						entry.Request.Title,
						Strings.Dialog.OpenRequest(),
						AiAgentText.AttentionColor,
						UiEventHandler.On(UiComponentEvents.Press, () => _openRequest(entry.Ref)))
				},
				new UiRepeat<AiAgentDetailRow>
				{
					Key = "details",
					Items = UiValue.From(() => state.Value.Details),
					KeySelector = row => row.Key,
					Template = (row, _) => new UiStack
					{
						Key = row.Key,
						Direction = UiComponentDirections.Vertical,
						Children = [Note("label", row.Label), Text("value", row.Value)]
					}
				}
			]
		};
	}

	private UiButton Control(AiAgentSessionControl control, Action<Action> change)
	{
		LocalizedText label = control switch
		{
			AiAgentSessionControl.Stop => Strings.Dialog.Stop(),
			AiAgentSessionControl.Pause => Strings.Dialog.Pause(),
			_ => Strings.Dialog.Resume()
		};

		return Button(control.ToString(),
			label,
			_ => RunAsync(() => _coordinator.ControlSessionAsync(_target.WidgetId, _target.Ref, control),
				Strings.Result.Controlled(),
				() =>
				{
				},
				change));
	}

	private Task PromptAsync(string prompt, Action<Action> change)
	{
		return RunAsync(() => _coordinator.SendPromptAsync(_target.WidgetId, _target.Ref, prompt),
			Strings.Result.Prompted(),
			() => _prompt = string.Empty,
			change);
	}

	private async Task RunAsync(
		Func<Task<AiAgentCommandReport>> send,
		LocalizedText accepted,
		Action onAccepted,
		Action<Action> change)
	{
		if (_isBusy)
		{
			return;
		}

		change(() =>
		{
			_isBusy = true;
			_result = default;
		});

		var report = await Task.Run(send).ConfigureAwait(false);

		change(() =>
		{
			_isBusy = false;
			_allowed &= report.Outcome != AiAgentCommandOutcome.TurnedOff;
			_result = AiAgentText.Outcome(report, accepted);

			if (report.Outcome == AiAgentCommandOutcome.Accepted)
			{
				onAccepted();
			}
		});
	}

	private static List<AiAgentDetailRow> Details(
		AiAgentSnapshot snapshot,
		AiAgentSessionEntry entry,
		DateTimeOffset now,
		AiAgentFormat format)
	{
		var session = entry.Session;
		var rows = new List<AiAgentDetailRow>();

		Add("status", Strings.Dialog.Status(), AiAgentText.Status(snapshot.StatusOf(entry)));
		Add("activity", Strings.Dialog.Activity(), session.Activity ?? default);
		Add("agent", Strings.Dialog.Agent(), session.AgentName ?? entry.ProviderName);
		Add("model", Strings.Dialog.Model(), session.Model ?? default(LocalizedText));
		Add("type",
			Strings.Dialog.Type(),
			string.IsNullOrEmpty(session.Kind) ? default : AiAgentText.Kind(session.Kind));
		Add("project", Strings.Dialog.Project(), session.Project ?? default(LocalizedText));
		Add("directory", Strings.Dialog.Directory(), session.WorkingDirectory ?? default(LocalizedText));
		Add("started", Strings.Dialog.Started(), format.Time(session.StartedAt, now).Text);
		Add("lastActivity", Strings.Dialog.LastActivity(), format.Time(session.LastActivityAt, now).Text);

		return rows;

		void Add(string key, LocalizedText label, LocalizedText value)
		{
			if (!value.IsEmpty)
			{
				rows.Add(new AiAgentDetailRow(key, label, value));
			}
		}
	}
}
