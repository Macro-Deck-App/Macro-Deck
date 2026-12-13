using System.Text.Json;

namespace MacroDeckHost.Application.Ui.Transport.Messages.ConfigFlow;

public class RunConfigFlowActionRequest
{
	public string FlowId { get; set; } = string.Empty;

	public string StepId { get; set; } = string.Empty;

	public string ActionId { get; set; } = string.Empty;

	public Dictionary<string, JsonElement> Values { get; set; } = new();

	public List<string> ClearedSecretFields { get; set; } = new();

	public int? StepIndex { get; set; }
}
