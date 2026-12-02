using System.Text.Json;
using MacroDeckHost.Domain.Widgets;

namespace MacroDeckHost.Application.Devices.Surfaces;

internal static class DeviceAnalog
{
	public static bool TakesAnalog(string widgetType)
	{
		return string.Equals(widgetType, WidgetTypeIds.Slider, StringComparison.Ordinal)
			|| !WidgetTypeIds.BuiltIn.Contains(widgetType, StringComparer.Ordinal);
	}

	public static string? SliderNodeId(string widgetType, JsonElement? tree, int columns, int rows, int spacing)
	{
		if (!TakesAnalog(widgetType)
			|| tree is not { ValueKind: JsonValueKind.Object } root
			|| UiActivationClaim.Of(root,
					DeviceInteractionRouter.SpanInCells(columns, spacing),
					DeviceInteractionRouter.SpanInCells(rows, spacing))
				.Claimant is not { } node
			|| !UiActivationClaim.IsAnalogTarget(node)
			|| !node.TryGetProperty("id", out var id)
			|| id.ValueKind != JsonValueKind.String)
		{
			return null;
		}

		return id.GetString();
	}
}
