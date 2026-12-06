using MacroDeck.Localization;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages;
using MacroDeckHost.Application.Ui.Transport.Messages.Widgets;
using MacroDeckHost.Application.Widgets;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Application.Ui.Handlers;

public class BatchEditWidgetsRequestMessageHandler
	: IUiTransportMessageHandler<BatchEditWidgetsRequest, BatchEditWidgetsResponse>
{
	private readonly IWidgetBatchEditService _batchEdit;

	public BatchEditWidgetsRequestMessageHandler(IWidgetBatchEditService batchEdit)
	{
		_batchEdit = batchEdit;
	}

	public async ValueTask<BatchEditWidgetsResponse> Handle(
		BatchEditWidgetsRequest request,
		CancellationToken cancellationToken)
	{
		if (!Guid.TryParse(request.EditedWidgetId, out var editedWidgetId))
		{
			return Fail("VALIDATION_ERROR", AppStrings.Errors.Widgets.InvalidId());
		}

		var widgetIds = new List<Guid>(request.WidgetIds.Count);
		foreach (var id in request.WidgetIds)
		{
			if (!Guid.TryParse(id, out var widgetId))
			{
				return Fail("VALIDATION_ERROR", AppStrings.Errors.Widgets.InvalidId());
			}

			widgetIds.Add(widgetId);
		}

		var result = await _batchEdit.ApplyAsync(editedWidgetId,
			widgetIds,
			request.BaselineData,
			request.EditedData,
			cancellationToken);
		return result.Outcome switch
		{
			WidgetBatchEditOutcome.Applied or WidgetBatchEditOutcome.NothingToApply => new BatchEditWidgetsResponse
			{
				Success = true,
				Skipped = result.Skipped
			},
			WidgetBatchEditOutcome.WidgetNotFound => Fail("NOT_FOUND", AppStrings.Errors.Widgets.NotFound()),
			WidgetBatchEditOutcome.MixedTypes
				=> Fail("VALIDATION_ERROR", AppStrings.Errors.Widgets.BatchEditMixedTypes()),
			WidgetBatchEditOutcome.InvalidData or WidgetBatchEditOutcome.Rejected
				=> Fail("VALIDATION_ERROR", AppStrings.Errors.Widgets.BatchEditRejected()),
			_ => Fail("INTERNAL_ERROR", string.Empty)
		};
	}

	private static BatchEditWidgetsResponse Fail(string code, LocalizedText message)
	{
		return new BatchEditWidgetsResponse { Error = new TransportError { Code = code, Message = message } };
	}
}
