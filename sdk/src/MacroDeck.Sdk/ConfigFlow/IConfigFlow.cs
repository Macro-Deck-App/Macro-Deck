namespace MacroDeck.Sdk.ConfigFlow;

/// <summary>A single configuration session. Implementations may keep per-session state in instance fields.</summary>
public interface IConfigFlow
{
	/// <summary>Returns the first step.</summary>
	Task<ConfigFlowResult> StartAsync(IConfigFlowContext context, CancellationToken cancellationToken);

	/// <summary>
	/// Processes submitted values and advances, re-displays the step with errors, or completes the flow. Secret values are provided as plaintext for validation.
	/// </summary>
	/// <remarks>
	/// The user can go back, so <paramref name="stepId"/> may name an earlier step than the one returned last. Dispatch on
	/// <paramref name="stepId"/> and rebuild that step's state instead of assuming steps arrive in order; values collected by the
	/// steps after it are no longer in <paramref name="input"/>.
	/// </remarks>
	Task<ConfigFlowResult> SubmitAsync(
		string stepId,
		IReadOnlyDictionary<string, object?> input,
		IConfigFlowContext context,
		CancellationToken cancellationToken);

	/// <summary>
	/// Runs one of the <see cref="ConfigFlowStep.Actions" /> of step <paramref name="stepId" />, for example to
	/// search for devices again. <paramref name="input" /> holds the values collected so far, including the
	/// step's current values, which are not checked against required fields first.
	/// </summary>
	/// <remarks>
	/// The result is handled like one of <see cref="SubmitAsync" />, except that a
	/// <see cref="ConfigFlowResultKind.Step" /> result adds no entry to the Back history: Back still leads to
	/// the step before this one. An action is meant to rebuild or re-show the same step; when the returned
	/// step has the same id, the dialog keeps what the user entered in the fields the step still has, and
	/// fills only new fields from their default values. The default implementation throws
	/// <see cref="NotSupportedException" />; a flow that declares actions must override it.
	/// </remarks>
	Task<ConfigFlowResult> RunActionAsync(
		string stepId,
		string actionId,
		IReadOnlyDictionary<string, object?> input,
		IConfigFlowContext context,
		CancellationToken cancellationToken)
	{
		throw new NotSupportedException($"This config flow does not support step actions ('{actionId}').");
	}
}
