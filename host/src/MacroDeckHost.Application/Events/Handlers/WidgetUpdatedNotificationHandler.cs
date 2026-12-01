using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Ui.Handlers;
using MacroDeckHost.Application.Ui.Sessions;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Widgets;
using MacroDeckHost.Application.Variables.Colors;
using Mediator;

namespace MacroDeckHost.Application.Events.Handlers;

public sealed class WidgetUpdatedNotificationHandler : INotificationHandler<WidgetUpdatedNotification>
{
	private readonly IUiTransport _uiTransport;
	private readonly LabelRenderChannel _renderQueue;
	private readonly IWidgetRenderSignals _renderSignals;
	private readonly IUiSessionBroker _sessions;
	private readonly IColorReferenceResolver _colors;

	public WidgetUpdatedNotificationHandler(
		IUiTransport uiTransport,
		LabelRenderChannel renderQueue,
		IWidgetRenderSignals renderSignals,
		IUiSessionBroker sessions,
		IColorReferenceResolver colors)
	{
		_colors = colors;
		_uiTransport = uiTransport;
		_renderQueue = renderQueue;
		_renderSignals = renderSignals;
		_sessions = sessions;
	}

	public async ValueTask Handle(WidgetUpdatedNotification notification, CancellationToken cancellationToken)
	{
		var widget = notification.Widget;

		_renderQueue.Enqueue(widget.Id);

		// A session that built its configuration into its tree only comes up to date by reopening, except
		// after its own type provider wrote the data: that provider already knows what it wrote.
		if (notification.DataChanged
			&& !_renderSignals.RaiseDataChanged(_colors.Resolved(widget))
			&& notification.Source != WidgetUpdateSource.TypeProvider)
		{
			_sessions.InvalidateWidgetSessions(widget.Id);
		}

		var evt = new WidgetUpdatedEvent
		{
			FolderId = widget.FolderId.ToString(),
			Widget = FolderDtoMapper.MapWidgetToDto(widget)
		};

		await _uiTransport.Send(evt, cancellationToken);
	}
}
