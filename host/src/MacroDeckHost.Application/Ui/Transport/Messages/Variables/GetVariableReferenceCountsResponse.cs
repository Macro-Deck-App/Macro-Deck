namespace MacroDeckHost.Application.Ui.Transport.Messages.Variables;

public class GetVariableReferenceCountsResponse
{
	public bool Success { get; set; }
	public Dictionary<string, int> Counts { get; set; } = [];
	public TransportError? Error { get; set; }
}
