using System.Text.Json;
using MacroDeckHost.Application.Widgets;

namespace MacroDeckHost.Application.AiAgents;

public sealed class AiAgentWidgetCommandPolicy : IAiAgentCommandPolicy
{
	private readonly IWidgetDataReader _widgets;

	public AiAgentWidgetCommandPolicy(IWidgetDataReader widgets)
	{
		_widgets = widgets;
	}

	// Read from the stored widget on every command, so turning the switch off also stops a dialog that is
	// already open. A widget that no longer exists allows nothing.
	public Task<bool> AllowsCommandsAsync(Guid widgetId, CancellationToken cancellationToken)
	{
		return Task.FromResult(_widgets.Read(AiAgentWidgetTypes.OwnerId, widgetId.ToString()) is { } widget
			&& AiAgentWidgetTypes.TakesCommands(widget.WidgetTypeId)
			&& Allows(widget.Data));
	}

	public static bool Allows(JsonElement data)
	{
		return data.ValueKind != JsonValueKind.Object
			|| !data.TryGetProperty(AiAgentWidgetTypes.AllowAnswersKey, out var value)
			|| value.ValueKind != JsonValueKind.False;
	}
}
