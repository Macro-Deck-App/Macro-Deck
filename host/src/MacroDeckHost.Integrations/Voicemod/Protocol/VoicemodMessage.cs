using System.Text.Json;

namespace MacroDeckHost.Integrations.Voicemod.Protocol;

internal sealed record VoicemodMessage(string Type, JsonElement Body, JsonElement Root)
{
	public static VoicemodMessage? Parse(ReadOnlyMemory<byte> payload)
	{
		JsonDocument document;
		try
		{
			document = JsonDocument.Parse(payload);
		}
		catch (JsonException)
		{
			return null;
		}

		using (document)
		{
			return FromRoot(document.RootElement.Clone());
		}
	}

	public static VoicemodMessage? FromRoot(JsonElement root)
	{
		if (root.ValueKind != JsonValueKind.Object)
		{
			return null;
		}

		// Voicemod mixes actionType/action/type and actionObject/payload between messages of one API version.
		var type = VoicemodJson.String(root, "actionType")
			?? VoicemodJson.String(root, "action")
			?? VoicemodJson.String(root, "type");
		if (string.IsNullOrEmpty(type))
		{
			return null;
		}

		var body = VoicemodJson.Property(root, "actionObject") is { ValueKind: JsonValueKind.Object } actionObject
			? actionObject
			: VoicemodJson.Property(root, "payload") is { ValueKind: JsonValueKind.Object } payload
				? payload
				: default;

		return new VoicemodMessage(type, body, root);
	}
}
