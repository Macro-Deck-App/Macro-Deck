---
title: AI agents
description: Expose AI agent sessions, requests to the user and usage limits with IAiAgentProvider - what each interface reports, how answers are delivered, limits, and what Macro Deck builds on top.
---

An integration connects an AI agent to Macro Deck by implementing one or more of four interfaces. Macro Deck
then shows the agent's sessions, lets the user answer what an agent asks and shows how much of a usage limit
is left, for every provider side by side and without any further code.

| Interface | What it adds |
| --- | --- |
| `IAiAgentSessionProvider` | The sessions: chats, coding agents, autonomous agents, background tasks. |
| `IAiAgentSessionControlProvider` | Follow-up prompts, and stopping, pausing or resuming a session. Extends `IAiAgentSessionProvider`. |
| `IAiAgentInteractionProvider` | Requests the user has to answer: permissions, confirmations, choices, texts. |
| `IAiAgentUsageProvider` | Accounts with their limits, quotas and budgets. |

All of them extend `IAiAgentProvider`, which only has the provider's name and the `Changed` event. Implement
them in any combination. Macro Deck offers what is implemented and nothing else: a provider that reports
usage alone never shows up with sessions or requests.

Connecting an account is not part of this contract. Signing in, storing tokens and asking the user to sign in
again belong to your [setup flow](/features/setup-flows/) and your
[integration issues](/features/integration-issues/).

## Quick start

```csharp
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.AiAgents;

public sealed class ExampleAgentIntegration : IPluginIntegration, IAiAgentSessionProvider, IAiAgentInteractionProvider
{
	private readonly ExampleAgentClient _client = new();

	public IReadOnlyList<IActionDefinition> Actions { get; } = [];

	public event EventHandler<AiAgentChangedEventArgs>? Changed;

	public Task InitializeAsync(IIntegrationContext context)
	{
		_client.TasksChanged += (_, _) =>
			Changed?.Invoke(this, new AiAgentChangedEventArgs(AiAgentDataSection.Sessions));
		_client.QuestionsChanged += (_, _) =>
			Changed?.Invoke(this, new AiAgentChangedEventArgs(AiAgentDataSection.Requests));
		return Task.CompletedTask;
	}

	public Task ShutdownAsync()
	{
		return _client.DisconnectAsync();
	}

	public async Task<IReadOnlyList<AiAgentSession>> GetSessionsAsync(CancellationToken cancellationToken)
	{
		var tasks = await _client.GetTasksAsync(cancellationToken);
		return
		[
			.. tasks.Select(task => new AiAgentSession
			{
				Id = task.Id,
				Title = task.Name,
				Kind = AiAgentSessionKinds.Coding,
				Project = task.Repository,
				Status = task.IsRunning ? AiAgentSessionStatus.Running : AiAgentSessionStatus.Completed,
				Activity = task.CurrentStep,
				LastActivityAt = task.UpdatedAt
			})
		];
	}

	public async Task<IReadOnlyList<AiAgentRequest>> GetPendingRequestsAsync(CancellationToken cancellationToken)
	{
		var questions = await _client.GetOpenQuestionsAsync(cancellationToken);
		return
		[
			.. questions.Select(question => new AiAgentRequest
			{
				Id = question.Id,
				SessionId = question.TaskId,
				Kind = AiAgentRequestKind.Approval,
				Title = "Run a command?",
				Message = question.Command,
				ExpiresAt = question.Deadline
			})
		];
	}

	public async Task<AiAgentCommandResult> RespondAsync(
		AiAgentResponse response,
		CancellationToken cancellationToken)
	{
		// Only an explicit Approve allows anything. Everything else refuses.
		var isAllowed = response.Kind is AiAgentResponseKind.Approve;
		var isDelivered = await _client.AnswerAsync(response.RequestId, isAllowed, cancellationToken);
		return isDelivered ? AiAgentCommandResult.Accepted : AiAgentCommandResult.NoLongerPending;
	}
}
```

