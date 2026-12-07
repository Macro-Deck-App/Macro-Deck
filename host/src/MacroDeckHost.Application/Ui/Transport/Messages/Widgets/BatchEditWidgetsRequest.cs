namespace MacroDeckHost.Application.Ui.Transport.Messages.Widgets;

public class BatchEditWidgetsRequest
{
	public string EditedWidgetId { get; set; } = string.Empty;

	public List<string> WidgetIds { get; set; } = [];

	public string BaselineData { get; set; } = string.Empty;

	public string EditedData { get; set; } = string.Empty;
}
