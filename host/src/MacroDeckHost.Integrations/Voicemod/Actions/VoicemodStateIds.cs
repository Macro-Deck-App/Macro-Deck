using System.Security.Cryptography;
using System.Text;

namespace MacroDeckHost.Integrations.Voicemod.Actions;

internal static class VoicemodStateIds
{
	private const int MaxLength = 64;
	private const int HashLength = 8;

	// Ids must match ^[a-z0-9][a-z0-9_-]{0,63}$. The hash keeps two items apart that normalise alike.
	public static string For(string kind, string itemId)
	{
		var normalized = new StringBuilder(itemId.Length);
		foreach (var character in itemId.ToLowerInvariant())
		{
			normalized.Append(character is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-' ? character : '-');
		}

		var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(itemId)))[..HashLength];
		var room = MaxLength - kind.Length - HashLength - 2;
		var readable = normalized.Length > room ? normalized.ToString(0, room) : normalized.ToString();
		return $"{kind}-{readable}-{hash}";
	}
}