Register it like any integration, with `RegisterIntegration<ExampleAgentIntegration>()` in `Program.cs`. The
SDK sees the interfaces and declares the `ai-agent-provider` capability for you.

## Rules for every read

- **The host reads, caches and decides when to read again**: after `Changed`, and on a fallback poll every
  five minutes. Sessions, requests and usage are read independently, so a slow or failing read does not hold
  up the other two.
- **Raise `Changed` whenever a later read would answer differently**, with the section that changed or without
  one when any of them may have. Raise it as often as changes happen: bursts are coalesced.
- **Ids are local.** Return the id you chose, not a qualified one: a valid resource local id (non-empty, at
  most 256 characters, no whitespace and no `::`), unique within your provider. An entry that breaks this, or
  repeats an id, is skipped.
- **An empty list means there is nothing. Throw when a read failed**, so the widgets say that your provider is
  not connected. Honour the cancellation token and let
  `OperationCanceledException` propagate.
- **Leave out what you do not know.** Only ids, titles or names, a session's status and a request's kind are
  required. What is missing is not displayed.

## Sessions

Return the active sessions and the recently finished ones. Keep a session's `Id` for as long as the session
exists, because a widget that shows one chosen session stores it. `Status` is what the session is doing; a
session with a pending request is shown as waiting whatever its status says. `Activity` is the current step in
a few words.

`Kind` is an open string. Macro Deck has a name for the values in `AiAgentSessionKinds` (`chat`, `coding`,
`autonomous`, `background-task`) and shows any other value as **Other**.

`AgentName` names the agent that runs the session. Set it when your provider offers more than one agent: the
Overview and Session widgets let the user filter by it.

### Icon and colour

Every session and request is shown with your integration's icon, the one from `IIntegrationIconProvider`, so
that the user can tell where it comes from. A provider with several agents can give a session its own icon
with `Icon = AiAgentIcon.PluginIcon("<pack key>", "<icon name>")`, which names an icon in one of your
plugin's [bundled icon packs](/ui/reference/resources/#icons-from-your-bundled-icon-packs). It is never a URL. An icon that cannot be found
falls back to the integration's icon.

`IAiAgentProvider.AccentColor` is your brand colour as `#rrggbb`. The widgets use it for running sessions,
rings and bars unless the user picks a colour of their own; waiting, warning and failed keep their colours.
`AiAgentSession.AccentColor` overrides it for one session. A value that is not a colour is ignored.

```csharp
public string? AccentColor => "#d97757";

new AiAgentSession
{
    Id = "s1",
    Title = "Fix the login",
    AgentName = "Coder",
    Icon = AiAgentIcon.PluginIcon("brand", "coder"),
    AccentColor = "#5e6ad2"
};
```

After a failed read, and while your plugin is not connected, the last sessions stay visible, marked as not
connected.

### Follow-up prompts and controls

Add `IAiAgentSessionControlProvider` when sessions take prompts or can be controlled, and state per session
what works right now: `AcceptsPrompts`, and `SupportedControls` with any of `Stop`, `Pause` and `Resume`. The
host offers nothing else, and refuses a command the session does not list before it reaches you.

Complete `SendPromptAsync` as soon as the prompt is handed over, not when the agent has finished answering it.

## Requests

A request is one question to the user. What can be answered depends on its `Kind`:

| `Kind` | What the user can do | What you receive in `AiAgentResponse` |
| --- | --- | --- |
| `Approval`, `Confirmation` | Approve or deny. | `Approve` or `Deny`. |
| `Approval`, `Confirmation` with `Options` | Choose one of your options instead, for example "Allow once" or "Always allow". | `Answer` with one `SelectedOptionIds` entry. |
| `SingleChoice` | Choose one option. | `Answer` with one `SelectedOptionIds` entry. |
| `MultipleChoice` | Choose between `MinSelections` and `MaxSelections` options. | `Answer` with the chosen `SelectedOptionIds`. |
| `Text` | Enter a text. | `Answer` with `Text`. |
| Any, with `IsDismissible` | Dismiss it without an answer. | `Dismiss`. |

