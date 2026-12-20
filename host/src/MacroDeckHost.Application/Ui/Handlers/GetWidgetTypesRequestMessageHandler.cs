using MacroDeckHost.Application.Integrations;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Widgets;
using MacroDeckHost.Application.Widgets;

namespace MacroDeckHost.Application.Ui.Handlers;

public class GetWidgetTypesRequestMessageHandler
	: IUiTransportMessageHandler<GetWidgetTypesRequest, GetWidgetTypesResponse>
{
	private readonly IWidgetTypeRegistry _widgetTypes;
	private readonly IIntegrationRegistry _integrations;
	private readonly IWidgetTypeRequirements _requirements;

	public GetWidgetTypesRequestMessageHandler(
		IWidgetTypeRegistry widgetTypes,
		IIntegrationRegistry integrations,
		IWidgetTypeRequirements requirements)
	{
		_widgetTypes = widgetTypes;
		_integrations = integrations;
		_requirements = requirements;
	}

	public ValueTask<GetWidgetTypesResponse> Handle(
		GetWidgetTypesRequest request,
		CancellationToken cancellationToken)
	{
		return ValueTask.FromResult(new GetWidgetTypesResponse
		{
			Types = WidgetTypeDtoMapper.MapToDto(_widgetTypes.All.Where(_requirements.IsMet), _integrations)
		});
	}
}
