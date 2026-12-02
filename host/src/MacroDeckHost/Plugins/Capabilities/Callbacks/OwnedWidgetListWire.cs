using System.Text.Json;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Widgets;

namespace MacroDeckHost.Plugins.Capabilities.Callbacks;

internal static class OwnedWidgetListWire
{
	public static WidgetsListOwnedResult ToResult(IReadOnlyList<OwnedWidget> widgets)
	{
		var entries = new List<OwnedWidgetDto>(widgets.Count);
		var bytes = 2;
		foreach (var widget in widgets)
		{
			var entry = new OwnedWidgetDto { WidgetId = widget.WidgetId, WidgetTypeId = widget.WidgetTypeId };
			var entryBytes = JsonSerializer.SerializeToUtf8Bytes(entry, PluginProtocolJson.Options).Length
				+ (entries.Count > 0 ? 1 : 0);
			if (bytes + entryBytes > ProtocolLimits.MaxOwnedWidgetListBytes)
			{
				return new WidgetsListOwnedResult { Widgets = entries, Truncated = true };
			}

			entries.Add(entry);
			bytes += entryBytes;
		}

		return new WidgetsListOwnedResult { Widgets = entries };
	}
}
