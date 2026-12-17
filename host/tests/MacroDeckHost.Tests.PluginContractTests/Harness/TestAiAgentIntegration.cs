using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.AiAgents;

namespace MacroDeckHost.Tests.PluginContractTests.Harness;

internal sealed class TestAiAgentIntegration : IPluginIntegration, IAiAgentSessionControlProvider,
	IAiAgentInteractionProvider, IAiAgentUsageProvider
{
	public IReadOnlyList<AiAgentSession> Sessions { get; set; } = [];

	public string? AccentColor { get; set; }

	public IReadOnlyList<AiAgentRequest> Requests { get; set; } = [];

	public IReadOnlyList<AiAgentUsageAccount> Accounts { get; set; } = [];

	public Exception? ReadFailure { get; init; }

	public List<AiAgentResponse> Responses { get; } = [];

	public List<(string SessionId, string Prompt)> Prompts { get; } = [];

	public List<(string SessionId, AiAgentSessionControl Control)> Controls { get; } = [];

	public Func<AiAgentResponse, Task<AiAgentCommandResult>> OnRespond { get; set; }
		= _ => Task.FromResult(AiAgentCommandResult.Accepted);

	public bool HasChangedSubscribers => Changed is not null;

	public string ProviderName { get; init; } = string.Empty;

	public event EventHandler<AiAgentChangedEventArgs>? Changed;

	public Task<AiAgentCommandResult> RespondAsync(AiAgentResponse response, CancellationToken cancellationToken)
	{
		lock (Responses)
		{
			Responses.Add(response);
		}

		return OnRespond(response);
	}

	public Task<IReadOnlyList<AiAgentRequest>> GetPendingRequestsAsync(CancellationToken cancellationToken)
	{
		return ReadFailure is null
			? Task.FromResult(Requests)
			: Task.FromException<IReadOnlyList<AiAgentRequest>>(ReadFailure);
	}

	public Task<AiAgentCommandResult> SendPromptAsync(
		string sessionId,
		string prompt,
		CancellationToken cancellationToken)
	{
		Prompts.Add((sessionId, prompt));
		return Task.FromResult(AiAgentCommandResult.Accepted);
	}

	public Task<AiAgentCommandResult> ControlSessionAsync(
		string sessionId,
		AiAgentSessionControl control,
		CancellationToken cancellationToken)
	{
		Controls.Add((sessionId, control));
		return Task.FromResult(AiAgentCommandResult.Accepted);
	}

	public Task<IReadOnlyList<AiAgentSession>> GetSessionsAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(Sessions);
	}

	public Task<IReadOnlyList<AiAgentUsageAccount>> GetUsageAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(Accounts);
	}

	public IReadOnlyList<IActionDefinition> Actions { get; } = [];

	public Task InitializeAsync(IIntegrationContext context)
	{
		return Task.CompletedTask;
	}

	public Task ShutdownAsync()
	{
		return Task.CompletedTask;
	}

	public void RaiseChanged(AiAgentDataSection? section = null)
	{
		Changed?.Invoke(this, new AiAgentChangedEventArgs(section));
	}
}
