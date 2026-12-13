using MacroDeck.Localization;

namespace MacroDeckHost.Application.Ui.Transport.Messages.ConfigFlow;

public class ConfigFlowStepActionDto
{
	public string Id { get; set; } = string.Empty;

	public LocalizedText Label { get; set; }
}
