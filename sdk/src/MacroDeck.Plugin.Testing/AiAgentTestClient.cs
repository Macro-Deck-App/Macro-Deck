using MacroDeck.Plugin.Protocol.Capabilities;
using MacroDeck.Plugin.Protocol.Capabilities.AiAgents;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Plugin.Testing.Internal;

namespace MacroDeck.Plugin.Testing;

/// <summary>
/// The <c>ai-agent-provider</c> capability. An operation the plugin's integrations do not implement fails
/// with <c>ProtocolErrorCodes.CapabilityUnsupported</c>; a provider that throws fails with
/// <c>ProtocolErrorCodes.InternalError</c>.
/// </summary>
/// <remarks>
/// The commands address what the last read listed: call <see cref="GetRequestsAsync" /> before
/// <see cref="RespondAsync" /> and <see cref="GetSessionsAsync" /> before <see cref="SendPromptAsync" /> or
/// <see cref="ControlSessionAsync" />, as the host does. An id that was not listed is answered with the status
/// <c>Rejected</c> and does not reach the provider.
/// </remarks>
public sealed class AiAgentTestClient
{
	private readonly ICapabilityInvoker _invoker;

	internal AiAgentTestClient(ICapabilityInvoker invoker)
	{
		_invoker = invoker;
	}

	/// <summary>Reads an <c>AiAgentDescribePayload</c>: the provider name and the features the plugin's
	/// integrations implement between them.</summary>
	public Task<CapabilityInvocationOutcome> DescribeAsync(CapabilityInvokeOptions? options = null)
	{
		return InvokeAsync(CapabilityOperations.AiAgentProvider.Describe, null, options);
	}

	/// <summary>Reads an <c>AiAgentSessionsResult</c>, the latest activity first.</summary>
	public Task<CapabilityInvocationOutcome> GetSessionsAsync(CapabilityInvokeOptions? options = null)
	{
		return InvokeAsync(CapabilityOperations.AiAgentProvider.Sessions, null, options);
	}

	/// <summary>Reads an <c>AiAgentRequestsResult</c>, the oldest request first.</summary>
	public Task<CapabilityInvocationOutcome> GetRequestsAsync(CapabilityInvokeOptions? options = null)
	{
		return InvokeAsync(CapabilityOperations.AiAgentProvider.Requests, null, options);
	}

	/// <summary>Reads an <c>AiAgentUsageResult</c>.</summary>
	public Task<CapabilityInvocationOutcome> GetUsageAsync(CapabilityInvokeOptions? options = null)
	{
		return InvokeAsync(CapabilityOperations.AiAgentProvider.Usage, null, options);
	}

	/// <summary>Answers a request and reads an <c>AiAgentCommandResultDto</c>. A second answer while the
	/// first is still running fails with <c>ProtocolErrorCodes.InternalError</c>.</summary>
	public Task<CapabilityInvocationOutcome> RespondAsync(
		AiAgentRespondArguments arguments,
		CapabilityInvokeOptions? options = null)
	{
		return InvokeAsync(CapabilityOperations.AiAgentProvider.Respond, arguments, options);
	}

	/// <summary>Sends a prompt to a session and reads an <c>AiAgentCommandResultDto</c>.</summary>
	public Task<CapabilityInvocationOutcome> SendPromptAsync(
		AiAgentPromptArguments arguments,
		CapabilityInvokeOptions? options = null)
	{
		return InvokeAsync(CapabilityOperations.AiAgentProvider.Prompt, arguments, options);
	}

	/// <summary>Stops, pauses or resumes a session and reads an <c>AiAgentCommandResultDto</c>.</summary>
	public Task<CapabilityInvocationOutcome> ControlSessionAsync(
		AiAgentControlArguments arguments,
		CapabilityInvokeOptions? options = null)
	{
		return InvokeAsync(CapabilityOperations.AiAgentProvider.Control, arguments, options);
	}

	private Task<CapabilityInvocationOutcome> InvokeAsync(
		string operation,
		object? arguments,
		CapabilityInvokeOptions? options)
	{
		return _invoker.InvokeAsync(CapabilityKinds.AiAgentProvider,
			ProviderCapabilityId.LocalId,
			operation,
			arguments,
			options);
	}
}
