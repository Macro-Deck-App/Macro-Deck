using System.Security.Cryptography;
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

	// playMeme plays a sound by the FileName getMemes lists; getAllSoundboard ids are a different id space.
	public static IReadOnlyList<VoicemodSound> ReadSounds(JsonElement body)
	{
		var sounds = new List<VoicemodSound>();
		foreach (var meme in VoicemodJson.Array(body, "listOfMemes"))
		{
			var fileName = VoicemodJson.String(meme, "FileName");
			if (string.IsNullOrEmpty(fileName))
			{
				continue;
			}

			sounds.Add(new VoicemodSound(fileName,
				VoicemodJson.String(meme, "Name") ?? fileName,
				ToIcon(Decode(VoicemodJson.String(meme, "Image")))));
		}

		return sounds;
	}

	private static VoicemodIcon? ToIcon(byte[]? data)
	{
		if (data is null || VoicemodImageFormat.Sniff(data) is not { } mediaType)
		{
			return null;
		}

		return new VoicemodIcon(Convert.ToHexString(SHA256.HashData(data))[..16], mediaType, data);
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