The host checks an answer against the request before it calls `RespondAsync`.

- **The list is the truth.** A request that is missing from `GetPendingRequestsAsync` disappears from every
  device. Leave a request out as soon as it was answered elsewhere, was withdrawn or has expired, and raise
  `Changed` with `AiAgentDataSection.Requests`.
- **A request does not change.** To ask something else, withdraw it and report a new one with a new id, so
  that nobody answers a question they did not see. Never use an id again.
- **Put everything the user needs to decide in `Message`**, such as the full command. When you shorten it
  yourself, set `IsTruncated`, and the user is told to check the full request in the agent.

### Nothing is ever approved automatically

`RespondAsync` runs only because a user answered this exact request. An expired request, a timeout, a lost
connection, a disabled integration or a locked computer only withdraws the request or refuses the answer:
the host sends nothing, and it never repeats an answer. What an unanswered request means is up to you. Make
it a refusal, and treat a response kind you do not know as one.

### Report what became of the answer

| Return | When | What the user sees |
| --- | --- | --- |
| `Accepted` | The answer took effect. | The request is gone. |
| `NoLongerPending` | The request was already settled: answered elsewhere, withdrawn or expired. | The request is gone, with a note that the answer had no effect. |
| `Rejected(message)` | The answer had no effect and the request is still open. | Your message. The request can be answered again. |
| Throw, or do not complete in time | You cannot tell. | The outcome is unclear. The request stays blocked until a later read still lists it. |

When two devices answer the same request, the first answer is sent and the second is refused while the first
is still running. `SendPromptAsync` and `ControlSessionAsync` return the same result type.

## Usage

Report one `AiAgentUsageAccount` per account, and one `AiAgentUsageLimit` for each thing that is counted: a
rate limit, a quota, a budget, or a consumption without an upper bound.

```csharp
new AiAgentUsageAccount
{
	Id = "personal",
	Name = "Personal",
	Plan = "Pro",
	UpdatedAt = usage.ReadAt,
	Limits =
	[
		new AiAgentUsageLimit
		{
			Id = "five-hours",
			Name = "5-hour limit",
			Kind = AiAgentLimitKinds.RateLimit,
			UsedPercent = usage.FiveHourPercent,
			Window = TimeSpan.FromHours(5),
			ResetsAt = usage.FiveHourReset
		},
		new AiAgentUsageLimit
		{
			Id = "monthly-budget",
			Name = "Monthly budget",
			Kind = AiAgentLimitKinds.Budget,
			Unit = AiAgentUsageUnits.Currency,
			Currency = "EUR",
			Used = usage.Cost,
			Limit = usage.Budget
		}
	]
};
```

- **Set what the service reports.** The share, the used and the remaining amount follow from each other where
  they can. Nothing is displayed for what cannot be derived, so leave a value out instead of guessing.
- **Kinds and units are open strings**, so a new kind of limit needs no new SDK. Macro Deck has names for the
  units in `AiAgentUsageUnits`; a unit of your own is shown as written after the number. `Kind` and `Window`
  describe the limit but are not displayed, so put the period in its `Name`.
- **Say what a limit applies to** with `Model` or `SessionId`. The model, or the title of the session, is shown
  next to the limit. Without them it applies to the whole account.
- **Set `UpdatedAt`** to the moment the service reported the values. It is shown on your integration's page, and
  in the widgets once the values are out of date.
- **Account and limit ids are permanent.** Widgets store them, so keep them across restarts.
- **An account you cannot read right now stays in the list** with `Unavailable`, or `AttentionRequired` when
  the user has to act, its last known limits and a `StatusMessage` in the user's language, see
  [Localization](/features/localization/).

