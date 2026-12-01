using MacroDeck.Sdk.Ui;

namespace MacroDeck.Sdk.Actions;

public sealed class ActionExecutionContext
{
	public required IReadOnlyDictionary<string, object> Parameters { get; init; }

	/// <summary>
	/// Id of the UI client that triggered this execution, when it was initiated by a client press.
	/// Null for backend-initiated executions. Actions can use this to target only the originating
	/// client instead of broadcasting to every connected client.
	/// </summary>
	public string? OriginClientId { get; init; }

	/// <summary>
	/// Runtime interaction surface for asking the originating client a question (e.g. a track
	/// picker). Null when no client interaction is available (backend-initiated executions, tests).
	/// </summary>
	public IActionInteractions? Interactions { get; init; }

	/// <summary>
	/// Runtime surface for opening a Macro Deck UI modal on the originating client and, optionally,
	/// waiting for its answer. Null when no client interaction is available (backend-initiated
	/// executions, tests), which an action must handle rather than assume away - a modal is a question,
	/// and there is not always somebody to ask.
	/// </summary>
	public IUiInteractions? Ui { get; init; }

	/// <summary>
	/// Id of the widget whose flow is running, when the flow belongs to one - a press trigger, a
	/// state change, a widget's own event trigger, or a script that runs on a widget. Null for an
	/// automation, any other script and any other widget-less run, which is why an action that targets
	/// "this widget" must handle its absence rather than assume it.
	/// </summary>
	public string? OwnerWidgetId { get; init; }

	/// <summary>
	/// Id of the script whose flow is running, when this step runs inside a script. A nested Run Script
	/// reports the called script, not its caller. Null outside a script, and on a host that predates it.
	/// </summary>
	public string? ScriptId { get; init; }

	/// <summary>
	/// Id of the automation whose flow is running, when this step runs inside an automation. Null
	/// outside one, inside a script the automation called, and on a host that predates it.
	/// </summary>
	public string? AutomationId { get; init; }

	/// <summary>
	/// Trigger of the flow this step belongs to, as the flow stores it: "onTouchStart" when the press starts,
	/// "onTouchEnd" when it ends, "onShortPress", "onLongPress" or "onDoublePress" for a recognised press, and
	/// any other trigger name such as "onStateChange", "onEvent" or "onRun" (a step inside a script, whatever
	/// started the script). Compare it ignoring case. Null for an action run on its own outside a flow, and on
	/// a host that predates it.
	/// </summary>
	public string? TriggerType { get; init; }

	/// <summary>
	/// Stored id of the flow block this step runs as. It stays the same across restarts, edits and moves, so
	/// an action can keep state per placed block; a duplicated or cut-and-pasted block gets a new id. Ids are
	/// only meaningful within the widget, script or automation that owns the flow, so combine it with
	/// <see cref="OwnerWidgetId" />, <see cref="ScriptId" /> or <see cref="AutomationId" /> for a wider key.
	/// Null for an action run on its own outside a flow, and on a host that predates it.
	/// </summary>
	public string? BlockId { get; init; }

	/// <summary>
	/// Cancellation token for the running flow. Long-running actions (key sequences, delays, network
	/// calls) should honour it so the execution can be aborted. Defaults to <see cref="CancellationToken.None"/>.
	/// </summary>
	public CancellationToken CancellationToken { get; init; }

	/// <summary>
	/// How many script hops this run is already nested behind - local "Run Script" calls and, for a
	/// delegated run, the hops taken on the hosts before this one. Zero for a top-level run. An action
	/// that hands work to another Macro Deck passes this on, incremented, so a cycle across two hosts is
	/// bounded by the same budget a cycle within one host is.
	/// </summary>
	public int CallDepth { get; init; }
}
