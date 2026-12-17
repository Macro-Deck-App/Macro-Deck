using System.Text.Json;
using MacroDeck.Plugin.Protocol.Capabilities;
using MacroDeck.Plugin.Protocol.Capabilities.AiAgents;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.AiAgents;
using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Plugins.Capabilities.Mapping;

namespace MacroDeckHost.Application.Plugins.Capabilities.Adapters.AiAgents;

// Failures are never degraded: a failed read must not look like an empty one, and the coordinator tells
// a refused answer from one whose outcome is unknown by the exception it gets.
internal sealed class RemoteAiAgentProvider(string pluginId, IPluginCapabilityInvoker invoker)
{
	public async Task<IReadOnlyList<AiAgentSession>> GetSessionsAsync(CancellationToken cancellationToken)
	{
		var result = await InvokeAsync<AiAgentSessionsResult>(CapabilityOperations.AiAgentProvider.Sessions,
				null,
				cancellationToken)
			.ConfigureAwait(false);
		return [.. result.Sessions.Select(AiAgentMapper.ToDomain)];
	}

	public async Task<AiAgentRequestPage> GetRequestsAsync(CancellationToken cancellationToken)
	{
		var result = await InvokeAsync<AiAgentRequestsResult>(CapabilityOperations.AiAgentProvider.Requests,
				null,
				cancellationToken)
			.ConfigureAwait(false);
		return new AiAgentRequestPage([.. result.Requests.Select(AiAgentMapper.ToDomain)], result.Truncated);
	}

	public async Task<IReadOnlyList<AiAgentUsageAccount>> GetUsageAsync(CancellationToken cancellationToken)
	{
		var result = await InvokeAsync<AiAgentUsageResult>(CapabilityOperations.AiAgentProvider.Usage,
				null,
				cancellationToken)
			.ConfigureAwait(false);
		return [.. result.Accounts.Select(AiAgentMapper.ToDomain)];
	}

	public Task<AiAgentCommandResult> RespondAsync(AiAgentResponse response, CancellationToken cancellationToken)
	{
		return CommandAsync(CapabilityOperations.AiAgentProvider.Respond,
			new AiAgentRespondArguments
			{
				RequestId = response.RequestId,
				Kind = response.Kind.ToString(),
				SelectedOptionIds = response.SelectedOptionIds.Count == 0 ? null : response.SelectedOptionIds,
				Text = response.Text
			},
			cancellationToken);
	}

	public Task<AiAgentCommandResult> SendPromptAsync(
		string sessionId,
		string prompt,
		CancellationToken cancellationToken)
	{
		return CommandAsync(CapabilityOperations.AiAgentProvider.Prompt,
			new AiAgentPromptArguments { SessionId = sessionId, Prompt = prompt },
			cancellationToken);
	}

	public Task<AiAgentCommandResult> ControlSessionAsync(
		string sessionId,
		AiAgentSessionControl control,
		CancellationToken cancellationToken)
	{
		return CommandAsync(CapabilityOperations.AiAgentProvider.Control,
			new AiAgentControlArguments { SessionId = sessionId, Control = control.ToString() },
			cancellationToken);
	}

	private async Task<AiAgentCommandResult> CommandAsync(
		string operation,
		object arguments,
		CancellationToken cancellationToken)
	{
		return AiAgentMapper.ToDomain(await InvokeAsync<AiAgentCommandResultDto>(operation,
				arguments,
				cancellationToken)
			.ConfigureAwait(false));
	}

	private async Task<TResult> InvokeAsync<TResult>(
		string operation,
		object? arguments,
		CancellationToken cancellationToken)
		where TResult : class
	{
		var data = await invoker.InvokeAsync(pluginId,
				new CapabilityInvokeRequest
				{
					Kind = CapabilityKinds.AiAgentProvider,
					LocalId = ProviderCapabilityId.LocalId,
					Operation = operation,
					Arguments = arguments
				},
				cancellationToken)
			.ConfigureAwait(false);

		return data?.Deserialize<TResult>(PluginProtocolJson.Options)
			?? throw new InvalidOperationException($"Plugin {pluginId} returned no result for {operation}.");
	}
}
