using MacroDeckHost.Application.AiAgents;
using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Integrations;

namespace MacroDeckHost.Application.Ui.Handlers;

public class GetIntegrationAiAgentsRequestMessageHandler
	: IUiTransportMessageHandler<GetIntegrationAiAgentsRequest, GetIntegrationAiAgentsResponse>
{
	private readonly IAiAgentHub _hub;
	private readonly IIntegrationRegistry _integrations;

	public GetIntegrationAiAgentsRequestMessageHandler(IIntegrationRegistry integrations, IAiAgentHub hub)
	{
		_integrations = integrations;
		_hub = hub;
	}

	public ValueTask<GetIntegrationAiAgentsResponse> Handle(
		GetIntegrationAiAgentsRequest request,
		CancellationToken cancellationToken)
	{
		var integration = IntegrationCapabilityData.Find(_integrations, request.IntegrationId);
		if (integration is null)
		{
			return ValueTask.FromResult(new GetIntegrationAiAgentsResponse());
		}

		var snapshot = _hub.Snapshot;
		var provider = snapshot.Providers.FirstOrDefault(entry => entry.IntegrationId == integration.Id);
		var requests = snapshot.Requests.Where(entry => entry.IntegrationId == integration.Id).ToList();

		return ValueTask.FromResult(new GetIntegrationAiAgentsResponse
		{
			Found = true,
			Available = IntegrationCapabilityData.IsAvailable(_integrations, integration),
			HasSessions = provider?.HasSessions ?? false,
			HasUsage = provider?.HasUsage ?? false,
			IsConnected = provider is not null
				&& (!provider.HasSessions || provider.Sessions != AiAgentSectionState.Failed)
				&& (!provider.HasInteractions || provider.Requests != AiAgentSectionState.Failed)
				&& (!provider.HasUsage || provider.Usage != AiAgentSectionState.Failed),
			PendingRequests = requests.Count,
			Sessions =
			[
				.. snapshot.Sessions.Where(entry => entry.IntegrationId == integration.Id)
					.Select(entry => new IntegrationAiAgentSessionDto
					{
						Ref = entry.Ref,
						Title = entry.Session.Title,
						AgentName = entry.Session.AgentName,
						Model = entry.Session.Model,
						Project = entry.Session.Project,
						Status = snapshot.StatusOf(entry),
						LastActivityAt = entry.Session.LastActivityAt,
						PendingRequests = requests.Count(pending => pending.SessionRef == entry.Ref),
						IsStale = !snapshot.IsCurrent(entry)
					})
			],
			Accounts =
			[
				.. snapshot.Accounts.Where(entry => entry.IntegrationId == integration.Id)
					.Select(entry => new IntegrationAiAgentAccountDto
					{
						Ref = entry.Ref,
						Name = entry.Account.Name,
						Plan = entry.Account.Plan,
						Availability = entry.Account.Availability,
						StatusMessage = entry.Account.StatusMessage,
						UpdatedAt = entry.Account.UpdatedAt,
						IsStale = entry.IsStale,
						Limits =
						[
							.. entry.Limits.Select(limit => new IntegrationAiAgentLimitDto
							{
								Ref = limit.Ref,
								Name = limit.Limit.Name,
								Scope = snapshot.ScopeOf(limit),
								UsedPercent = AiAgentUsageMath.UsedPercent(limit.Limit),
								ResetsAt = limit.Limit.ResetsAt
							})
						]
					})
			]
		});
	}
}
