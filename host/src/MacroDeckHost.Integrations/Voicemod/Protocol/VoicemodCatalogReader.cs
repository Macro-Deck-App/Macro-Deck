using System.Text.Json;
using MacroDeckHost.Integrations.Voicemod.State;

namespace MacroDeckHost.Integrations.Voicemod.Protocol;

internal static class VoicemodCatalogReader
{
	public static IReadOnlyList<VoicemodVoice> ReadVoices(JsonElement body)
	{
		var voices = new List<VoicemodVoice>();
		foreach (var voice in VoicemodJson.Array(body, "voices"))
		{
			var id = VoicemodJson.String(voice, "id");
			if (string.IsNullOrEmpty(id) || VoicemodJson.Boolean(voice, "enabled") == false)
			{
				continue;
			}

			voices.Add(new VoicemodVoice(id, VoicemodJson.String(voice, "friendlyName") ?? id));
		}

		return voices;
	}

	public static string? ReadCurrentVoice(VoicemodMessage message)
	{
		return VoicemodJson.String(message.Body, "voiceID")
			?? VoicemodJson.String(message.Body, "currentVoice")
			?? VoicemodJson.String(message.Root, "currentVoice");
	}

	public static IReadOnlyList<VoicemodSound> ReadSounds(JsonElement body)
	{
		var sounds = new List<VoicemodSound>();
		foreach (var soundboard in VoicemodJson.Array(body, "soundboards"))
		{
			if (VoicemodJson.Boolean(soundboard, "enabled") == false)
			{
				continue;
			}

			var soundboardName = VoicemodJson.String(soundboard, "name") ?? string.Empty;
			foreach (var sound in VoicemodJson.Array(soundboard, "sounds"))
			{
				var id = VoicemodJson.String(sound, "id");
				if (string.IsNullOrEmpty(id) || VoicemodJson.Boolean(sound, "enabled") == false)
				{
					continue;
				}

				sounds.Add(new VoicemodSound(id,
					VoicemodJson.String(sound, "name") ?? id,
					soundboardName,
					VoicemodJson.String(sound, "bitmapChecksum")));
			}
		}

		return sounds;
	}

	public static (string MemeId, byte[]? Image)? ReadSoundBitmap(JsonElement body)
	{
		var memeId = VoicemodJson.String(body, "memeId");
		if (string.IsNullOrEmpty(memeId))
		{
			return null;
		}

		var result = VoicemodJson.Property(body, "result") ?? body;
		var encoded = VoicemodJson.String(result, "default") ?? VoicemodJson.String(result, "image");
		return (memeId, Decode(encoded));
	}

	private static byte[]? Decode(string? encoded)
	{
		if (string.IsNullOrEmpty(encoded))
		{
			return null;
		}

		var comma = encoded.StartsWith("data:", StringComparison.Ordinal) ? encoded.IndexOf(',') : -1;
		try
		{
			return Convert.FromBase64String(comma >= 0 ? encoded[(comma + 1)..] : encoded);
		}
		catch (FormatException)
		{
			return null;
		}
	}
}
