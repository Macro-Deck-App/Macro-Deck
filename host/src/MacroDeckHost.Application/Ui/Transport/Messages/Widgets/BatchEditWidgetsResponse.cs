namespace MacroDeckHost.Application.Ui.Transport.Messages.Widgets;

public class BatchEditWidgetsResponse
{
	public bool Success { get; set; }
	public bool Skipped { get; set; }
	public TransportError? Error { get; set; }
}