## What Macro Deck builds on it

You declare none of this. Each widget is offered only while some enabled provider reports what it shows:
Session needs an `IAiAgentSessionProvider`, Overview one of those or an `IAiAgentInteractionProvider`, Usage
and Usage Limit an `IAiAgentUsageProvider`.

- The **AI Agent Overview** widget with the sessions of all or chosen providers, those that wait for the user
  first.
- The **AI Agent Session** widget with one chosen session, or the sessions that match a filter.
- The **AI Agent Usage** widget with the limits of all or chosen accounts.
- The **AI Agent Usage Limit** widget with one limit as a ring or a bar.
- A dialog for each request and each session, with the answers, the prompt field and the controls your
  provider supports. The user can turn off answering and control for each widget.
- The sessions and limits on your integration's page.
- Variables for the open requests and the running and waiting sessions of your provider, and for each of
  your limits, filed under your plugin or integration. What each one reads is described in
  [AI agent variables](/guide/variables/#ai-agent-variables). Do not create variables with these names
  yourself.

The [user guide](/guide/ai-agents/) describes them from the user's side. Do not build your own versions of
these. `ProviderName` is optional: leave it out and the integration's name (the manifest name for a plugin)
is shown.

## Over the plugin protocol

AI agents are fully supported out of process, as capability kind `ai-agent-provider`, version `1`, declared
once at the local id `provider`. The [WebSocket reference](/reference/websocket/#ai-agent-provider) lists the
operations with their arguments, results and limits.

- **The interfaces travel as features.** `describe` answers with the provider's name, its accent colour and
  the features it supports, derived from the interfaces you implement.
- **Several integrations in one plugin** are merged into one provider. An id two of them use belongs to the
  first.
- **A change names the section.** `MacroDeck.Plugin.Hosting` forwards `Changed` as a `state.update` whose
  `localId` is the section, after holding it back for 250 ms.
- **Replies are bounded.** At most 100 sessions, 50 requests with 20 options each and 32 accounts with 32
  limits each are kept, and long texts are cut. A request that had to be shortened is marked, and the user is
  told. A prompt or an answer is never cut: longer than 8000 characters is refused.
- **When the plugin disconnects**, its requests are withdrawn at once. Sessions and usage stay visible as not
  connected. Everything is read again when it is back.
- **Older hosts.** A Macro Deck that predates AI agents rejects the `ai-agent-provider` declaration
  non-fatally: the session carries on, and the plugin's other capabilities keep working.

See [Capability parity](/reference/capability-parity/).

## Testing

`harness.AiAgents`, an `AiAgentTestClient`, drives the capability the way the host does, with the protocol's
argument records from `MacroDeck.Plugin.Protocol.Capabilities.AiAgents`:

```csharp
await using var harness = PluginTestHarness.Create(builder =>
	builder.RegisterIntegration<ExampleAgentIntegration>());
await harness.InitializeIntegrationsAsync();

var requests = await harness.AiAgents.GetRequestsAsync();
var request = requests.DataAs<AiAgentRequestsResult>()!.Requests.Single();

var outcome = await harness.AiAgents.RespondAsync(new AiAgentRespondArguments
{
	RequestId = request.Id,
	Kind = nameof(AiAgentResponseKind.Deny)
});

Assert.That(outcome.DataAs<AiAgentCommandResultDto>()!.Status, Is.EqualTo("Accepted"));
```

Test above all that only an explicit approval approves, and that a request leaves the list once it is settled.
The session `MacroDeckTestHost` returns has the same `AiAgents` client over the real wire. See
[Testing](/features/testing/).

## See also

- [Setup flows](/features/setup-flows/) - connecting accounts.
- [Integration issues](/features/integration-issues/) - asking the user to sign in again.
- [Localization](/features/localization/)
- [Testing](/features/testing/)
