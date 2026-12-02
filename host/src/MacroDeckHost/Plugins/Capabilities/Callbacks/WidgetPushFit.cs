using System.Text.Json;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Identity;
using MacroDeck.Sdk.Widgets;

namespace MacroDeckHost.Plugins.Capabilities.Callbacks;

// A plugin drops a message over its negotiated maximum, so a widgets push that does not fit would leave it
// with a stale list and no WidgetsChanged. Such a push keeps the plugin's own widgets first and cuts the rest.
internal static class WidgetPushFit
{
	public static ProtocolEnvelope Build(
		string pluginId,
		IReadOnlyList<WidgetTargetInfo> widgets,
		int? negotiatedVersion,
		Func<object, ProtocolEnvelope> envelope,
		out int dropped,
		int maxMessageBytes = ProtocolLimits.MaxMessageBytes)
	{
		dropped = 0;
		var full = envelope(WidgetStateWireCompatibility.ToWirePayload(widgets, negotiatedVersion));
		if (Size(full) <= maxMessageBytes)
		{
			return full;
		}

		var ordered = widgets.Where(widget => IsOwnedBy(widget, pluginId))
			.Concat(widgets.Where(widget => !IsOwnedBy(widget, pluginId)))
			.ToList();
		var bytes = Size(envelope(WidgetStateWireCompatibility.ToWirePayload([], negotiatedVersion)));
		var count = 0;
		foreach (var widget in ordered)
		{
			var entryBytes = EntrySize(widget, negotiatedVersion) + (count > 0 ? 1 : 0);
			if (bytes + entryBytes > maxMessageBytes)
			{
				break;
			}

			bytes += entryBytes;
			count++;
		}

		var fitted = envelope(WidgetStateWireCompatibility.ToWirePayload(ordered[..count], negotiatedVersion));
		while (count > 0 && Size(fitted) > maxMessageBytes)
		{
			count--;
			fitted = envelope(WidgetStateWireCompatibility.ToWirePayload(ordered[..count], negotiatedVersion));
		}

		dropped = widgets.Count - count;
		return fitted;
	}

	private static bool IsOwnedBy(WidgetTargetInfo widget, string pluginId)
	{
		return QualifiedId.TryParse(widget.Type, out var type)
			&& string.Equals(type.OwnerId, pluginId, StringComparison.Ordinal);
	}

	private static int EntrySize(WidgetTargetInfo widget, int? negotiatedVersion)
	{
		var list = JsonSerializer.SerializeToUtf8Bytes(
			WidgetStateWireCompatibility.ToWirePayload([widget], negotiatedVersion),
			PluginProtocolJson.Options);
		return list.Length - 2;
	}

	private static int Size(ProtocolEnvelope envelope)
	{
		return ProtocolEnvelopeWriter.WriteToUtf8Bytes(envelope).Length;
	}
}
